using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Burst;
using static Unity.Mathematics.math;
using LestingCraft;

namespace LestingCraft
{
    // Output sink for one mesh category. Filled by the greedy mesher.
    public struct MeshBuffers
    {
        public NativeList<float3> positions;
        public NativeList<float3> normals;
        public NativeList<float2> uvs;
        public NativeList<float2> uvs2; // x = texture-array slice (block id)
        public NativeList<int> indices;
    }

    [BurstCompile]
    public struct GreedyMeshJob : IJob
    {
        [ReadOnly] public NativeArray<byte> voxels;   // haloed (W+2)x(H+2)x(D+2)
        [ReadOnly] public NativeArray<byte> blockFlags; // bit0 opaque, bit1 liquid, bit2 leaf
        public int chunkX;
        public int chunkZ;
        public int seed;

        public MeshBuffers opaque;
        public MeshBuffers leaf;
        public MeshBuffers liquid;

        public void Execute()
        {
            int W = Constants.ChunkWidth;
            int H = Constants.ChunkHeight;
            int D = Constants.ChunkDepth;
            int W2 = W + 2;
            int D2 = D + 2;
            int H2 = H + 2;

            int3 dims = new int3(W, H, D);

            // Capture into locals so local functions can access them (structs
            // don't allow instance-member access inside local functions).
            var voxelsLocal = voxels;
            var blockFlagsLocal = blockFlags;

            byte V(int x, int y, int z) => voxelsLocal[(x + 1) + W2 * ((z + 1) + D2 * (y + 1))];
            bool IsLiquid(byte id) => id != 0 && (blockFlagsLocal[id] & 2) != 0;
            bool IsLeaf(byte id) => id != 0 && (blockFlagsLocal[id] & 4) != 0;
            bool IsGroundDetail(byte id) => id != 0 && (blockFlagsLocal[id] & 8) != 0;
            bool FaceVisible(byte a, byte b)
            {
                if (a == 0) return false;
                // Water is blended, while the current leaf material is opaque.
                // The reverse direction is culled so a solid face is not drawn
                // twice; exposed leaf surfaces still use the leaf category.
                if (IsLiquid(a)) return b == 0 || IsLeaf(b);
                // Foliage is rendered as opaque voxel material in the current
                // leaf shader. Adjacent leaf blocks therefore hide their shared
                // internal faces; only exposed surfaces need geometry.
                if (IsLeaf(a)) return b == 0 || IsLiquid(b);
                return b == 0 || IsLiquid(b) || IsLeaf(b);
            }

            // Signed mask: positive IDs face along +axis, negative IDs face
            // along -axis. A byte cannot represent the negative face IDs and
            // also makes c < 0/c > 0 tests invalid.
            NativeArray<int> mask = new NativeArray<int>(W * H, Allocator.TempJob);
            NativeArray<byte> maskInternal = new NativeArray<byte>(W * H, Allocator.TempJob);

            for (int d = 0; d < 3; d++)
            {
                int u = (d + 1) % 3;
                int v = (d + 2) % 3;
                int du = dims[u];
                int dv = dims[v];

                for (int xd = -1; xd < dims[d]; xd++)
                {
                    int n = 0;
                    for (int jv = 0; jv < dv; jv++)
                        for (int ju = 0; ju < du; ju++)
                        {
                            int3 p = int3(0);
                            p[d] = xd; p[u] = ju; p[v] = jv;
                            byte a = V(p.x, p.y, p.z);
                            int3 q = int3(0); q[d] = 1;
                            byte b = V(p.x + q.x, p.y + q.y, p.z + q.z);

                            int mc = 0;
                            // Use the usual one-face rule for every pair.
                            // In particular, same-ID leaf interfaces are not
                            // emitted as visible internal geometry.
                            if (a != b)
                            {
                                if (FaceVisible(a, b) && a != 0) mc = a;
                                else if (FaceVisible(b, a) && b != 0) mc = -(int)b;
                            }
                            // Halo voxels are neighbour data, not owners of
                            // geometry in this chunk. Without this filter both
                            // adjacent chunks emit the same boundary face and
                            // z-fight. Positive faces belong to a at xd;
                            // negative faces belong to b at xd + 1.
                            if (mc != 0)
                            {
                                int owner = mc > 0 ? xd : xd + 1;
                                if (owner < 0 || owner >= dims[d]) mc = 0;
                                // Ground details are emitted as crossed quads below.
                                // Do not let their cube faces greedy-merge into sheets;
                                // faces owned by adjacent opaque terrain are retained.
                                if (mc != 0 && IsGroundDetail((byte)abs(mc))) mc = 0;
                            }
                            mask[n] = mc;
                            // Retain the diagnostic attribute for compatibility,
                            // but do not create internal leaf interfaces.
                            maskInternal[n] = 0;
                            n++;
                        }

                    n = 0;
                    for (int j = 0; j < dv; j++)
                    {
                        int i = 0;
                        while (i < du)
                        {
                            int c = mask[j * du + i];
                            if (c != 0)
                            {
                                byte internalFace = maskInternal[j * du + i];
                                int w = 1;
                                while (i + w < du && mask[j * du + i + w] == c &&
                                    maskInternal[j * du + i + w] == internalFace) w++;
                                int hh = 1;
                                bool ok = true;
                                while (j + hh < dv && ok)
                                {
                                    for (int k = 0; k < w; k++)
                                    {
                                        if (mask[(j + hh) * du + i + k] != c ||
                                            maskInternal[(j + hh) * du + i + k] != internalFace) { ok = false; break; }
                                    }
                                    if (ok) hh++;
                                }

                                int plane = xd + 1;
                                int3 baseP = int3(0); baseP[d] = plane; baseP[u] = i; baseP[v] = j;
                                int3 duV = int3(0); duV[u] = w;
                                int3 dvV = int3(0); dvV[v] = hh;
                                int3 nrm = int3(0); nrm[d] = c > 0 ? 1 : -1;
                                byte id = (byte)abs(c);
                                // Unity front faces use clockwise winding. From
                                // outside a face, the base triangle order must
                                // sweep clockwise so Vector3.Cross(edge1, edge2)
                                // points along the supplied outward normal.
                                // Reverse negative-axis faces; positive-axis
                                // faces keep the base order. Run-time validation
                                // checks that cross/normal dots are positive.
                                bool flip = c < 0;

                                MeshBuffers mb = IsLiquid(id) ? liquid : (IsLeaf(id) ? leaf : opaque);
                                AppendQuad(ref mb,
                                    baseP, baseP + duV, baseP + dvV, baseP + duV + dvV,
                                    nrm, id, w, hh, flip, internalFace != 0);
                                if (IsLiquid(id)) liquid = mb; else if (IsLeaf(id)) leaf = mb; else opaque = mb;

                                for (int l = 0; l < hh; l++)
                                    for (int k = 0; k < w; k++)
                                    {
                                        int index = (j + l) * du + i + k;
                                        mask[index] = 0;
                                        maskInternal[index] = 0;
                                    }
                                i += w;
                            }
                            else i++;
                        }
                    }
                }
            }

            // Vegetation lives in the same merged leaf mesh as tree crowns.
            // Only real chunk voxels own detail geometry; halo voxels are
            // neighbours and must not produce duplicate draw geometry.
            EmitGroundDetails(voxelsLocal, blockFlagsLocal, chunkX, chunkZ, seed, ref leaf);

            mask.Dispose();
            maskInternal.Dispose();
        }

