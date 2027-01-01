using UnityEngine;
using Unity.Collections;
using Unity.Jobs;
using Unity.Burst;
using Unity.Mathematics;
using UnityEngine.Rendering;
using Unity.Scripting.LifecycleManagement;
using System;
using System.Collections.Generic;

namespace LestingCraft
{
    // Streams chunks around the player: schedules Burst generation + greedy
    // meshing, builds the three category meshes (opaque / leaf / liquid) per
    // chunk and unloads chunks that fall outside the view radius.
    [NoAutoStaticsCleanup]
    public class ChunkManager : MonoBehaviour
    {
        [Header("World")]
        public int Seed = 20240711;
        [Range(3, 16)] public int ViewDistance = 6;
        public float UpdateInterval = 0.05f;

        [Header("References")]
        public Transform PlayerTransform;

        // filled by bootstrap / startup
        public Material OpaqueMaterial;
        public Material LeafMaterial;
        public Material WaterMaterial;
        public Material LavaMaterial;

        Texture2DArray _albedoArray;
        Texture2DArray _normalArray;

        // block flags for the mesher: bit0 opaque, bit1 liquid, bit2 leaf
        NativeArray<byte> _blockFlags;
        NativeArray<BiomeData> _biomes;

        readonly Dictionary<long, Chunk> _chunks = new Dictionary<long, Chunk>();
        readonly List<Chunk> _pendingGenerate = new List<Chunk>();
        readonly List<Chunk> _pendingMesh = new List<Chunk>();
        // Player edits are kept as an overlay so a chunk generated later (or a
        // neighbour whose halo touches an edited block) does not lose them.
        readonly Dictionary<Vector3Int, byte> _blockEdits = new Dictionary<Vector3Int, byte>();
        float _timer;

        public double LastGenerationBatchMilliseconds { get; private set; }
        public double LastMeshingBatchMilliseconds { get; private set; }
        public double GenerationTotalMilliseconds { get; private set; }
        public double MeshingTotalMilliseconds { get; private set; }
        public int GenerationBatchCount { get; private set; }
        public int MeshingBatchCount { get; private set; }

        static long Key(int x, int z) => ((long)x << 32) | (uint)z;
        static int ColumnCount => (Constants.ChunkWidth + 2) * (Constants.ChunkDepth + 2);
        // Expensive per-triangle disk diagnostics are enabled only by the CI
        // screenshot runner. Normal gameplay must not write a large audit file
        // for every chunk build.
        public static bool EnableMeshDiagnostics = false;

        void Awake()
        {
            try
            {
                InitInternal();
            }
            catch (Exception e)
            {
                // Unity disables a component whose Awake throws; write the error
                // to disk so the CI status file can surface the root cause.
                try
                {
                    System.IO.File.WriteAllText("chunkmanager_error.txt",
                        e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
                }
                catch { }
                throw;
            }
        }

        void InitInternal()
        {
            _blockFlags = new NativeArray<byte>((int)BlockDatabase.Count, Allocator.Persistent);
            for (int i = 0; i < BlockDatabase.Count; i++)
            {
                byte f = 0;
                var d = BlockDatabase.Defs[i];
                if (d.opaque) f |= 1;
                if (d.liquid) f |= 2;
                if (d.leaf) f |= 4;
                if (d.groundDetail) f |= 8;
                _blockFlags[i] = f;
            }

            _biomes = new NativeArray<BiomeData>(BiomeDatabase.Count, Allocator.Persistent);
            for (int i = 0; i < BiomeDatabase.Count; i++)
                _biomes[i] = BiomeDatabase.Biomes[i];

            EnsureMaterials();
        }

        bool _materialsReady;
        void EnsureMaterials()
        {
            if (_materialsReady) return;
            var (albedo, normal) = BlockTextureFactory.Build();
            _albedoArray = albedo;
            _normalArray = normal;
            OpaqueMaterial = MaterialFactory.CreateOpaque(albedo, normal);
            LeafMaterial = MaterialFactory.CreateLeaf(albedo, normal);
            WaterMaterial = MaterialFactory.CreateWater(
                new Color(0.12f, 0.42f, 0.48f, 1f),
                new Color(0.015f, 0.10f, 0.22f, 1f), false, albedo, normal);
            LavaMaterial = MaterialFactory.CreateWater(
                new Color(1.0f, 0.40f, 0.05f, 1f),
                new Color(0.35f, 0.05f, 0.0f, 1f), true, albedo, normal);
            _materialsReady = true;
        }

        void OnDestroy()
        {
            foreach (var kv in _chunks) kv.Value.Dispose();
            _chunks.Clear();
            _pendingGenerate.Clear();
            _pendingMesh.Clear();
            _blockEdits.Clear();
            if (_blockFlags.IsCreated) _blockFlags.Dispose();
            if (_biomes.IsCreated) _biomes.Dispose();
            if (OpaqueMaterial != null) UnityEngine.Object.Destroy(OpaqueMaterial);
            if (LeafMaterial != null) UnityEngine.Object.Destroy(LeafMaterial);
            if (WaterMaterial != null) UnityEngine.Object.Destroy(WaterMaterial);
            if (LavaMaterial != null) UnityEngine.Object.Destroy(LavaMaterial);
            if (_albedoArray != null) UnityEngine.Object.Destroy(_albedoArray);
            if (_normalArray != null) UnityEngine.Object.Destroy(_normalArray);
            OpaqueMaterial = null;
            LeafMaterial = null;
            WaterMaterial = null;
            LavaMaterial = null;
            _albedoArray = null;
            _normalArray = null;
        }

        // Removes all generated chunks and player edits. Used by Restart World;
        // it deliberately does not touch materials or the biome database.
        public void ResetWorld()
        {
            foreach (var kv in _chunks) kv.Value.Dispose();
            _chunks.Clear();
            _pendingGenerate.Clear();
            _pendingMesh.Clear();
            _blockEdits.Clear();
            LastGenerationBatchMilliseconds = 0;
            LastMeshingBatchMilliseconds = 0;
            GenerationTotalMilliseconds = 0;
            MeshingTotalMilliseconds = 0;
            GenerationBatchCount = 0;
            MeshingBatchCount = 0;
        }

        void Update()
        {
            UpdateFrameCount++;
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0) return;
            _timer = UpdateInterval;

            EnqueueVisibleChunks();
            ProcessQueues();
        }

