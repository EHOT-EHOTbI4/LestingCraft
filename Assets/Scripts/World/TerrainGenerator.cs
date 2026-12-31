using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Burst;
using static Unity.Mathematics.math;
using LestingCraft;

namespace LestingCraft
{
    // Result of a column evaluation.
    public struct ColumnInfo
    {
        public int height;
        public byte surface;
        public byte subsurface;
        public byte water;
        public int biome;
        public byte treeType;
        public float treeDensity;
    }

    // Pure, Burst-friendly terrain field. No managed state.
    [BurstCompile]
    public struct TerrainField
    {
        public int seed;
        public NativeArray<BiomeData> biomes;

        public ColumnInfo GetHeight(int wx, int wz)
        {
            float scale = 0.0022f;
            float temp = MathUtil.Fbm2D(wx * scale * 0.4f, wz * scale * 0.4f, seed + 11, 3);
            float moist = MathUtil.Fbm2D(wx * scale * 0.4f + 1000f, wz * scale * 0.4f + 1000f, seed + 22, 3);
            float cont = MathUtil.Fbm2D(wx * scale * 0.22f + 500f, wz * scale * 0.22f + 500f, seed + 33, 3);
            float ero = MathUtil.Fbm2D(wx * scale * 0.5f + 900f, wz * scale * 0.5f + 900f, seed + 44, 3);

            int best = 0;
            float bestD = 1e9f;
            for (int i = 0; i < biomes.Length; i++)
            {
                float dt = temp - biomes[i].temperature;
                float dm = moist - biomes[i].moisture;
                float dc = cont - biomes[i].continentalness;
                float de = ero - biomes[i].erosion;
                float d = dt * dt * 1.0f + dm * dm * 1.1f + dc * dc * 0.7f + de * de * 0.5f;
                if (d < bestD) { bestD = d; best = i; }
            }

            BiomeData b = biomes[best];
            float hNoise = MathUtil.Fbm2D(wx * 0.012f, wz * 0.012f, seed + best * 13, 4);
            float h = b.heightBase + hNoise * b.heightVariation;

            if (b.id == BiomeId.GrandCanyon) h = floor(h / 6f) * 6f + 2f;
            if (b.id == BiomeId.IcePeaks) h += max(0f, cont) * max(0f, cont) * 45f;
            if (b.id == BiomeId.RockyCoast) h += max(0f, cont) * 30f;
            if (b.id == BiomeId.HotDesert) h += MathUtil.Fbm2D(wx * 0.05f, wz * 0.05f, seed + 99, 3) * 6f;

            h = clamp(h, 2f, Constants.ChunkHeight - 32f);
            return new ColumnInfo
            {
                height = (int)h,
                surface = b.surfaceBlock,
                subsurface = b.subsurfaceBlock,
                water = b.waterBlock,
                biome = best,
                treeType = b.treeType,
                treeDensity = b.treeDensity
            };
        }
    }

    // Generates the terrain columns, including the one-block halo. This job is
    // parallel over columns, never over individual voxel writes. Trees are a
    // separate pass because a canopy can write to several columns.
    [BurstCompile]
    public struct GenerateChunkJob : IJobParallelFor
    {
        public int seed;
        public int chunkX;
        public int chunkZ;
        [ReadOnly] public NativeArray<BiomeData> biomes;
        [WriteOnly] public NativeArray<byte> voxels;

        public void Execute(int index)
        {
            int W = Constants.ChunkWidth;
            int H = Constants.ChunkHeight;
            int D = Constants.ChunkDepth;
            int W2 = W + 2;
            int D2 = D + 2;

            // The scheduled length is W2 * D2 (not the voxel-array length).
            int lx = (index % W2) - 1;
            int lz = (index / W2) - 1;
            int wx = chunkX * W + lx;
            int wz = chunkZ * D + lz;

            TerrainField field = new TerrainField { seed = seed, biomes = biomes };
            ColumnInfo c = field.GetHeight(wx, wz);
            int h = c.height;

            // Lava belongs in deep volcanic basins, not in shallow root zones
            // or across a biome boundary. Sample only when a lava column is
            // actually possible, keeping the common terrain path inexpensive.
            bool lavaColumn = c.water == (byte)BlockType.Lava && h < Constants.SeaLevel - 4;
            if (lavaColumn)
            {
                ColumnInfo west = field.GetHeight(wx - 2, wz);
                ColumnInfo east = field.GetHeight(wx + 2, wz);
                ColumnInfo north = field.GetHeight(wx, wz - 2);
                ColumnInfo south = field.GetHeight(wx, wz + 2);
                lavaColumn = west.biome == c.biome && east.biome == c.biome &&
                    north.biome == c.biome && south.biome == c.biome &&
                    west.water == (byte)BlockType.Lava && east.water == (byte)BlockType.Lava &&
                    north.water == (byte)BlockType.Lava && south.water == (byte)BlockType.Lava;
            }

            byte top = c.surface;
            if (h >= Constants.SeaLevel - 2 && h <= Constants.SeaLevel + 1)
                top = (c.biome == (int)BiomeId.TropicalBeach) ? (byte)BlockType.CoralSand : (byte)BlockType.Sand;

            // Include both halo layers. Keeping the loop in one job makes the
            // column deterministic and avoids out-of-range flattened indices.
            for (int y = -1; y <= H; y++)
            {
                byte block = (byte)BlockType.Air;
                if (y == -1 || y == 0) block = (byte)BlockType.Bedrock;
                else if (y < h)
                {
                    if (y >= h - 1) block = top;
                    else if (y >= h - 4) block = c.subsurface;
                    else block = (byte)BlockType.Stone;
                }
                else if (y <= Constants.SeaLevel && c.water != 0 && h < Constants.SeaLevel)
                {
                    // Do not leave an unsafe lava column at a shore or biome
                    // transition; the solid volcanic terrain remains intact.
                    block = c.water == (byte)BlockType.Lava && !lavaColumn
                        ? (byte)BlockType.Air : c.water;
                }
                voxels[HaloIndex(lx, y, lz, W2, D2)] = block;
            }
        }