        static void EmitGroundDetails(NativeArray<byte> voxels, NativeArray<byte> blockFlags,
            int chunkX, int chunkZ, int seed, ref MeshBuffers leaf)
        {
            int W = Constants.ChunkWidth;
            int H = Constants.ChunkHeight;
            int D = Constants.ChunkDepth;
            int W2 = W + 2;
            int D2 = D + 2;
            for (int y = 0; y < H; y++)
                for (int z = 0; z < D; z++)
                    for (int x = 0; x < W; x++)
                    {
                        byte id = voxels[(x + 1) + W2 * ((z + 1) + D2 * (y + 1))];
                        if (id == 0 || (blockFlags[id] & 8) == 0) continue;
                        int wx = chunkX * W + x;
                        int wz = chunkZ * D + z;
                        uint r = MathUtil.Hash3(wx, y, wz, seed + 991);
                        AppendGroundDetail(ref leaf, x, y, z, id, r);
                    }
        }

        static void AppendGroundDetail(ref MeshBuffers mb, int x, int y, int z,
            byte id, uint r)
        {
            // Every plant stays inside its own air voxel. The small base offset
            // prevents z-fighting with the terrain top; the top remains below
            // the next voxel plane, so sloped terrain cannot be pierced.
            float baseY = y + 0.035f;
            float height = id == (byte)BlockType.Reed ? 0.96f :
                (id == (byte)BlockType.Fern ? 0.80f :
                (id == (byte)BlockType.Flower ? 0.66f :
                (id == (byte)BlockType.Bush ? 0.58f : 0.72f)));
            height *= 0.78f + 0.22f * ((float)((r >> 3) & 255u) / 255f);
            float width = id == (byte)BlockType.Fern ? 0.84f :
                (id == (byte)BlockType.Reed ? 0.62f :
                (id == (byte)BlockType.Bush ? 0.92f : 0.82f));
            width *= 0.80f + 0.20f * ((float)((r >> 11) & 255u) / 255f);

            float angle = (float)(r & 1023u) / 1024f * 6.2831855f;
            float leanAngle = angle + 1.7f;
            float lean = 0.10f + 0.12f * ((float)((r >> 19) & 255u) / 255f);
            float3 center = new float3(x + 0.5f, baseY, z + 0.5f);
            float3 top = center + new float3(cos(leanAngle) * lean, height, sin(leanAngle) * lean);
            // A third plane on selected tufts and bushes adds volume without
            // creating separate GameObjects or unbounded vegetation geometry.
            int planes = id == (byte)BlockType.Fern || id == (byte)BlockType.Bush ||
                (id == (byte)BlockType.GrassTuft && (r & 0x100000u) != 0) ? 3 : 2;
            float variant = (float)((r >> 24) & 255u) / 255f;

            for (int plane = 0; plane < planes; plane++)
            {
                float a = angle + plane * 3.14159265f / planes +
                    0.22f * ((float)((r >> (plane + 5)) & 15u) / 15f - 0.5f);
                float2 side = new float2(cos(a), sin(a));
                float halfWidth = width * (0.46f + 0.04f * plane);
                float3 p0 = center + new float3(-side.x * halfWidth, 0f, -side.y * halfWidth);
                float3 p1 = center + new float3(side.x * halfWidth, 0f, side.y * halfWidth);
                float3 p2 = top + new float3(-side.x * halfWidth, 0f, -side.y * halfWidth);
                float3 p3 = top + new float3(side.x * halfWidth, 0f, side.y * halfWidth);
                AppendPlantQuad(ref mb, p0, p1, p2, p3, id, variant);
            }
        }