        void EnqueueVisibleChunks()
        {
            if (PlayerTransform == null) return;
            var pos = PlayerTransform.position;
            int pcx = WorldXToChunk(pos.x);
            int pcz = WorldZToChunk(pos.z);

            for (int dx = -ViewDistance; dx <= ViewDistance; dx++)
            {
                for (int dz = -ViewDistance; dz <= ViewDistance; dz++)
                {
                    if (dx * dx + dz * dz > ViewDistance * ViewDistance) continue;

                    int cx = pcx + dx;
                    int cz = pcz + dz;
                    long k = Key(cx, cz);
                    if (_chunks.TryGetValue(k, out var chunk))
                    {
                        if (chunk.Generated && !chunk.Meshed) QueueMesh(chunk);
                        continue;
                    }

                    chunk = new Chunk(cx, cz);
                    chunk.Allocate();
                    chunk.GenerateQueued = true;
                    _chunks[k] = chunk;
                    _pendingGenerate.Add(chunk);
                }
            }

            // Unload with a small hysteresis band to avoid popping at the edge.
            List<long> toRemove = null;
            foreach (var kv in _chunks)
            {
                var c = kv.Value;
                if (Mathf.Abs(c.X - pcx) > ViewDistance + 1 ||
                    Mathf.Abs(c.Z - pcz) > ViewDistance + 1)
                {
                    (toRemove ??= new List<long>()).Add(kv.Key);
                }
            }
            if (toRemove != null)
            {
                foreach (var k in toRemove)
                {
                    var dead = _chunks[k];
                    _chunks.Remove(k);
                    _pendingGenerate.Remove(dead);
                    _pendingMesh.Remove(dead);
                    dead.Dispose();
                }
            }
        }

        void QueueMesh(Chunk chunk)
        {
            if (chunk.MeshQueued || chunk.Meshed) return;
            chunk.MeshQueued = true;
            _pendingMesh.Add(chunk);
        }

        void ProcessQueues()
        {
            // A small budget keeps the main thread responsive while still
            // filling the view distance quickly on a new world.
            const int generateBudget = 4;
            const int meshBudget = 4;

            int count = Math.Min(generateBudget, _pendingGenerate.Count);
            if (count > 0)
            {
                var batch = _pendingGenerate.GetRange(0, count).ToArray();
                _pendingGenerate.RemoveRange(0, count);
                ScheduleGenerate(batch);
            }

            count = Math.Min(meshBudget, _pendingMesh.Count);
            if (count > 0)
            {
                var batch = _pendingMesh.GetRange(0, count).ToArray();
                _pendingMesh.RemoveRange(0, count);
                ScheduleMesh(batch);
            }
        }

        void ScheduleGenerate(Chunk[] batch)
        {
            var generationWatch = System.Diagnostics.Stopwatch.StartNew();
            var handles = new JobHandle[batch.Length];

            for (int i = 0; i < batch.Length; i++)
            {
                var c = batch[i];
                var columns = new GenerateChunkJob
                {
                    seed = Seed,
                    chunkX = c.X,
                    chunkZ = c.Z,
                    biomes = _biomes,
                    voxels = c.Voxels,
                    biomeIds = c.BiomeIds
                };
                var columnHandle = columns.Schedule(ColumnCount, 1, default);

                // Trees are a dependent pass: parallel column jobs must finish
                // before any canopy writes to shared voxel storage.
                var trees = new PlaceTreesJob
                {
                    seed = Seed,
                    chunkX = c.X,
                    chunkZ = c.Z,
                    biomes = _biomes,
                    voxels = c.Voxels
                };
                handles[i] = trees.Schedule(columnHandle);
            }

            foreach (var h in handles) h.Complete();
            generationWatch.Stop();
            LastGenerationBatchMilliseconds = generationWatch.Elapsed.TotalMilliseconds;
            GenerationTotalMilliseconds += LastGenerationBatchMilliseconds;
            GenerationBatchCount++;

            // Finish every generation in the batch before synchronizing edges.
            // A neighbour can therefore supply its real boundary voxels even
            // when both chunks were queued together.
            for (int i = 0; i < batch.Length; i++)
            {
                var c = batch[i];
                ApplyEditsToHalo(c);
                c.MarkGenerated();
            }

            for (int i = 0; i < batch.Length; i++)
                SynchronizeChunkEdges(batch[i]);

            for (int i = 0; i < batch.Length; i++)
                QueueMesh(batch[i]);
        }

