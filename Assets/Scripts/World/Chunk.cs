using UnityEngine;
using Unity.Collections;

namespace LestingCraft
{
    // One 16x256x16 chunk. Voxel storage is a haloed NativeArray (real chunk
    // sits inside a 1-block halo so neighbour data is always in-bounds).
    public class Chunk
    {
        public readonly int X;
        public readonly int Z;
        public bool Generated { get; private set; }
        public bool Meshed { get; private set; }

        // Queue flags prevent the streaming loop from enqueueing the same chunk
        // repeatedly while a job is already in flight.
        public bool GenerateQueued { get; set; }
        public bool MeshQueued { get; set; }

        public NativeArray<byte> Voxels;
        // Biome ID per haloed column, written by GenerateChunkJob. Meshing can
        // reuse it for tinting instead of evaluating the terrain field again.
        public NativeArray<byte> BiomeIds;

        // Visual-only biome tint samples in haloed column space. These are
        // mesh colors, not voxel data, and never affect collision or streaming.
        public Color[] BiomeColors;

        // haloed dims
        public int HaloWidth => Constants.ChunkWidth + 2;
        public int HaloDepth => Constants.ChunkDepth + 2;
        public int HaloHeight => Constants.ChunkHeight + 2;

        public Mesh OpaqueMesh;
        public Mesh LeafMesh;
        public Mesh WaterMesh;
        public GameObject RenderObject;
        public MeshRenderer OpaqueRenderer;
        public MeshRenderer LeafRenderer;
        public MeshRenderer WaterRenderer;

        public Chunk(int x, int z)
        {
            X = x;
            Z = z;
        }

        public void Allocate()
        {
            Voxels = new NativeArray<byte>(
                HaloWidth * HaloDepth * HaloHeight, Allocator.Persistent);
            BiomeIds = new NativeArray<byte>(HaloWidth * HaloDepth, Allocator.Persistent);
        }

        public byte GetBlock(int lx, int ly, int lz)
        {
            // lx/ly/lz in local (0..W-1) chunk coords; halo accesses allowed
            if (!Voxels.IsCreated) return (byte)BlockType.Air;
            int xi = lx + 1;
            int yi = ly + 1;
            int zi = lz + 1;
            if (xi < 0 || xi >= HaloWidth || yi < 0 || yi >= HaloHeight || zi < 0 || zi >= HaloDepth)
                return (byte)BlockType.Air;
            return Voxels[xi + HaloWidth * (zi + HaloDepth * yi)];
        }

        public void SetBlock(int lx, int ly, int lz, byte block)
        {
            int xi = lx + 1;
            int yi = ly + 1;
            int zi = lz + 1;
            if (xi < 0 || xi >= HaloWidth || yi < 0 || yi >= HaloHeight || zi < 0 || zi >= HaloDepth)
                return;
            Voxels[xi + HaloWidth * (zi + HaloDepth * yi)] = block;
        }

        public void MarkGenerated()
        {
            Generated = true;
            GenerateQueued = false;
        }

        public void MarkMeshed()
        {
            Meshed = true;
            MeshQueued = false;
        }

        public void MarkUnmeshed() => Meshed = false;

        public void Dispose()
        {
            if (Voxels.IsCreated) Voxels.Dispose();
            if (BiomeIds.IsCreated) BiomeIds.Dispose();
            Voxels = default;
            BiomeIds = default;
            DestroyMeshes();
            DestroyRenderObject();
        }

        // Meshes can be rebuilt without destroying the render hierarchy. This
        // is important when a player places the first leaf or liquid block in
        // a chunk that previously had no mesh for that category.
        public void DestroyMeshes()
        {
            if (OpaqueMesh != null) { Object.Destroy(OpaqueMesh); OpaqueMesh = null; }
            if (LeafMesh != null) { Object.Destroy(LeafMesh); LeafMesh = null; }
            if (WaterMesh != null) { Object.Destroy(WaterMesh); WaterMesh = null; }
            Meshed = false;
        }

        public void DestroyRenderObject()
        {
            if (RenderObject != null) Object.Destroy(RenderObject);
            RenderObject = null;
            OpaqueRenderer = null;
            LeafRenderer = null;
            WaterRenderer = null;
            Meshed = false;
        }
    }
}