        static void AppendPlantQuad(ref MeshBuffers mb, float3 p0, float3 p1,
            float3 p2, float3 p3, byte id, float variant)
        {
            // Two explicitly wound faces avoid a global Cull Off pass. From
            // either side exactly one face is visible, with a normal facing
            // that side; this preserves the stable leaf shader and shadows.
            float3 normal = normalize(cross(p1 - p0, p2 - p0));
            AppendPlantFace(ref mb, p0, p1, p2, p3, normal, id, variant, false);
            AppendPlantFace(ref mb, p0, p1, p2, p3, -normal, id, variant, true);
        }

        static void AppendPlantFace(ref MeshBuffers mb, float3 p0, float3 p1,
            float3 p2, float3 p3, float3 normal, byte id, float variant, bool flip)
        {
            int v0 = mb.positions.Length;
            mb.positions.Add(p0); mb.positions.Add(p1); mb.positions.Add(p2); mb.positions.Add(p3);
            mb.normals.Add(normal); mb.normals.Add(normal); mb.normals.Add(normal); mb.normals.Add(normal);
            mb.uvs.Add(float2(0, 0)); mb.uvs.Add(float2(1, 0));
            mb.uvs.Add(float2(0, 1)); mb.uvs.Add(float2(1, 1));
            // Values >= 2 distinguish custom vegetation from the old internal
            // face flag while keeping the existing UV2 layout and diagnostics.
            float2 slice = float2(id, 2f + variant);
            mb.uvs2.Add(slice); mb.uvs2.Add(slice); mb.uvs2.Add(slice); mb.uvs2.Add(slice);
            if (flip)
            {
                mb.indices.Add(v0); mb.indices.Add(v0 + 3); mb.indices.Add(v0 + 1);
                mb.indices.Add(v0); mb.indices.Add(v0 + 2); mb.indices.Add(v0 + 3);
            }
            else
            {
                mb.indices.Add(v0); mb.indices.Add(v0 + 1); mb.indices.Add(v0 + 3);
                mb.indices.Add(v0); mb.indices.Add(v0 + 3); mb.indices.Add(v0 + 2);
            }
        }

