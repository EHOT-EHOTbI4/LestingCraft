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

    [BurstCompile]
    public struct GenerateChunkJob : IJobParallelFor
    {
        public int seed;
        public int chunkX;
        public int chunkZ;
        public NativeArray<BiomeData> biomes;

        // Haloed voxel storage: (W+2) x (H+2) x (D+2). Real chunk occupies [1..W] etc.
        [WriteOnly] public NativeArray<byte> voxels;

        public void Execute(int index)
        {
            int W = Constants.ChunkWidth;
            int H = Constants.ChunkHeight;
            int D = Constants.ChunkDepth;
            int W2 = W + 2;
            int D2 = D + 2;
            int H2 = H + 2;

            int lx = (index % W2) - 1;
            int lz = (index / W2) - 1;
            int wx = chunkX * W + lx;
            int wz = chunkZ * D + lz;

            TerrainField field = new TerrainField { seed = seed, biomes = biomes };
            ColumnInfo c = field.GetHeight(wx, wz);
            int h = c.height;

            byte top = c.surface;
            if (h >= Constants.SeaLevel - 2 && h <= Constants.SeaLevel + 1)
                top = (c.biome == (int)BiomeId.TropicalBeach) ? (byte)BlockType.CoralSand : (byte)BlockType.Sand;

            // Halo layers
            voxels[HaloIndex(lx, -1, lz, W2, D2)] = (byte)BlockType.Bedrock;
            voxels[HaloIndex(lx, H, lz, W2, D2)] = (byte)BlockType.Air;

            for (int y = 0; y < H; y++)
            {
                byte block = (byte)BlockType.Air;
                if (y == 0) block = (byte)BlockType.Bedrock;
                else if (y < h)
                {
                    if (y >= h - 1) block = top;
                    else if (y >= h - 4) block = c.subsurface;
                    else block = (byte)BlockType.Stone;
                }
                else if (y <= Constants.SeaLevel && c.water != 0 && h < Constants.SeaLevel)
                {
                    block = c.water;
                }
                voxels[HaloIndex(lx, y, lz, W2, D2)] = block;
            }

            // Trees (interior columns, with margin so canopies stay in-chunk)
            if (c.treeType != 0 && h > Constants.SeaLevel + 1 &&
                lx >= 3 && lx <= W - 4 && lz >= 3 && lz <= D - 4)
            {
                uint r = MathUtil.Hash3(wx, wz, 0, seed + 777);
                float fr = (float)(r >> 1) / 2147483647f;
                if (fr < c.treeDensity)
                    PlaceTree(voxels, W2, D2, H2, lx, lz, h, (TreeType)c.treeType, r, (BiomeId)c.biome);
            }
        }

        static int HaloIndex(int x, int y, int z, int W2, int D2) =>
            (x + 1) + W2 * ((z + 1) + D2 * (y + 1));

        static void SetH(NativeArray<byte> v, int W2, int D2, int H2, int x, int y, int z, byte b)
        {
            if (x < 1 || y < 1 || z < 1 || x >= W2 - 1 || y >= H2 - 1 || z >= D2 - 1) return;
            v[x + W2 * (z + D2 * y)] = b;
        }

        static void PlaceTree(NativeArray<byte> v, int W2, int D2, int H2, int lx, int lz, int baseY,
            TreeType t, uint rng, BiomeId biome)
        {
            int ax = lx + 1;
            int az = lz + 1;
            int ay = baseY + 1;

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

            for (int y = ay; y < ay + trunk && y < H2 - 1; y++) SetH(v, W2, D2, H2, ax, y, az, wood);
            int topAy = ay + trunk - 1;

            if (t == TreeType.Bamboo)
            {
                for (int dy = 0; dy < 3; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dz = -1; dz <= 1; dz++)
                            SetH(v, W2, D2, H2, ax + dx, topAy - dy, az + dz, leaf);
                return;
            }
            if (t == TreeType.Palm)
            {
                for (int dx = -2; dx <= 2; dx++)
                    for (int dz = -2; dz <= 2; dz++)
                        if (dx * dx + dz * dz <= 4) SetH(v, W2, D2, H2, ax + dx, topAy, az + dz, leaf);
                return;
            }
            if (t == TreeType.Conifer || t == TreeType.Sequoia)
            {
                int layers = (t == TreeType.Sequoia) ? 12 : 5;
                for (int i = 0; i < layers; i++)
                {
                    int r = layers - i;
                    int ly = topAy - i * 2;
                    for (int dx = -r; dx <= r; dx++)
                        for (int dz = -r; dz <= r; dz++)
                            if (dx * dx + dz * dz <= r * r + 1) SetH(v, W2, D2, H2, ax + dx, ly, az + dz, leaf);
                }
                return;
            }
            // broadleaf blob
            int rad = (t == TreeType.Jungle) ? 3 : 2;
            for (int dy = -rad; dy <= 1; dy++)
                for (int dx = -rad; dx <= rad; dx++)
                    for (int dz = -rad; dz <= rad; dz++)
                        if (dx * dx + dy * dy + dz * dz <= rad * rad + 1)
                        {
                            int yy = topAy + dy;
                            if (yy > topAy - 2) SetH(v, W2, D2, H2, ax + dx, yy, az + dz, leaf);
                        }
        }
    }
}