        // A chunk's halo is a view of the neighbouring real volume. Generation
        // alone does not update an already meshed neighbour, which can leave a
        // stale water or terrain face at a loaded edge. Copy only the shared
        // edges and rebuild just the chunks whose halo actually changed.
        void SynchronizeChunkEdges(Chunk c)
        {
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                if ((dx == 0) == (dz == 0)) continue; // only four cardinal neighbours
                var neighbor = GetChunk(c.X + dx, c.Z + dz);
                if (neighbor == null || !neighbor.Generated) continue;

                if (dx != 0)
                {
                    int cEdgeX = dx > 0 ? Constants.ChunkWidth - 1 : 0;
                    int nEdgeX = dx > 0 ? 0 : Constants.ChunkWidth - 1;
                    int cHaloX = dx > 0 ? Constants.ChunkWidth : -1;
                    int nHaloX = dx > 0 ? -1 : Constants.ChunkWidth;
                    bool cChanged = CopyXEdge(neighbor, nEdgeX, c, cHaloX);
                    bool nChanged = CopyXEdge(c, cEdgeX, neighbor, nHaloX);
                    if (cChanged) InvalidateMesh(c);
                    if (nChanged) InvalidateMesh(neighbor);
                }
                else
                {
                    int cEdgeZ = dz > 0 ? Constants.ChunkDepth - 1 : 0;
                    int nEdgeZ = dz > 0 ? 0 : Constants.ChunkDepth - 1;
                    int cHaloZ = dz > 0 ? Constants.ChunkDepth : -1;
                    int nHaloZ = dz > 0 ? -1 : Constants.ChunkDepth;
                    bool cChanged = CopyZEdge(neighbor, nEdgeZ, c, cHaloZ);
                    bool nChanged = CopyZEdge(c, cEdgeZ, neighbor, nHaloZ);
                    if (cChanged) InvalidateMesh(c);
                    if (nChanged) InvalidateMesh(neighbor);
                }
            }
        }

        void InvalidateMesh(Chunk c)
        {
            if (!c.Generated) return;
            c.MarkUnmeshed();
            QueueMesh(c);
        }

        bool CopyXEdge(Chunk source, int sourceX, Chunk target, int targetX)
        {
            bool changed = false;
            for (int y = 0; y < Constants.ChunkHeight; y++)
            for (int z = 0; z < Constants.ChunkDepth; z++)
            {
                byte block = source.GetBlock(sourceX, y, z);
                if (target.GetBlock(targetX, y, z) != block)
                {
                    target.SetBlock(targetX, y, z, block);
                    changed = true;
                }

                if (source.BiomeIds.IsCreated && target.BiomeIds.IsCreated)
                {
                    int sourceIndex = (sourceX + 1) + source.HaloWidth * (z + 1);
                    int targetIndex = (targetX + 1) + target.HaloWidth * (z + 1);
                    if (target.BiomeIds[targetIndex] != source.BiomeIds[sourceIndex])
                    {
                        target.BiomeIds[targetIndex] = source.BiomeIds[sourceIndex];
                        target.BiomeColors = null;
                        changed = true;
                    }
                }
            }
            return changed;
        }

        bool CopyZEdge(Chunk source, int sourceZ, Chunk target, int targetZ)
        {
            bool changed = false;
            for (int y = 0; y < Constants.ChunkHeight; y++)
            for (int x = 0; x < Constants.ChunkWidth; x++)
            {
                byte block = source.GetBlock(x, y, sourceZ);
                if (target.GetBlock(x, y, targetZ) != block)
                {
                    target.SetBlock(x, y, targetZ, block);
                    changed = true;
                }

                if (source.BiomeIds.IsCreated && target.BiomeIds.IsCreated)
                {
                    int sourceIndex = (x + 1) + source.HaloWidth * (sourceZ + 1);
                    int targetIndex = (x + 1) + target.HaloWidth * (targetZ + 1);
                    if (target.BiomeIds[targetIndex] != source.BiomeIds[sourceIndex])
                    {
                        target.BiomeIds[targetIndex] = source.BiomeIds[sourceIndex];
                        target.BiomeColors = null;
                        changed = true;
                    }
                }
            }
            return changed;
        }

