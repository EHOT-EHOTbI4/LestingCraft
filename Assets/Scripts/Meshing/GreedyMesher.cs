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
                                // Cutout ground details need one quad per voxel:
                                // greedy merging stretches the blade mask over
                                // multi-block faces and creates minification bands.
                                // Tree canopies and terrain retain greedy meshing.
                                bool cutoutDetail = abs(c) >= 38 && abs(c) <= 41;
                                int w = 1;
                                if (!cutoutDetail)
                                    while (i + w < du && mask[j * du + i + w] == c &&
                                        maskInternal[j * du + i + w] == internalFace) w++;
                                int hh = 1;
                                bool ok = true;
                                while (!cutoutDetail && j + hh < dv && ok)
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

            mask.Dispose();
            maskInternal.Dispose();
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
