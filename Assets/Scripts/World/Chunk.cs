using UnityEngine;
using Unity.Collections;
using Unity.Jobs;
using LestingCraft;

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

        public NativeArray<byte> Voxels;

        // haloed dims
        public int HaloWidth => Constants.ChunkWidth + 2;
        public int HaloDepth => Constants.ChunkDepth + 2;
        public int HaloHeight => Constants.ChunkHeight + 2;

        public Mesh OpaqueMesh;
        public Mesh LeafMesh;
        public Mesh WaterMesh;
        public GameObject RenderObject;

        public Chunk(int x, int z)
        {
            X = x;
            Z = z;
        }

        public void Allocate()
        {
            Voxels = new NativeArray<byte>(
                HaloWidth * HaloDepth * HaloHeight, Allocator.Persistent);
        }

        public byte GetBlock(int lx, int ly, int lz)
        {
            // lx/ly/lz in local (0..W-1) chunk coords; halo accesses allowed
            int xi = lx + 1;
            int yi = ly + 1;
            int zi = lz + 1;
            return Voxels[xi + HaloWidth * (zi + HaloDepth * yi)];
        }

        public void SetBlock(int lx, int ly, int lz, byte block)
        {
            int xi = lx + 1;
            int yi = ly + 1;
            int zi = lz + 1;
            Voxels[xi + HaloWidth * (zi + HaloDepth * yi)] = block;
        }

        public void MarkGenerated() => Generated = true;
        public void MarkMeshed() => Meshed = true;
        public void MarkUnmeshed() => Meshed = false;

        public void Dispose()
        {
            if (Voxels.IsCreated) Voxels.Dispose();
            Voxels = default;
            DestroyMeshes();
        }

        public void DestroyMeshes()
        {
            if (OpaqueMesh != null) { UnityEngine.Object.Destroy(OpaqueMesh); OpaqueMesh = null; }
            if (LeafMesh != null) { UnityEngine.Object.Destroy(LeafMesh); LeafMesh = null; }
            if (WaterMesh != null) { UnityEngine.Object.Destroy(WaterMesh); WaterMesh = null; }
            if (RenderObject != null) UnityEngine.Object.Destroy(RenderObject);
            RenderObject = null;
            Meshed = false;
        }
    }
}