        internal static int HaloIndex(int x, int y, int z, int W2, int D2) =>
            (x + 1) + W2 * ((z + 1) + D2 * (y + 1));
    }

    // A single tree pass per chunk. It considers nearby origins as well as the
    // chunk interior so canopies crossing a chunk boundary are identical in
    // both chunks. SetH clips writes to the halo instead of dropping them.
    [BurstCompile]
    public struct PlaceTreesJob : IJob
    {
        public const int TreeMargin = 6;

        public int seed;
        public int chunkX;
        public int chunkZ;
        [ReadOnly] public NativeArray<BiomeData> biomes;
        public NativeArray<byte> voxels;

        public void Execute()
        {
            int W = Constants.ChunkWidth;
            int H = Constants.ChunkHeight;
            int D = Constants.ChunkDepth;
            int W2 = W + 2;
            int D2 = D + 2;
            int H2 = H + 2;

            TerrainField field = new TerrainField { seed = seed, biomes = biomes };
            for (int lx = -TreeMargin; lx < W + TreeMargin; lx++)
            {
                for (int lz = -TreeMargin; lz < D + TreeMargin; lz++)
                {
                    int wx = chunkX * W + lx;
                    int wz = chunkZ * D + lz;
                    ColumnInfo c = field.GetHeight(wx, wz);
                    if (c.treeType == 0 || c.height <= Constants.SeaLevel + 1) continue;

                    uint r = MathUtil.Hash3(wx, wz, 0, seed + 777);
                    float fr = (float)(r >> 1) / 2147483647f;
                    if (fr >= c.treeDensity) continue;

                    PlaceTree(voxels, W2, D2, H2, lx, lz, c.height,
                        (TreeType)c.treeType, r, (BiomeId)c.biome);
                }
            }
        }

        static void SetH(NativeArray<byte> v, int W2, int D2, int H2, int x, int y, int z, byte b)
        {
            // x/z may be in the halo; y is always a real world layer.
            if (x < -1 || x > W2 - 2 || z < -1 || z > D2 - 2 || y < 0 || y >= H2 - 2) return;
            int xi = x + 1;
            int yi = y + 1;
            int zi = z + 1;
            v[xi + W2 * (zi + D2 * yi)] = b;
        }

        static byte GetH(NativeArray<byte> v, int W2, int D2, int H2, int x, int y, int z)
        {
            if (x < -1 || x > W2 - 2 || z < -1 || z > D2 - 2 || y < 0 || y >= H2 - 2) return 0;
            return v[(x + 1) + W2 * ((z + 1) + D2 * (y + 1))];
        }

        // A deterministic sparse-leaf mask opens the crown without introducing
        // managed state or changing any block's collision category. Preserve a
        // trunk where a crown would otherwise overwrite it.
        static void SetLeaf(NativeArray<byte> v, int W2, int D2, int H2,
            int x, int y, int z, byte leaf, byte wood, uint rng, float keepProbability)
        {
            if (GetH(v, W2, D2, H2, x, y, z) == wood) return;
            uint h = MathUtil.Hash3(x, y, z, rng ^ 0x9e3779b9);
            float noise = (float)(h >> 1) / 2147483647f;
            if (noise > keepProbability) return;
            SetH(v, W2, D2, H2, x, y, z, leaf);
        }

