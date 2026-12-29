using UnityEngine;
using Unity.Collections;
using Unity.Jobs;
using Unity.Burst;
using Unity.Mathematics;
using System.Collections.Generic;

namespace LestingCraft
{
    // Streams chunks around the player: schedules Burst generation + greedy meshing,
    // builds the three category meshes (opaque / leaf / liquid) per chunk and unloads
    // chunks that fall outside the view radius.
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

        // block flags for the mesher: bit0 opaque, bit1 liquid, bit2 leaf
        NativeArray<byte> _blockFlags;
        NativeArray<BiomeData> _biomes;

        Dictionary<long, Chunk> _chunks = new Dictionary<long, Chunk>();
        List<Chunk> _pendingGenerate = new List<Chunk>();
        List<Chunk> _pendingMesh = new List<Chunk>();
        float _timer;

        static long Key(int x, int z) => ((long)x << 32) | (uint)(z + 100000);

        void Awake()
        {
            try
            {
                InitInternal();
            }
            catch (System.Exception e)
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
            OpaqueMaterial = MaterialFactory.CreateOpaque(albedo, normal);
            LeafMaterial = MaterialFactory.CreateLeaf(albedo, normal);
            WaterMaterial = MaterialFactory.CreateWater(
                new Color(0.25f, 0.70f, 0.80f, 1f),
                new Color(0.02f, 0.18f, 0.35f, 1f), false);
            LavaMaterial = MaterialFactory.CreateWater(
                new Color(1.0f, 0.40f, 0.05f, 1f),
                new Color(0.35f, 0.05f, 0.0f, 1f), true);
            _materialsReady = true;
        }