        static void AppendQuad(ref MeshBuffers mb, float3 p0, float3 p1, float3 p2, float3 p3,
            float3 nrm, byte id, int w, int hh, bool flip, bool internalFace)
        {
            int v0 = mb.positions.Length;
            mb.positions.Add(p0); mb.positions.Add(p1); mb.positions.Add(p2); mb.positions.Add(p3);
            mb.normals.Add(nrm); mb.normals.Add(nrm); mb.normals.Add(nrm); mb.normals.Add(nrm);

            // Keep UVs attached to the same world-space corners when only
            // the triangle winding is reversed; otherwise block textures flip.
            if (abs(nrm.x) > 0.5f)
            {
                // X-facing quads use Y as their first geometric axis and Z as
                // their second. Swap U/V so the texture's vertical blades stay
                // vertical instead of becoming horizontal stripes.
                mb.uvs.Add(float2(0, 0));
                mb.uvs.Add(float2(0, w));
                mb.uvs.Add(float2(hh, 0));
                mb.uvs.Add(float2(hh, w));
            }
            else
            {
                mb.uvs.Add(float2(0, 0));
                mb.uvs.Add(float2(w, 0));
                mb.uvs.Add(float2(0, hh));
                mb.uvs.Add(float2(w, hh));
            }
            // uv2.y is retained as a diagnostic attribute. The production
            // mesher emits exposed surfaces only, not internal leaf backing.
            float2 slice = float2(id, internalFace ? 1f : 0f);
            mb.uvs2.Add(slice); mb.uvs2.Add(slice); mb.uvs2.Add(slice); mb.uvs2.Add(slice);

            // p0, p1, p2, p3 are corner storage order, not perimeter order:
            // p1 is +u, p2 is +v, and p3 is +u+v. Triangulate along p0-p3
            // so both triangles have the same winding as the supplied normal.
            if (flip)
            {
                mb.indices.Add(v0); mb.indices.Add(v0 + 3); mb.indices.Add(v0 + 1);
                mb.indices.Add(v0); mb.indices.Add(v0 + 2); mb.indices.Add(v0 + 3);
            }
            else
            {
                mb.indices.Add(v0); mb.indices.Add(v0 + 1); mb.indices.Add(v0 + 3);
                mb.indices.Add(v0); mb.indices.Add(v0 + 3); mb.indices.Add(v0 + 2);
            }
        }
    }
}