        static void PlaceTree(NativeArray<byte> v, int W2, int D2, int H2, int lx, int lz, int baseY,
            TreeType t, uint rng, BiomeId biome)
        {
            // SetH accepts real chunk-local coordinates and performs the
            // halo conversion itself. Terrain's top solid block is baseY-1,
            // so the trunk starts at baseY (not baseY+1).
            int ax = lx;
            int az = lz;
            int ay = baseY;

            byte wood, leaf;
            int trunk;
            switch (t)
            {
                case TreeType.Conifer: trunk = 8 + (int)(rng % 8); wood = (byte)BlockType.PineWood; leaf = (byte)BlockType.PineLeaves; break;
                case TreeType.Sequoia: trunk = 45 + (int)(rng % 35); wood = (byte)BlockType.OakWood; leaf = (byte)BlockType.PineLeaves; break;
                case TreeType.Birch: trunk = 6 + (int)(rng % 5); wood = (byte)BlockType.BirchWood; leaf = (byte)BlockType.BirchLeaves; break;
                case TreeType.Oak: trunk = 4 + (int)(rng % 4); wood = (byte)BlockType.OakWood;
                    leaf = (biome == BiomeId.AutumnForest) ? (byte)BlockType.AutumnLeaves : (byte)BlockType.OakLeaves; break;
                case TreeType.Acacia: trunk = 4 + (int)(rng % 3); wood = (byte)BlockType.AcaciaWood; leaf = (byte)BlockType.AcaciaLeaves; break;
                case TreeType.Jungle: trunk = 10 + (int)(rng % 12); wood = (byte)BlockType.JungleWood; leaf = (byte)BlockType.JungleLeaves; break;
                case TreeType.Palm: trunk = 6 + (int)(rng % 5); wood = (byte)BlockType.OakWood; leaf = (byte)BlockType.OakLeaves; break;
                case TreeType.Bamboo: trunk = 10 + (int)(rng % 14); wood = (byte)BlockType.Bamboo; leaf = (byte)BlockType.OakLeaves; break;
                case TreeType.Glow: trunk = 4 + (int)(rng % 4); wood = (byte)BlockType.OakWood; leaf = (byte)BlockType.Glowshroom; break;
                default: return;
            }

            for (int y = ay; y < ay + trunk && y < H2 - 2; y++) SetH(v, W2, D2, H2, ax, y, az, wood);
            int topAy = ay + trunk - 1;

            if (t == TreeType.Bamboo)
            {
                // Crossed, broken foliage rather than a solid 3x3x3 cube.
                for (int dy = 0; dy < 3; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            bool stalk = dx == 0 || dz == 0;
                            float keep = stalk ? 0.72f : 0.28f;
                            SetLeaf(v, W2, D2, H2, ax + dx, topAy - dy, az + dz,
                                leaf, wood, rng, keep);
                        }
                return;
            }
            if (t == TreeType.Palm)
            {
                // Separate fronds leave daylight between the leaves.
                for (int dx = -2; dx <= 2; dx++)
                    for (int dz = -2; dz <= 2; dz++)
                    {
                        int distance = dx * dx + dz * dz;
                        if (distance > 4) continue;
                        bool frond = dx == 0 || dz == 0 || abs(dx) == abs(dz);
                        float keep = frond ? 0.82f : 0.30f;
                        SetLeaf(v, W2, D2, H2, ax + dx, topAy, az + dz,
                            leaf, wood, rng, keep);
                    }
                return;
            }
            if (t == TreeType.Conifer || t == TreeType.Sequoia)
            {
                // Branch whorls with real gaps, rather than a continuous wall
                // of leaf voxels. The radial spines keep the tree readable;
                // irregular outer clusters soften its silhouette.
                int layers = (t == TreeType.Sequoia) ? 10 : 5;
                for (int i = 0; i < layers; i++)
                {
                    int r = 1 + (i * 4) / (layers - 1);
                    if (r > 5) r = 5; // keep the complete crown inside TreeMargin
                    int ly = topAy - i * 2;
                    for (int dx = -r; dx <= r; dx++)
                        for (int dz = -r; dz <= r; dz++)
                        {
                            int distance = dx * dx + dz * dz;
                            if (distance > r * r + 1) continue;
                            bool spine = dx == 0 || dz == 0;
                            bool diagonal = abs(dx) == abs(dz);
                            float keep = spine ? 0.90f : (diagonal ? 0.66f : 0.42f);
                            if (t == TreeType.Sequoia) keep += 0.10f;
                            keep *= 1.0f - 0.16f * distance / (r * r + 1);
                            SetLeaf(v, W2, D2, H2, ax + dx, ly, az + dz,
                                leaf, wood, rng, keep);
                        }
                }
                return;
            }
            // Broadleaf crowns are irregular clusters with an open interior,
            // not solid spherical blobs. Keep the same leaf block IDs and
            // collision properties while allowing sky through the crown.
            int rad = (t == TreeType.Jungle) ? 3 : 2;
            for (int dy = -rad; dy <= rad; dy++)
                for (int dx = -rad; dx <= rad; dx++)
                    for (int dz = -rad; dz <= rad; dz++)
                    {
                        int distance = dx * dx + dy * dy + dz * dz;
                        if (distance > rad * rad + 1) continue;
                        bool outerCluster = distance >= (rad - 1) * (rad - 1);
                        float keep = outerCluster ? 0.52f : 0.14f;
                        if (t == TreeType.Jungle) keep += 0.08f;
                        SetLeaf(v, W2, D2, H2, ax + dx, topAy + dy, az + dz,
                            leaf, wood, rng, keep);
                    }
        }
    }
}