        void ScheduleMesh(Chunk[] batch)
        {
            var meshingWatch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < batch.Length; i++)
            {
                var c = batch[i];
                var mbO = CreateMeshBuffers(16384, 32768);
                var mbL = CreateMeshBuffers(8192, 16384);
                var mbW = CreateMeshBuffers(8192, 16384);
                try
                {
                    var job = new GreedyMeshJob
                    {
                        voxels = c.Voxels,
                        blockFlags = _blockFlags,
                        chunkX = c.X,
                        chunkZ = c.Z,
                        seed = Seed,
                        opaque = mbO,
                        leaf = mbL,
                        liquid = mbW
                    };
                    job.Schedule().Complete();

                    EnsureRenderObject(c);
                    BuildMesh(c, mbO, OpaqueMaterial, ref c.OpaqueMesh, c.OpaqueRenderer);
                    BuildMesh(c, mbL, LeafMaterial, ref c.LeafMesh, c.LeafRenderer);
                    BuildMesh(c, mbW, HasLava(c) ? LavaMaterial : WaterMaterial, ref c.WaterMesh, c.WaterRenderer);
                    c.MarkMeshed();
                }
                catch (Exception e)
                {
                    c.MeshQueued = false;
                    c.MarkUnmeshed();
                    Debug.LogError($"[LestingCraft] Failed to mesh chunk {c.X},{c.Z}: {e}");
                }
                finally
                {
                    DisposeMeshBuffers(mbO);
                    DisposeMeshBuffers(mbL);
                    DisposeMeshBuffers(mbW);
                    c.MeshQueued = false;
                }
            }
            meshingWatch.Stop();
            LastMeshingBatchMilliseconds = meshingWatch.Elapsed.TotalMilliseconds;
            MeshingTotalMilliseconds += LastMeshingBatchMilliseconds;
            MeshingBatchCount++;
        }

        static MeshBuffers CreateMeshBuffers(int vertexCapacity, int indexCapacity) => new MeshBuffers
        {
            positions = new NativeList<float3>(vertexCapacity, Allocator.TempJob),
            normals = new NativeList<float3>(vertexCapacity, Allocator.TempJob),
            uvs = new NativeList<float2>(vertexCapacity, Allocator.TempJob),
            uvs2 = new NativeList<float2>(vertexCapacity, Allocator.TempJob),
            indices = new NativeList<int>(indexCapacity, Allocator.TempJob)
        };

        static void DisposeMeshBuffers(MeshBuffers mb)
        {
            if (mb.positions.IsCreated) mb.positions.Dispose();
            if (mb.normals.IsCreated) mb.normals.Dispose();
            if (mb.uvs.IsCreated) mb.uvs.Dispose();
            if (mb.uvs2.IsCreated) mb.uvs2.Dispose();
            if (mb.indices.IsCreated) mb.indices.Dispose();
        }

        static bool HasLava(Chunk c)
        {
            for (int y = 0; y < Constants.ChunkHeight; y++)
                for (int x = 0; x < Constants.ChunkWidth; x++)
                    for (int z = 0; z < Constants.ChunkDepth; z++)
                        if (c.GetBlock(x, y, z) == (byte)BlockType.Lava) return true;
            return false;
        }

        Color[] EnsureBiomeColors(Chunk c)
        {
            int colorCount = c.HaloWidth * c.HaloDepth;
            if (c.BiomeColors != null && c.BiomeColors.Length == colorCount) return c.BiomeColors;

            // Generation stores the biome ID in the same halo layout as the
            // voxels. Reusing it avoids a second, expensive terrain-field pass
            // for every chunk during meshing.
            var colors = new Color[colorCount];
            for (int z = -1; z <= Constants.ChunkDepth; z++)
            for (int x = -1; x <= Constants.ChunkWidth; x++)
            {
                int index = (x + 1) + c.HaloWidth * (z + 1);
                float3 tint = new float3(1f, 1f, 1f);
                if (c.BiomeIds.IsCreated)
                {
                    byte biome = c.BiomeIds[index];
                    if (biome < _biomes.Length) tint = _biomes[biome].tint;
                }
                colors[index] = new Color(
                    Mathf.Lerp(1f, tint.x, 0.18f),
                    Mathf.Lerp(1f, tint.y, 0.18f),
                    Mathf.Lerp(1f, tint.z, 0.18f), 1f);
            }
            c.BiomeColors = colors;
            return colors;
        }

        void BuildMesh(Chunk c, MeshBuffers mb, Material mat, ref Mesh mesh, MeshRenderer renderer)
        {
            if (EnableMeshDiagnostics) ValidateMeshBuffers(c, mb, mat != null ? mat.name : "null");
            Color[] biomeColors = EnsureBiomeColors(c);
            if (mesh == null)
                mesh = new Mesh { name = $"LC_{c.X}_{c.Z}" };
            // A single chunk can exceed 65k vertices; UInt16 indices silently
            // truncate or reject geometry on some platforms.
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.Clear();

            int vcount = mb.positions.Length;
            if (vcount > 0)
            {
                var verts = new Vector3[vcount];
                var norms = new Vector3[vcount];
                var uv = new Vector2[vcount];
                var uv2 = new Vector2[vcount];
                var colors = new Color[vcount];
                for (int i = 0; i < vcount; i++)
                {
                    verts[i] = new Vector3(mb.positions[i].x, mb.positions[i].y, mb.positions[i].z);
                    norms[i] = new Vector3(mb.normals[i].x, mb.normals[i].y, mb.normals[i].z);
                    uv[i] = mb.uvs[i];
                    uv2[i] = mb.uvs2[i];
                    int lx = Mathf.Clamp(Mathf.FloorToInt(mb.positions[i].x), -1, Constants.ChunkWidth);
                    int lz = Mathf.Clamp(Mathf.FloorToInt(mb.positions[i].z), -1, Constants.ChunkDepth);
                    colors[i] = biomeColors[(lx + 1) + c.HaloWidth * (lz + 1)];
                }
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uv);
                mesh.SetUVs(1, uv2);
                // Per-vertex biome tint interpolates across existing greedy
                // faces, softening transitions without changing their geometry.
                mesh.SetColors(colors);

                var tris = new int[mb.indices.Length];
                for (int i = 0; i < tris.Length; i++) tris[i] = mb.indices[i];
                mesh.SetTriangles(tris, 0);

                if (EnableMeshDiagnostics)
                {
                    // Optional CI diagnostic: verify that Unity's uploaded mesh
                    // still contains the exact source indices and normals.
                    var uploadedTris = mesh.GetTriangles(0);
                    var uploadedNormals = mesh.normals;
                    var uploadedVertices = mesh.vertices;
                    var uploadedUVs = mesh.uv;
                    var uploadedUV2s = new List<Vector2>();
                    mesh.GetUVs(1, uploadedUV2s);
                    int uploadTriMismatch = uploadedTris.Length != tris.Length ? 1 : 0;
                    int uploadNormalMismatch = uploadedNormals.Length != norms.Length ? 1 : 0;
                    int uploadPositionMismatch = uploadedVertices.Length != verts.Length ? 1 : 0;
                    int uploadUvMismatch = uploadedUVs.Length != uv.Length ? 1 : 0;
                    int uploadUv2Mismatch = uploadedUV2s.Count != uv2.Length ? 1 : 0;
                    int uploadTriangleCount = Math.Min(uploadedTris.Length, tris.Length);
                    for (int i = 0; i < uploadTriangleCount; i++)
                        if (uploadedTris[i] != tris[i]) uploadTriMismatch++;
                    int uploadNormalCount = Math.Min(uploadedNormals.Length, norms.Length);
                    for (int i = 0; i < uploadNormalCount; i++)
                        if (uploadedNormals[i] != norms[i]) uploadNormalMismatch++;
                    int uploadVertexCount = Math.Min(uploadedVertices.Length, verts.Length);
                    for (int i = 0; i < uploadVertexCount; i++)
                        if (uploadedVertices[i] != verts[i]) uploadPositionMismatch++;
                    int uploadUvCount = Math.Min(uploadedUVs.Length, uv.Length);
                    for (int i = 0; i < uploadUvCount; i++)
                        if (uploadedUVs[i] != uv[i]) uploadUvMismatch++;
                    int uploadUv2Count = Math.Min(uploadedUV2s.Count, uv2.Length);
                    for (int i = 0; i < uploadUv2Count; i++)
                        if (uploadedUV2s[i] != uv2[i]) uploadUv2Mismatch++;
                    string categoryName = mat != null ? mat.name : "null";
                    float uploadedSlice0 = uploadedUV2s.Count > 0 ? uploadedUV2s[0].x : -1f;
                    float uploadedFace0 = uploadedUV2s.Count > 0 ? uploadedUV2s[0].y : -1f;
                    string uv2Sample = vcount > 0
                        ? $"{uv2[0].x},{uv2[0].y}/{uploadedSlice0},{uploadedFace0}"
                        : "empty";
                    System.IO.File.AppendAllText("mesh_upload_validation.txt",
                        $"{c.X},{c.Z},{categoryName},v={vcount},i={tris.Length},uploadV={mesh.vertexCount},uploadI={uploadedTris.Length},triMismatch={uploadTriMismatch},normalMismatch={uploadNormalMismatch},positionMismatch={uploadPositionMismatch},uvMismatch={uploadUvMismatch},uv2Mismatch={uploadUv2Mismatch},uv2Sample={uv2Sample}\n");
                }
            }
            mesh.RecalculateBounds();

            if (renderer != null)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter != null) filter.sharedMesh = mesh;
                renderer.sharedMaterial = mat;
                renderer.enabled = vcount > 0;
            }
        }

        static void ValidateMeshBuffers(Chunk c, MeshBuffers mb, string category)
        {
            int vcount = mb.positions.Length;
            int zeroNormals = 0;
            int badQuadNormals = 0;
            int badQuadSlices = 0;
            for (int i = 0; i < mb.normals.Length; i++)
                if (mb.normals[i].x == 0f && mb.normals[i].y == 0f && mb.normals[i].z == 0f) zeroNormals++;
            int attributeCount = Math.Min(vcount, Math.Min(mb.normals.Length,
                Math.Min(mb.uvs.Length, mb.uvs2.Length)));
            for (int i = 0; i + 3 < attributeCount; i += 4)
            {
                if (mb.normals[i].x != mb.normals[i + 1].x || mb.normals[i].y != mb.normals[i + 1].y ||
                    mb.normals[i].z != mb.normals[i + 1].z || mb.normals[i].x != mb.normals[i + 2].x ||
                    mb.normals[i].y != mb.normals[i + 2].y || mb.normals[i].z != mb.normals[i + 2].z ||
                    mb.normals[i].x != mb.normals[i + 3].x || mb.normals[i].y != mb.normals[i + 3].y ||
                    mb.normals[i].z != mb.normals[i + 3].z) badQuadNormals++;
                if (mb.uvs2[i].x != mb.uvs2[i + 1].x || mb.uvs2[i].y != mb.uvs2[i + 1].y ||
                    mb.uvs2[i].x != mb.uvs2[i + 2].x || mb.uvs2[i].y != mb.uvs2[i + 2].y ||
                    mb.uvs2[i].x != mb.uvs2[i + 3].x || mb.uvs2[i].y != mb.uvs2[i + 3].y) badQuadSlices++;
            }

            int badQuadIndices = 0;
            int quadCount = vcount / 4;
            for (int q = 0; q < quadCount; q++)
            {
                int firstIndex = q * 6;
                if (firstIndex + 5 >= mb.indices.Length) { badQuadIndices++; continue; }
                for (int k = 0; k < 6; k++)
                {
                    int index = mb.indices[firstIndex + k];
                    if (index < q * 4 || index >= q * 4 + 4) badQuadIndices++;
                }
            }

            int degenerate = 0, badIndices = 0, crossQuad = 0, dotPositive = 0, dotNegative = 0;
            for (int i = 0; i + 2 < mb.indices.Length; i += 3)
            {
                int a = mb.indices[i], b = mb.indices[i + 1], d = mb.indices[i + 2];
                if (a < 0 || b < 0 || d < 0 || a >= vcount || b >= vcount || d >= vcount ||
                    a >= mb.normals.Length || b >= mb.normals.Length || d >= mb.normals.Length)
                {
                    badIndices++;
                    continue;
                }
                if (a / 4 != b / 4 || a / 4 != d / 4) crossQuad++;
                Vector3 pa = new Vector3(mb.positions[a].x, mb.positions[a].y, mb.positions[a].z);
                Vector3 pb = new Vector3(mb.positions[b].x, mb.positions[b].y, mb.positions[b].z);
                Vector3 pd = new Vector3(mb.positions[d].x, mb.positions[d].y, mb.positions[d].z);
                Vector3 cross = Vector3.Cross(pb - pa, pd - pa);
                if (cross.sqrMagnitude < 0.000001f) degenerate++;
                Vector3 n = new Vector3(mb.normals[a].x + mb.normals[b].x + mb.normals[d].x,
                    mb.normals[a].y + mb.normals[b].y + mb.normals[d].y,
                    mb.normals[a].z + mb.normals[b].z + mb.normals[d].z).normalized;
                float dot = Vector3.Dot(cross, n);
                if (dot > 0.000001f) dotPositive++;
                else if (dot < -0.000001f) dotNegative++;
            }

            int[] sliceCounts = new int[BlockDatabase.Count];
            for (int i = 0; i < vcount; i++)
            {
                int slice = (int)mb.uvs2[i].x;
                if (slice >= 0 && slice < sliceCounts.Length) sliceCounts[slice]++;
            }
            System.IO.File.AppendAllText("mesh_validation.txt",
                $"{c.X},{c.Z},{category},v={vcount},i={mb.indices.Length}," +
                $"lens={mb.positions.Length}/{mb.normals.Length}/{mb.uvs.Length}/{mb.uvs2.Length}/{mb.indices.Length}," +
                $"zeroN={zeroNormals},badQuadN={badQuadNormals},badQuadSlice={badQuadSlices}," +
                $"degenerate={degenerate},badIndex={badIndices},crossQuad={crossQuad},badQuadIndices={badQuadIndices},dot+/-={dotPositive}/{dotNegative}," +
                $"slices={string.Join(",", sliceCounts)}\n");

            // Temporary geometry diagnostic: counts alone do not establish that
            // the uploaded triangles occupy the expected local-space volume.
            if (vcount > 0)
            {
                float3 min = mb.positions[0];
                float3 max = mb.positions[0];
                for (int i = 1; i < vcount; i++)
                {
                    min = Unity.Mathematics.math.min(min, mb.positions[i]);
                    max = Unity.Mathematics.math.max(max, mb.positions[i]);
                }
                float3 p0 = mb.positions[0];
                float3 p1 = mb.positions[1];
                float3 p2 = mb.positions[2];
                float3 p3 = mb.positions[3];
                System.IO.File.AppendAllText("mesh_geometry_validation.txt",
                    $"{c.X},{c.Z},{category},min={min.x},{min.y},{min.z},max={max.x},{max.y},{max.z}," +
                    $"p0={p0.x},{p0.y},{p0.z},p1={p1.x},{p1.y},{p1.z},p2={p2.x},{p2.y},{p2.z},p3={p3.x},{p3.y},{p3.z}," +
                    $"firstIndices={mb.indices[0]},{mb.indices[1]},{mb.indices[2]},{mb.indices[3]},{mb.indices[4]},{mb.indices[5]}\n");
                DumpQuadGeometry(c, mb, category);
            }
        }

        static float Axis(float3 p, int axis) => axis == 0 ? p.x : axis == 1 ? p.y : p.z;

        // Compact source-quad dump for offline duplicate/coplanar-face checks.
        // Each record describes one greedy quad in chunk-local coordinates.
        static void DumpQuadGeometry(Chunk c, MeshBuffers mb, string category)
        {
            using (var writer = new System.IO.StreamWriter("mesh_quads.txt", true))
            {
                for (int q = 0; q + 3 < mb.positions.Length; q += 4)
                {
                    float3 p0 = mb.positions[q];
                    float3 p1 = mb.positions[q + 1];
                    float3 p2 = mb.positions[q + 2];
                    float3 n = mb.normals[q];
                    int d = Mathf.Abs(n.x) >= Mathf.Abs(n.y) && Mathf.Abs(n.x) >= Mathf.Abs(n.z) ? 0 :
                        Mathf.Abs(n.y) >= Mathf.Abs(n.z) ? 1 : 2;
                    int sign = Axis(n, d) >= 0f ? 1 : -1;
                    int u = (d + 1) % 3;
                    int v = (d + 2) % 3;
                    int bx = Mathf.RoundToInt(Axis(p0, 0));
                    int by = Mathf.RoundToInt(Axis(p0, 1));
                    int bz = Mathf.RoundToInt(Axis(p0, 2));
                    int w = Mathf.RoundToInt(Axis(p1, u) - Axis(p0, u));
                    int h = Mathf.RoundToInt(Axis(p2, v) - Axis(p0, v));
                    int id = Mathf.RoundToInt(mb.uvs2[q].x);
                    int internalFace = Mathf.RoundToInt(mb.uvs2[q].y);
                    // Crossed vegetation quads are not axis-aligned greedy
                    // rectangles; keep them out of the rectangle duplicate audit.
                    if (internalFace >= 2) continue;
                    writer.WriteLine($"Q,{c.X},{c.Z},{category},{id},{d},{sign},{bx},{by},{bz},{u},{v},{w},{h},{internalFace}");
                }
            }
        }

        void EnsureRenderObject(Chunk c)
        {
            if (c.RenderObject != null) return;
            var go = new GameObject($"Chunk_{c.X}_{c.Z}");
            c.RenderObject = go;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(c.X * Constants.ChunkWidth, 0, c.Z * Constants.ChunkDepth);
            // Use three explicit category renderers so empty categories can
            // appear after editing without rebuilding the whole chunk object.
            c.OpaqueRenderer = CreatePart(go, "Opaque", true);
            c.LeafRenderer = CreatePart(go, "Leaves", true);
            c.WaterRenderer = CreatePart(go, "Liquid", false);
        }

        static MeshRenderer CreatePart(GameObject parent, string name, bool castShadows)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent.transform, false);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.enabled = false;
            return renderer;
        }

        // World <-> chunk helpers
        public static int WorldXToChunk(float x) => (int)Mathf.Floor(x / Constants.ChunkWidth);
        public static int WorldZToChunk(float z) => (int)Mathf.Floor(z / Constants.ChunkDepth);
        public static int WorldYToChunk(float y) => (int)Mathf.Floor(y / Constants.ChunkHeight);

        public Chunk GetChunk(int cx, int cz) =>
            _chunks.TryGetValue(Key(cx, cz), out var c) ? c : null;

        public byte GetBlock(int worldX, int worldY, int worldZ)
        {
            if (worldY < 0 || worldY >= Constants.ChunkHeight) return (byte)BlockType.Air;
            var editKey = new Vector3Int(worldX, worldY, worldZ);
            if (_blockEdits.TryGetValue(editKey, out byte edited)) return edited;

            int cx = WorldXToChunk(worldX);
            int cz = WorldZToChunk(worldZ);
            var c = GetChunk(cx, cz);
            if (c == null || !c.Generated) return (byte)BlockType.Air;
            int lx = worldX - cx * Constants.ChunkWidth;
            int lz = worldZ - cz * Constants.ChunkDepth;
            return c.GetBlock(lx, worldY, lz);
        }

        public void SetBlock(int worldX, int worldY, int worldZ, byte block)
        {
            if (worldY < 0 || worldY >= Constants.ChunkHeight) return;
            var editKey = new Vector3Int(worldX, worldY, worldZ);
            _blockEdits[editKey] = block;

            // Update every loaded chunk whose real volume or halo contains the
            // edited voxel. This covers all six face neighbours, including the
            // diagonal halo cases used by the mesher.
            foreach (var kv in _chunks)
            {
                var c = kv.Value;
                if (!c.Generated) continue;
                int lx = worldX - c.X * Constants.ChunkWidth;
                int lz = worldZ - c.Z * Constants.ChunkDepth;
                if (lx < -1 || lx > Constants.ChunkWidth || lz < -1 || lz > Constants.ChunkDepth) continue;
                c.SetBlock(lx, worldY, lz, block);
                c.MarkUnmeshed();
                QueueMesh(c);
            }
        }

        void ApplyEditsToHalo(Chunk c)
        {
            if (_blockEdits.Count == 0) return;
            int minX = c.X * Constants.ChunkWidth - 1;
            int maxX = minX + Constants.ChunkWidth + 1;
            int minZ = c.Z * Constants.ChunkDepth - 1;
            int maxZ = minZ + Constants.ChunkDepth + 1;
            foreach (var edit in _blockEdits)
            {
                var p = edit.Key;
                if (p.x < minX || p.x > maxX || p.z < minZ || p.z > maxZ || p.y < 0 || p.y >= Constants.ChunkHeight) continue;
                c.SetBlock(p.x - c.X * Constants.ChunkWidth, p.y, p.z - c.Z * Constants.ChunkDepth, edit.Value);
            }
        }

        // Returns the first free Y above the highest solid block, or -1 when
        // the column is not generated yet. Water and non-solid details are ignored.
        public int GetSurfaceHeight(int worldX, int worldZ)
        {
            for (int y = Constants.ChunkHeight - 1; y >= 0; y--)
            {
                byte b = GetBlock(worldX, y, worldZ);
                // Solid tree trunks and rocks still count as standing surfaces.
                if (b != (byte)BlockType.Air && BlockDatabase.Get(b).solid) return y + 1;
            }
            return -1;
        }

        // Finds a dry, reasonably flat spawn without waiting for chunks to be
        // meshed. The preferred coordinates remain useful for custom maps; a
        // deterministic spiral searches outward if that point is ocean or a tree.
        public Vector3 FindSpawnPosition(float preferredX, float preferredZ)
        {
            if (_biomes.IsCreated)
            {
                var field = new TerrainField { seed = Seed, biomes = _biomes };
                int centerX = Mathf.RoundToInt(preferredX);
                int centerZ = Mathf.RoundToInt(preferredZ);
                for (int radius = 0; radius <= 256; radius += 16)
                {
                    int samples = radius == 0 ? 1 : Mathf.Max(8, radius / 4);
                    for (int i = 0; i < samples; i++)
                    {
                        float angle = samples == 1 ? 0f : i * Mathf.PI * 2f / samples;
                        int x = centerX + (radius == 0 ? 0 : Mathf.RoundToInt(Mathf.Cos(angle) * radius));
                        int z = centerZ + (radius == 0 ? 0 : Mathf.RoundToInt(Mathf.Sin(angle) * radius));
                        ColumnInfo c = field.GetHeight(x, z);
                        if (c.height < Constants.SeaLevel + 3 || c.height > Constants.SeaLevel + 38) continue;

                        uint treeHash = MathUtil.Hash3(x, z, 0, Seed + 777);
                        float treeRoll = (float)(treeHash >> 1) / 2147483647f;
                        if (c.treeType != 0 && treeRoll < c.treeDensity) continue;

                        int left = field.GetHeight(x - 2, z).height;
                        int right = field.GetHeight(x + 2, z).height;
                        int back = field.GetHeight(x, z - 2).height;
                        int front = field.GetHeight(x, z + 2).height;
                        int slope = Mathf.Max(Mathf.Abs(left - c.height), Mathf.Abs(right - c.height));
                        slope = Mathf.Max(slope, Mathf.Abs(back - c.height));
                        slope = Mathf.Max(slope, Mathf.Abs(front - c.height));
                        if (slope > 12) continue;
                        return new Vector3(x + 0.5f, c.height + 0.1f, z + 0.5f);
                    }
                }
            }
            return new Vector3(preferredX, 120f, preferredZ);
        }

        public int ChunkCount => _chunks.Count;
        public int BlockEditCount => _blockEdits.Count;
        public bool IsLoaded(int cx, int cz) => _chunks.TryGetValue(Key(cx, cz), out var c) && c.Generated;

        public Dictionary<Vector3Int, byte> GetBlockEditsSnapshot()
        {
            return new Dictionary<Vector3Int, byte>(_blockEdits);
        }

        public void ApplyBlockEdits(IEnumerable<KeyValuePair<Vector3Int, byte>> edits)
        {
            _blockEdits.Clear();
            if (edits != null)
            {
                foreach (var edit in edits)
                {
                    var p = edit.Key;
                    if (p.y < 0 || p.y >= Constants.ChunkHeight) continue;
                    _blockEdits[p] = edit.Value;
                }
            }
            foreach (var kv in _chunks)
            {
                var c = kv.Value;
                if (!c.Generated) continue;
                ApplyEditsToHalo(c);
                InvalidateMesh(c);
            }
        }

        // Temporary CI inventory: distinguish active renderers from historical
        // mesh-validation rows left by chunks that were unloaded earlier.
        public void WriteRenderAudit()
        {
            var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            var lines = new List<string>();
            int enabledCount = 0;
            foreach (var renderer in renderers)
            {
                if (renderer.enabled) enabledCount++;
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = filter != null ? filter.sharedMesh : null;
                int vertexCount = mesh != null ? mesh.vertexCount : -1;
                string materialName = renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "null";
                int materialId = renderer.sharedMaterial != null
                    ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(renderer.sharedMaterial) : 0;
                float diagnosticMode = renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null &&
                    renderer.sharedMaterial.HasProperty("_DiagnosticMode")
                    ? renderer.sharedMaterial.GetFloat("_DiagnosticMode") : -1f;
                lines.Add($"{renderer.name},{renderer.gameObject.activeInHierarchy},{renderer.enabled}," +
                    $"{renderer.transform.position.x},{renderer.transform.position.y},{renderer.transform.position.z}," +
                    $"{vertexCount},{materialName},{materialId},{diagnosticMode}");
            }
            var activeChunks = new List<string>();
            foreach (var kv in _chunks)
            {
                var chunk = kv.Value;
                if (chunk.RenderObject != null && chunk.RenderObject.activeInHierarchy)
                    activeChunks.Add($"{chunk.X},{chunk.Z}");
            }
            System.IO.File.WriteAllText("render_audit.txt",
                $"renderers={renderers.Length},enabled={enabledCount},chunks={_chunks.Count},activeRenderObjects={activeChunks.Count}\n" +
                $"activeChunks={string.Join(";", activeChunks)}\n" + string.Join("\n", lines));
        }

        public void WritePerformanceAudit(float frameMilliseconds, float frameMillisecondsAverage)
        {
            long opaqueVertices = 0, leafVertices = 0, waterVertices = 0;
            long opaqueTriangles = 0, leafTriangles = 0, waterTriangles = 0;
            int opaqueDraws = 0, leafDraws = 0, waterDraws = 0;
            foreach (var kv in _chunks)
            {
                var c = kv.Value;
                if (c.OpaqueMesh != null)
                {
                    opaqueVertices += c.OpaqueMesh.vertexCount;
                    opaqueTriangles += c.OpaqueMesh.triangles.Length / 3;
                    if (c.OpaqueRenderer != null && c.OpaqueRenderer.enabled) opaqueDraws++;
                }
                if (c.LeafMesh != null)
                {
                    leafVertices += c.LeafMesh.vertexCount;
                    leafTriangles += c.LeafMesh.triangles.Length / 3;
                    if (c.LeafRenderer != null && c.LeafRenderer.enabled) leafDraws++;
                }
                if (c.WaterMesh != null)
                {
                    waterVertices += c.WaterMesh.vertexCount;
                    waterTriangles += c.WaterMesh.triangles.Length / 3;
                    if (c.WaterRenderer != null && c.WaterRenderer.enabled) waterDraws++;
                }
            }
            string line = System.FormattableString.Invariant(
                $"generationBatchMs={LastGenerationBatchMilliseconds:F3};generationTotalMs={GenerationTotalMilliseconds:F3};generationBatches={GenerationBatchCount};meshingBatchMs={LastMeshingBatchMilliseconds:F3};meshingTotalMs={MeshingTotalMilliseconds:F3};meshingBatches={MeshingBatchCount};frameMs={frameMilliseconds:F3};frameMsAverage={frameMillisecondsAverage:F3};frameSamples=16;diagnosticsEnabled={(EnableMeshDiagnostics ? 1 : 0)};chunks={_chunks.Count};opaqueDraws={opaqueDraws};leafDraws={leafDraws};waterDraws={waterDraws};opaqueVertices={opaqueVertices};leafVertices={leafVertices};waterVertices={waterVertices};opaqueTriangles={opaqueTriangles};leafTriangles={leafTriangles};waterTriangles={waterTriangles};totalTriangles={opaqueTriangles + leafTriangles + waterTriangles}\n");
            System.IO.File.WriteAllText("performance_audit.txt", line);
        }

        // diagnostic: how many times Update has run this session
        public int UpdateFrameCount;
    }
}