        void OnDestroy()
        {
            foreach (var kv in _chunks) kv.Value.Dispose();
            _chunks.Clear();
            if (_blockFlags.IsCreated) _blockFlags.Dispose();
            if (_biomes.IsCreated) _biomes.Dispose();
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
            var pos = PlayerTransform != null ? PlayerTransform.position : Vector3.zero;
            int pcx = WorldXToChunk(pos.x);
            int pcz = WorldZToChunk(pos.z);

            for (int dx = -ViewDistance; dx <= ViewDistance; dx++)
            {
                for (int dz = -ViewDistance; dz <= ViewDistance; dz++)
                {
                    int cx = pcx + dx;
                    int cz = pcz + dz;
                    if (dx * dx + dz * dz > ViewDistance * ViewDistance) continue;

                    long k = Key(cx, cz);
                    if (_chunks.TryGetValue(k, out var chunk))
                    {
                        if (chunk.Generated && !chunk.Meshed) _pendingMesh.Add(chunk);
                        continue;
                    }

                    chunk = new Chunk(cx, cz);
                    chunk.Allocate();
                    _chunks[k] = chunk;
                    _pendingGenerate.Add(chunk);
                }
            }

            // unload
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
                    _pendingGenerate.RemoveAll(c => c.X == dead.X && c.Z == dead.Z);
                    _pendingMesh.RemoveAll(c => c.X == dead.X && c.Z == dead.Z);
                    dead.Dispose();
                }
            }
        }

        void ProcessQueues()
        {
            // one generation job per frame batch (job itself is parallel internally)
            while (_pendingGenerate.Count > 0)
            {
                var batch = _pendingGenerate.ToArray();
                _pendingGenerate.Clear();
                ScheduleGenerate(batch);
            }

            while (_pendingMesh.Count > 0)
            {
                var batch = _pendingMesh.ToArray();
                _pendingMesh.Clear();
                ScheduleMesh(batch);
            }
        }

        void ScheduleGenerate(Chunk[] batch)
        {
            var handles = new JobHandle[batch.Length];

            for (int i = 0; i < batch.Length; i++)
            {
                var c = batch[i];

                var job = new GenerateChunkJob
                {
                    seed = Seed,
                    chunkX = c.X,
                    chunkZ = c.Z,
                    biomes = _biomes,
                    voxels = c.Voxels
                };

                handles[i] = job.Schedule(c.Voxels.Length, 1, default);
            }

            foreach (var h in handles) h.Complete();

            for (int i = 0; i < batch.Length; i++)
                batch[i].MarkGenerated();
        }

        void ScheduleMesh(Chunk[] batch)
        {
            for (int i = 0; i < batch.Length; i++)
            {
                var c = batch[i];

                var mbO = new MeshBuffers
                {
                    positions = new NativeList<float3>(16384, Allocator.TempJob),
                    normals = new NativeList<float3>(16384, Allocator.TempJob),
                    uvs = new NativeList<float2>(16384, Allocator.TempJob),
                    uvs2 = new NativeList<float2>(16384, Allocator.TempJob),
                    indices = new NativeList<int>(32768, Allocator.TempJob)
                };
                var mbL = new MeshBuffers
                {
                    positions = new NativeList<float3>(8192, Allocator.TempJob),
                    normals = new NativeList<float3>(8192, Allocator.TempJob),
                    uvs = new NativeList<float2>(8192, Allocator.TempJob),
                    uvs2 = new NativeList<float2>(8192, Allocator.TempJob),
                    indices = new NativeList<int>(16384, Allocator.TempJob)
                };
                var mbW = new MeshBuffers
                {
                    positions = new NativeList<float3>(8192, Allocator.TempJob),
                    normals = new NativeList<float3>(8192, Allocator.TempJob),
                    uvs = new NativeList<float2>(8192, Allocator.TempJob),
                    uvs2 = new NativeList<float2>(8192, Allocator.TempJob),
                    indices = new NativeList<int>(16384, Allocator.TempJob)
                };

                var job = new GreedyMeshJob
                {
                    voxels = c.Voxels,
                    blockFlags = _blockFlags,
                    chunkX = c.X,
                    chunkZ = c.Z,
                    opaque = mbO,
                    leaf = mbL,
                    liquid = mbW
                };
                var handle = job.Schedule();
                handle.Complete();

                BuildMesh(c, mbO, OpaqueMaterial, ref c.OpaqueMesh);
                BuildMesh(c, mbL, LeafMaterial, ref c.LeafMesh);
                BuildMesh(c, mbW, HasLava(c) ? LavaMaterial : WaterMaterial, ref c.WaterMesh);

                c.MarkMeshed();
                EnsureRenderObject(c);
            }
        }

        static bool HasLava(Chunk c)
        {
            // quick scan: any lava block in this chunk
            for (int y = 1; y < Constants.ChunkHeight + 1; y += 4)
                for (int x = 1; x < Constants.ChunkWidth + 1; x += 4)
                    for (int z = 1; z < Constants.ChunkDepth + 1; z += 4)
                        if (c.GetBlock(x, y, z) == (byte)BlockType.Lava) return true;
            return false;
        }

        static void BuildMesh(Chunk c, MeshBuffers mb, Material mat, ref Mesh mesh)
        {
            if (mesh == null)
                mesh = new Mesh { name = $"{c.X}_{c.Z}" };
            mesh.Clear();

            int vcount = mb.positions.Length;
            if (vcount == 0)
            {
                mesh.RecalculateNormals();
                return;
            }

            var verts = new Vector3[vcount];
            var norms = new Vector3[vcount];
            var uv = new Vector2[vcount];
            var uv2 = new Vector2[vcount];
            for (int i = 0; i < vcount; i++)
            {
                verts[i] = new Vector3(mb.positions[i].x, mb.positions[i].y, mb.positions[i].z);
                norms[i] = new Vector3(mb.normals[i].x, mb.normals[i].y, mb.normals[i].z);
                uv[i] = mb.uvs[i];
                uv2[i] = mb.uvs2[i];
            }
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, uv2);

            var tris = new int[mb.indices.Length];
            for (int i = 0; i < tris.Length; i++) tris[i] = mb.indices[i];
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            mb.positions.Dispose();
            mb.normals.Dispose();
            mb.uvs.Dispose();
            mb.uvs2.Dispose();
            mb.indices.Dispose();
        }

        void EnsureRenderObject(Chunk c)
        {
            if (c.RenderObject != null) return;
            var go = new GameObject($"Chunk_{c.X}_{c.Z}", typeof(MeshFilter), typeof(MeshRenderer));
            c.RenderObject = go;
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(c.X * Constants.ChunkWidth, 0, c.Z * Constants.ChunkDepth);
            SetMesh(go, c.OpaqueMesh, OpaqueMaterial);
            AddMesh(go, c.LeafMesh, LeafMaterial);
            AddMesh(go, c.WaterMesh, WaterMaterial);
        }

        static void SetMesh(GameObject go, Mesh m, Material mat)
        {
            var mf = go.GetComponent<MeshFilter>();
            mf.mesh = m;
            var r = go.GetComponent<MeshRenderer>();
            r.material = mat;
        }

        // Chunk renders all three category meshes as separate MeshRenderers on child GOs.
        static void AddMesh(GameObject parent, Mesh m, Material mat)
        {
            if (m == null || m.vertexCount == 0) return;
            var go = new GameObject("_part", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent.transform, false);
            go.GetComponent<MeshFilter>().mesh = m;
            go.GetComponent<MeshRenderer>().material = mat;
        }

        // World <-> chunk helpers
        public static int WorldXToChunk(float x) => (int)Mathf.Floor(x / Constants.ChunkWidth);
        public static int WorldZToChunk(float z) => (int)Mathf.Floor(z / Constants.ChunkDepth);
        public static int WorldYToChunk(float y) => (int)Mathf.Floor(y / Constants.ChunkHeight);

        public Chunk GetChunk(int cx, int cz) =>
            _chunks.TryGetValue(Key(cx, cz), out var c) ? c : null;

        public byte GetBlock(int worldX, int worldY, int worldZ)
        {
            int cx = WorldXToChunk(worldX);
            int cz = WorldZToChunk(worldZ);
            var c = GetChunk(cx, cz);
            if (c == null || !c.Generated) return (byte)BlockType.Air;
            int lx = worldX - cx * Constants.ChunkWidth;
            int lz = worldZ - cz * Constants.ChunkDepth;
            int ly = worldY;
            if (lx < 0 || lx >= Constants.ChunkWidth || lz < 0 || lz >= Constants.ChunkDepth ||
                ly < 0 || ly >= Constants.ChunkHeight) return (byte)BlockType.Air;
            return c.GetBlock(lx, ly, lz);
        }

        public void SetBlock(int worldX, int worldY, int worldZ, byte block)
        {
            int cx = WorldXToChunk(worldX);
            int cz = WorldZToChunk(worldZ);
            var c = GetChunk(cx, cz);
            if (c == null || !c.Generated) return;
            int lx = worldX - cx * Constants.ChunkWidth;
            int lz = worldZ - cz * Constants.ChunkDepth;
            if (lx < 0 || lx >= Constants.ChunkWidth || lz < 0 || lz >= Constants.ChunkDepth ||
                worldY < 0 || worldY >= Constants.ChunkHeight) return;
            c.SetBlock(lx, worldY, lz, block);

            // rebuild this chunk's meshes (and neighbours touching the edited column)
            RemeshChunk(c);
            RemeshNeighboursIfNeeded(c, lx, worldY, lz);
        }

        void RemeshChunk(Chunk c)
        {
            c.MarkUnmeshed();
            c.DestroyMeshes();
            _pendingMesh.Add(c);
        }

        void RemeshNeighboursIfNeeded(Chunk c, int lx, int ly, int lz)
        {
            int[] dx = { -1, 1, 0, 0, 0, 0 };
            int[] dz = { 0, 0, -1, 1, 0, 0 };
            for (int i = 0; i < 4; i++)
            {
                int nx = lx + dx[i];
                int nz = lz + dz[i];
                if (nx < 0 || nx >= Constants.ChunkWidth || nz < 0 || nz >= Constants.ChunkDepth)
                {
                    int nxc = c.X + dx[i];
                    int nzc = c.Z + dz[i];
                    var nb = GetChunk(nxc, nzc);
                    if (nb != null && nb.Generated && nb.Meshed)
                        RemeshChunk(nb);
                }
            }
        }

        public int ChunkCount => _chunks.Count;
        public bool IsLoaded(int cx, int cz) => _chunks.TryGetValue(Key(cx, cz), out var c) && c.Generated;

        // diagnostic: how many times Update has run this session
        public int UpdateFrameCount;
    }
}
