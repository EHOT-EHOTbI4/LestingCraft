using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Burst;
using static Unity.Mathematics.math;
using LestingCraft;

namespace LestingCraft
{
    // Result of a column evaluation. All fields are blittable so the same
    // deterministic field can be consumed by Burst generation and detail jobs.
    public struct ColumnInfo
    {
        public int height;
        public byte surface;
        public byte subsurface;
        public byte water;
        public int biome;
        public byte treeType;
        public float treeDensity;
        public float groundCover;
        public float mountain;
        public float continent;
    }

    // Pure, Burst-friendly terrain field. No managed state.
    //
    // The important change is that continentalness now drives the actual
    // height field. Previously it only selected a biome, while every land biome
    // had a height around 70--100 blocks; consequently almost the whole world
    // was land and almost every forest looked the same.
    [BurstCompile]
    public struct TerrainField
    {
        public int seed;
        public NativeArray<BiomeData> biomes;

        public ColumnInfo GetHeight(int wx, int wz)
        {
            // Several spatial scales are intentional:
            // - broad noise makes continents and ocean basins;
            // - regional noise makes coastlines, bays and archipelagos inside
            //   the distance that a player can actually see;
            // - ridged noise makes extended mountain spines, not random pits.
            float broad = MathUtil.Fbm2D(wx * 0.00042f, wz * 0.00042f, seed + 33, 4);
            float regional = MathUtil.Fbm2D(wx * 0.0021f + 500f, wz * 0.0021f + 500f, seed + 34, 4);
            float cont = broad * 0.38f + regional * 0.62f;
            float ero = MathUtil.Fbm2D(wx * 0.0031f + 900f, wz * 0.0031f + 900f, seed + 44, 4);
            float temp = MathUtil.Fbm2D(wx * 0.00085f + 1000f, wz * 0.00085f + 1000f, seed + 11, 3);
            float moist = MathUtil.Fbm2D(wx * 0.00085f + 2000f, wz * 0.00085f + 2000f, seed + 22, 3);
            float shoreNoise = MathUtil.Fbm2D(wx * 0.075f + 1500f, wz * 0.075f + 1500f, seed + 161, 2);
            float beachWidth = max(0.75f, 1.75f + shoreNoise * 0.5f);

            // Domain warping uses the already evaluated continental fields, so
            // it adds no noise-octave cost. It breaks the regular value-noise
            // grid into less predictable slopes while remaining continuous at
            // every chunk and biome boundary.
            float reliefX = wx + broad * 12f + regional * 4f;
            float reliefZ = wz + ero * 12f + broad * 4f;

            float land = MathUtil.SmoothStep(-0.30f, 0.25f, cont);
            float h = 16f + 72f * land;
            float hills = MathUtil.Fbm2D(reliefX * 0.010f, reliefZ * 0.010f, seed + 66, 4) * 13f;
            float broadHills = MathUtil.Fbm2D(reliefX * 0.0035f + 300f, reliefZ * 0.0035f + 300f, seed + 77, 3) * 16f;

            float ridge = MathUtil.Ridged2D(reliefX * 0.0042f + 700f, reliefZ * 0.0042f + 700f, seed + 55, 5);
            float mountainMask = MathUtil.SmoothStep(-0.05f, 0.38f, cont) *
                                 MathUtil.SmoothStep(-0.45f, 0.25f, ero);
            float mountains = pow(ridge, 1.7f) * 200f * mountainMask;

            // Erosion channels and lake basins are broad geographical features.
            // They are deliberately masked away from the highest ridges so a
            // river does not cut a vertical hole through a mountain spine.
            float channel = abs(MathUtil.Fbm2D(reliefX * 0.0048f + 1200f, reliefZ * 0.0048f + 1200f, seed + 88, 3));
            float valley = (1f - MathUtil.SmoothStep(0.012f, 0.16f, channel)) * 20f *
                           MathUtil.SmoothStep(-0.10f, 0.50f, cont);
            float lake = MathUtil.Fbm2D(reliefX * 0.0028f + 2100f, reliefZ * 0.0028f + 2100f, seed + 111, 3);
            float lakeMask = MathUtil.SmoothStep(0.42f, 0.72f, lake) *
                             MathUtil.SmoothStep(0.05f, 0.35f, land) *
                             (1f - MathUtil.SmoothStep(0.35f, 0.65f, mountainMask));
            float river = abs(MathUtil.Fbm2D(reliefX * 0.0065f + 2400f, reliefZ * 0.0065f + 2400f, seed + 121, 3));
            float riverMask = (1f - MathUtil.SmoothStep(0.008f, 0.055f, river)) *
                              MathUtil.SmoothStep(0.05f, 0.35f, land) *
                              (1f - MathUtil.SmoothStep(0.45f, 0.75f, mountainMask));

            h += hills + broadHills + mountains - valley - lakeMask * 24f - riverMask * 10f;

            // Small islands and shoals keep the ocean from becoming a featureless
            // flat plane while preserving large connected water bodies.
            float island = MathUtil.Fbm2D(wx * 0.006f + 1700f, wz * 0.006f + 1700f, seed + 99, 3);
            h += max(0f, island - 0.48f) * 42f * (1f - land);

            // Fine detail is shared by all biomes; one additional local field
            // is added below before biome selection.
            float detail = MathUtil.Fbm2D(wx * 0.027f, wz * 0.027f, seed + 17, 3);
            h += detail * (3.5f + 8f * mountainMask);
            h = clamp(h, 3f, 220f);

            // Use one continuous local field for every column, including the
            // ocean/land transition. The old `seed + best * 13` changed the
            // noise itself at a biome border and skipped detail over ocean,
            // which could introduce a several-block vertical step.
            float local = MathUtil.Fbm2D(wx * 0.045f, wz * 0.045f, seed + 417, 2);
            float localAmplitude = 1.5f + 2.0f * mountainMask;
            h = clamp(h + local * localAmplitude, 3f, 220f);

            int best = SelectBiome(h, cont, temp, moist, ero, mountainMask, beachWidth);
            BiomeData b = biomes[best];

            int height = (int)floor(h);
            byte surface = b.surfaceBlock;
            byte subsurface = b.subsurfaceBlock;
            byte water = b.waterBlock;
            byte treeType = b.treeType;
            float treeDensity = b.treeDensity;
            float groundCover = GroundCoverFor(best);

            if (height < Constants.SeaLevel)
            {
                // The ocean floor is solid terrain. Water is always a liquid
                // block here, including cold regions; ice is a solid block and
                // must not be used as a substitute for the water volume.
                surface = height < Constants.SeaLevel - 10 ? (byte)BlockType.Stone :
                    (temp > 0.35f ? (byte)BlockType.Sand : (byte)BlockType.Gravel);
                subsurface = (byte)BlockType.Stone;
                water = (byte)BlockType.Water;
                treeType = 0;
                treeDensity = 0f;
                groundCover = 0f;
            }
            else
            {
                // Keep the beach narrow: the continuous width variation
                // breaks up the contour without turning a slope into a dune.
                float beachEdge = Constants.SeaLevel + beachWidth;
                if (h <= beachEdge)
                {
                    surface = temp > 0.25f ? (byte)BlockType.CoralSand :
                        (temp < -0.55f ? (byte)BlockType.Snow : (byte)BlockType.Sand);
                    subsurface = (byte)BlockType.Sand;
                }

                // High and steep-looking regions expose rock; the highest cold
                // peaks retain a snow cap.
                if (height > 125f || (mountainMask > 0.55f && height > 105f))
                {
                    surface = (byte)BlockType.Stone;
                    subsurface = (byte)BlockType.Stone;
                    if (height > 155f && temp < 0.15f) surface = (byte)BlockType.Snow;
                }

                if (b.id == BiomeId.FoggySwamp && height < Constants.SeaLevel + 8)
                    surface = (byte)BlockType.Dirt;

                // Sand and rock are not covered by an uniform grass carpet.
                if (surface == (byte)BlockType.Sand || surface == (byte)BlockType.CoralSand ||
                    surface == (byte)BlockType.Stone || surface == (byte)BlockType.Snow ||
                    surface == (byte)BlockType.PackedIce || surface == (byte)BlockType.Permafrost)
                {
                    groundCover = 0f;
                    if (surface == (byte)BlockType.Stone && height > 105f) treeDensity = 0f;
                }

                // Tropical shores keep a little reed cover; other deserts stay
                // intentionally empty.
                if ((surface == (byte)BlockType.Sand || surface == (byte)BlockType.CoralSand) &&
                    (best == (int)BiomeId.TropicalBeach || best == (int)BiomeId.Oasis))
                    groundCover = 0.04f;

                if (height <= Constants.SeaLevel + 1 || height > 145f)
                {
                    treeType = 0;
                    treeDensity = 0f;
                }
            }

            // Forests are clustered into groves with real clearings. The two
            // scales prevent both a uniform wall of trees and a noisy checkerboard.
            if (treeDensity > 0f)
            {
                float grove = MathUtil.Fbm2D(wx * 0.018f, wz * 0.018f, seed + 301, 3);
                float glade = MathUtil.Fbm2D(wx * 0.055f, wz * 0.055f, seed + 302, 3);
                treeDensity *= lerp(0.10f, 1f, MathUtil.SmoothStep(-0.45f, 0.15f, grove));
                treeDensity *= lerp(0.05f, 1f, MathUtil.SmoothStep(-0.55f, -0.15f, glade));
            }

            return new ColumnInfo
            {
                height = height,
                surface = surface,
                subsurface = subsurface,
                water = water,
                biome = best,
                treeType = treeType,
                treeDensity = treeDensity,
                groundCover = groundCover,
                mountain = mountainMask,
                continent = cont
            };
        }

        int SelectBiome(float h, float cont, float temp, float moist, float ero, float mountainMask, float beachWidth)
        {
            if (h < Constants.SeaLevel) return (int)BiomeId.DeepOcean;

            // Explicit highland selection is more reliable than asking a
            // climate-only Voronoi search to invent mountains.
            if (h > 155f || (h > 125f && mountainMask > 0.22f))
            {
                if (temp < -0.42f) return (int)BiomeId.IcePeaks;
                return (int)BiomeId.Mountain;
            }

            // Coastal biomes are a narrow band around the sea, not a second
            // unrelated climate mosaic across the continent.
            if (h <= Constants.SeaLevel + beachWidth)
            {
                if (temp < -0.55f) return (int)BiomeId.FrozenTundra;
                if (ero > 0.28f || moist < -0.42f) return (int)BiomeId.RockyCoast;
                if (temp > 0.25f) return (int)BiomeId.TropicalBeach;
                return (int)BiomeId.Plains;
            }

            if (h < Constants.SeaLevel + 10 && moist > 0.48f) return (int)BiomeId.FoggySwamp;
            if (ero > 0.52f && moist < -0.22f && temp > 0.0f) return (int)BiomeId.GrandCanyon;

            // Climate selects the large land territory. Coastal, ocean and
            // explicit mountain biomes are handled above and are not allowed
            // to appear as random inland islands.
            int best = (int)BiomeId.Plains;
            float bestD = 1e9f;
            for (int i = 0; i < biomes.Length; i++)
            {
                BiomeId id = biomes[i].id;
                if (id == BiomeId.DeepOcean || id == BiomeId.Mountain ||
                    id == BiomeId.TropicalBeach || id == BiomeId.RockyCoast) continue;

                float dt = temp - biomes[i].temperature;
                float dm = moist - biomes[i].moisture;
                float dc = cont - biomes[i].continentalness;
                float de = ero - biomes[i].erosion;
                float d = dt * dt + dm * dm * 1.1f + dc * dc * 0.45f + de * de * 0.35f;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        static float GroundCoverFor(int biome)
        {
            switch ((BiomeId)biome)
            {
                case BiomeId.Plains: return 0.24f;
                case BiomeId.TemperateConiferous: return 0.18f;
                case BiomeId.BirchGrove: return 0.20f;
                case BiomeId.AutumnForest: return 0.18f;
                case BiomeId.Jungle: return 0.28f;
                case BiomeId.BambooForest: return 0.24f;
                case BiomeId.Savanna: return 0.16f;
                case BiomeId.FoggySwamp: return 0.22f;
                case BiomeId.SequoiaForest: return 0.16f;
                case BiomeId.AlpineMeadow: return 0.12f;
                case BiomeId.MushroomIsland: return 0.12f;
                case BiomeId.SnowyTaiga: return 0.06f;
                default: return 0f;
            }
        }
    }

    // Generates solid columns and the water volume, including the one-block
    // halo. NativeArray is cleared on allocation, so air does not need to be
    // written through every one of the 256 vertical layers.
    [BurstCompile]
    public struct GenerateChunkJob : IJobParallelFor
    {
        public int seed;
        public int chunkX;
        public int chunkZ;
        [ReadOnly] public NativeArray<BiomeData> biomes;
        [WriteOnly] public NativeArray<byte> voxels;
        [WriteOnly] public NativeArray<byte> biomeIds;

        public void Execute(int index)
        {
            int W = Constants.ChunkWidth;
            int D = Constants.ChunkDepth;
            int W2 = W + 2;
            int D2 = D + 2;

            int lx = (index % W2) - 1;
            int lz = (index / W2) - 1;
            int wx = chunkX * W + lx;
            int wz = chunkZ * D + lz;

            TerrainField field = new TerrainField { seed = seed, biomes = biomes };
            ColumnInfo c = field.GetHeight(wx, wz);
            CaveColumn caveColumn = CaveGenerator.CreateColumn(wx, wz, seed);
            biomeIds[(lx + 1) + W2 * (lz + 1)] = (byte)c.biome;
            int h = c.height;

            // Convention: a solid column of height h has its top plane at h.
            // Water fills y=h..SeaLevel-1, so its top plane is exactly SeaLevel.
            // The old <= SeaLevel filled one extra block and made a cyan wall.
            int fillTop = h < Constants.SeaLevel ? Constants.SeaLevel - 1 : h - 1;
            for (int y = -1; y <= fillTop; y++)
            {
                byte block;
                if (y <= 0) block = (byte)BlockType.Bedrock;
                else if (y < h)
                {
                    if (y >= h - 1) block = c.surface;
                    else if (y >= h - 4) block = c.subsurface;
                    else block = (byte)BlockType.Stone;
                }
                else block = c.water;
                if (block != (byte)BlockType.Air && block != (byte)BlockType.Water)
                {
                    block = CaveGenerator.GetBlock(wx, y, wz, h, seed, caveColumn, block);
                    if (block != (byte)BlockType.Air && block != (byte)BlockType.Water && y < h - 2 &&
                        OreVeinGenerator.TryGetVeinBlock(wx, y, wz, seed, out byte oreBlock)) block = oreBlock;
                }
                voxels[HaloIndex(lx, y, lz, W2, D2)] = block;
            }
        }

        internal static int HaloIndex(int x, int y, int z, int W2, int D2) =>
            (x + 1) + W2 * ((z + 1) + D2 * (y + 1));
    }

    // Trees and small ground details are a separate pass because a canopy or
    // detail can write to several columns. Cheap hashes reject most candidates
    // before the relatively expensive terrain field is evaluated.
    [BurstCompile]
    public struct PlaceTreesJob : IJob
    {
        public const int TreeMargin = 8;
        // Keep nearby trunks separated and reduce dense crown intersections.
        // The search is world-space, so chunk load order cannot change it.
        public const int TreeSpacing = 4;
        public const float MaxTreeDensity = 0.08f;
        public const float MaxGroundCover = 0.30f;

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
                    uint r = MathUtil.Hash3(wx, wz, 0, seed + 777);
                    float fr = (float)(r >> 1) / 2147483647f;
                    if (fr >= MaxTreeDensity) continue;

                    ColumnInfo c = field.GetHeight(wx, wz);
                    if (c.treeType == 0 || c.height <= Constants.SeaLevel + 1 || fr >= c.treeDensity) continue;
                    if (HasHigherPriorityTree(field, wx, wz, r, seed)) continue;
                    PlaceTree(voxels, W2, D2, H2, lx, lz, c.height,
                        (TreeType)c.treeType, r, (BiomeId)c.biome, chunkX * W, chunkZ * D);
                }
            }

            // Small grass, ferns, reeds, flowers and rocks. The candidate hash
            // is world-space, so halo writes agree with the neighbouring chunk.
            for (int lx = -1; lx <= W; lx++)
            {
                for (int lz = -1; lz <= D; lz++)
                {
                    int wx = chunkX * W + lx;
                    int wz = chunkZ * D + lz;
                    uint r = MathUtil.Hash3(wx, wz, 1, seed + 888);
                    float fr = (float)(r >> 1) / 2147483647f;
                    if (fr >= MaxGroundCover) continue;

                    ColumnInfo c = field.GetHeight(wx, wz);
                    bool rocky = c.surface == (byte)BlockType.Stone ||
                                 c.surface == (byte)BlockType.Gravel || c.height > 110;
                    float cover = rocky ? 0.055f : c.groundCover;
                    if (!rocky)
                    {
                        // Broad patches and small clearings make natural groups
                        // instead of an uniform carpet on every grass column.
                        float patch = MathUtil.Fbm2D(wx * 0.075f, wz * 0.075f, seed + 904, 2);
                        float clearing = MathUtil.Fbm2D(wx * 0.19f, wz * 0.19f, seed + 905, 2);
                        cover *= lerp(0.28f, 1.10f, MathUtil.SmoothStep(-0.35f, 0.35f, patch));
                        cover *= lerp(0.65f, 1.0f, MathUtil.SmoothStep(-0.30f, 0.30f, clearing));
                        cover = min(cover, 0.24f);
                    }
                    if (cover <= 0f || fr >= cover || c.height <= Constants.SeaLevel + 1 || c.height > 145) continue;

                    if (rocky)
                    {
                        if (GetH(voxels, W2, D2, H2, lx, c.height, lz) == (byte)BlockType.Air)
                            SetH(voxels, W2, D2, H2, lx, c.height, lz, (byte)BlockType.Rock);
                        continue;
                    }

                    PlaceGroundDetail(field, voxels, W2, D2, H2,
                        lx, lz, c, seed, chunkX * W, chunkZ * D);
                }
            }
        }

        // A tree is placed only when no eligible tree with a higher deterministic
        // priority is nearby. Both the rank and the terrain eligibility are
        // evaluated in world space, making placement independent of chunk load
        // order; distant outer leaves can still form a natural continuous canopy.
        static bool HasHigherPriorityTree(TerrainField field, int wx, int wz, uint rank, int seed)
        {
            for (int dx = -TreeSpacing; dx <= TreeSpacing; dx++)
            for (int dz = -TreeSpacing; dz <= TreeSpacing; dz++)
            {
                if (dx == 0 && dz == 0) continue;
                if (dx * dx + dz * dz > TreeSpacing * TreeSpacing) continue;

                int nx = wx + dx;
                int nz = wz + dz;
                uint otherRank = MathUtil.Hash3(nx, nz, 0, seed + 777);
                float otherRoll = (float)(otherRank >> 1) / 2147483647f;
                if (otherRoll >= MaxTreeDensity) continue;

                bool higherPriority = otherRank < rank ||
                    (otherRank == rank && (nx < wx || (nx == wx && nz < wz)));
                if (!higherPriority) continue;

                ColumnInfo other = field.GetHeight(nx, nz);
                if (other.treeType == 0 || other.height <= Constants.SeaLevel + 1 ||
                    otherRoll >= other.treeDensity) continue;
                return true;
            }
            return false;
        }

        static void PlaceGroundDetail(TerrainField field, NativeArray<byte> v,
            int W2, int D2, int H2, int lx, int lz, ColumnInfo c,
            int seed, int worldOriginX, int worldOriginZ)
        {
            int wx = worldOriginX + lx;
            int wz = worldOriginZ + lz;
            if (c.height <= Constants.SeaLevel + 1 || c.height > 145) return;

            bool sand = c.surface == (byte)BlockType.Sand || c.surface == (byte)BlockType.CoralSand;
            bool soil = c.surface == (byte)BlockType.Grass || c.surface == (byte)BlockType.Dirt ||
                c.surface == (byte)BlockType.Podzol || c.surface == (byte)BlockType.Mycelium ||
                c.surface == (byte)BlockType.Permafrost;
            if (!sand && !soil) return;

            // A plant on a steep step can be pierced by the neighbouring
            // higher column even when its own base voxel is air. Keep the
            // existing terrain, but leave those steps mostly bare.
            if (!sand &&
                (field.GetHeight(wx - 1, wz).height > c.height + 1 ||
                 field.GetHeight(wx + 1, wz).height > c.height + 1 ||
                 field.GetHeight(wx, wz - 1).height > c.height + 1 ||
                 field.GetHeight(wx, wz + 1).height > c.height + 1)) return;

            byte detail;
            if (sand)
            {
                // Reeds belong to the wet shore, not to an arbitrary dry dune.
                if (c.height > Constants.SeaLevel + 5) return;
                bool nearWater = field.GetHeight(wx - 1, wz).height < Constants.SeaLevel ||
                    field.GetHeight(wx + 1, wz).height < Constants.SeaLevel ||
                    field.GetHeight(wx, wz - 1).height < Constants.SeaLevel ||
                    field.GetHeight(wx, wz + 1).height < Constants.SeaLevel;
                if (!nearWater) return;
                detail = (byte)BlockType.Reed;
            }
            else
            {
                uint detailHash = MathUtil.Hash3(wx, c.height, wz, seed + 917);
                uint roll = (detailHash >> 3) & 255u;
                BiomeId biome = (BiomeId)c.biome;
                bool wet = biome == BiomeId.Jungle || biome == BiomeId.FoggySwamp ||
                    biome == BiomeId.BambooForest;
                bool bushBiome = biome == BiomeId.AutumnForest || biome == BiomeId.BirchGrove ||
                    biome == BiomeId.Plains || biome == BiomeId.TemperateConiferous ||
                    biome == BiomeId.SequoiaForest || biome == BiomeId.Savanna;
                if (bushBiome && roll >= 18u && roll < 25u) detail = (byte)BlockType.Bush;
                else if (wet && roll < 150u) detail = (byte)BlockType.Fern;
                else if (roll < 18u) detail = (byte)BlockType.Flower;
                else if ((biome == BiomeId.AutumnForest || biome == BiomeId.BirchGrove ||
                    biome == BiomeId.Plains) && roll > 220u) detail = (byte)BlockType.Fern;
                else detail = (byte)BlockType.GrassTuft;
            }

            // The target must be air at the actual terrain height. In
            // particular, never replace a trunk, canopy or another detail.
            if (GetH(v, W2, D2, H2, lx, c.height, lz) != (byte)BlockType.Air) return;
            SetH(v, W2, D2, H2, lx, c.height, lz, detail);
        }

        static void SetH(NativeArray<byte> v, int W2, int D2, int H2, int x, int y, int z, byte b)
        {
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

        // Trunks must not erase an existing trunk, crown, terrain block or
        // another solid feature. Spacing handles normal candidates; this guard
        // also makes overlapping or manually modified columns non-destructive.
        static void SetTrunk(NativeArray<byte> v, int W2, int D2, int H2,
            int x, int y, int z, byte wood)
        {
            byte existing = GetH(v, W2, D2, H2, x, y, z);
            if (existing == (byte)BlockType.Air || existing == wood)
                SetH(v, W2, D2, H2, x, y, z, wood);
        }

        // A deterministic sparse-leaf mask opens the crown without introducing
        // managed state or changing any block's collision category. Only empty
        // voxels are eligible, so trunks and solid terrain are preserved.
        static void SetLeaf(NativeArray<byte> v, int W2, int D2, int H2,
            int x, int y, int z, byte leaf, uint rng, float keepProbability,
            int worldOriginX, int worldOriginZ)
        {
            if (GetH(v, W2, D2, H2, x, y, z) != (byte)BlockType.Air) return;
            uint h = MathUtil.Hash3(worldOriginX + x, y, worldOriginZ + z,
                unchecked((int)(rng ^ 0x9e3779b9u)));
            float noise = (float)(h >> 1) / 2147483647f;
            if (noise > keepProbability) return;
            SetH(v, W2, D2, H2, x, y, z, leaf);
        }

        static void PlaceTree(NativeArray<byte> v, int W2, int D2, int H2, int lx, int lz, int baseY,
            TreeType t, uint rng, BiomeId biome, int worldOriginX, int worldOriginZ)
        {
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
                case TreeType.Oak: trunk = 6 + (int)((rng >> 4) % 3); wood = (byte)BlockType.OakWood;
                    leaf = (biome == BiomeId.AutumnForest) ? (byte)BlockType.AutumnLeaves : (byte)BlockType.OakLeaves; break;
                case TreeType.Acacia: trunk = 4 + (int)(rng % 3); wood = (byte)BlockType.AcaciaWood; leaf = (byte)BlockType.AcaciaLeaves; break;
                case TreeType.Jungle: trunk = 10 + (int)(rng % 12); wood = (byte)BlockType.JungleWood; leaf = (byte)BlockType.JungleLeaves; break;
                case TreeType.Palm: trunk = 6 + (int)(rng % 5); wood = (byte)BlockType.OakWood; leaf = (byte)BlockType.OakLeaves; break;
                case TreeType.Bamboo: trunk = 10 + (int)(rng % 14); wood = (byte)BlockType.Bamboo; leaf = (byte)BlockType.OakLeaves; break;
                case TreeType.Glow: trunk = 4 + (int)(rng % 4); wood = (byte)BlockType.OakWood; leaf = (byte)BlockType.Glowshroom; break;
                default: return;
            }

            for (int y = ay; y < ay + trunk && y < H2 - 2; y++) SetTrunk(v, W2, D2, H2, ax, y, az, wood);
            int topAy = ay + trunk - 1;

            if (t == TreeType.Oak)
            {
                PlaceOak(v, W2, D2, H2, ax, az, topAy, ay, wood, leaf, rng,
                    worldOriginX, worldOriginZ);
                return;
            }

            if (t == TreeType.Bamboo)
            {
                for (int dy = 0; dy < 3; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            bool stalk = dx == 0 || dz == 0;
                            float keep = stalk ? 0.72f : 0.28f;
                            SetLeaf(v, W2, D2, H2, ax + dx, topAy - dy, az + dz,
                                leaf, rng, keep, worldOriginX, worldOriginZ);
                        }
                return;
            }
            if (t == TreeType.Palm)
            {
                for (int dx = -2; dx <= 2; dx++)
                    for (int dz = -2; dz <= 2; dz++)
                    {
                        int distance = dx * dx + dz * dz;
                        if (distance > 4) continue;
                        bool frond = dx == 0 || dz == 0 || abs(dx) == abs(dz);
                        float keep = frond ? 0.82f : 0.30f;
                        SetLeaf(v, W2, D2, H2, ax + dx, topAy, az + dz,
                            leaf, rng, keep, worldOriginX, worldOriginZ);
                    }
                return;
            }
            if (t == TreeType.Conifer || t == TreeType.Sequoia)
            {
                int layers = (t == TreeType.Sequoia) ? 10 : 5;
                for (int i = 0; i < layers; i++)
                {
                    int r = 1 + (i * 4) / (layers - 1);
                    if (r > 5) r = 5;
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
                                leaf, rng, keep, worldOriginX, worldOriginZ);
                        }
                }
                return;
            }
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
                            leaf, rng, keep, worldOriginX, worldOriginZ);
                    }
        }

        static void SetOakBranch(NativeArray<byte> v, int W2, int D2, int H2,
            int x, int y, int z, byte wood, byte leaf)
        {
            // Branches are placed after the crown and may replace only its
            // leaves. Air outside the crown stays air, preventing bare posts.
            if (GetH(v, W2, D2, H2, x, y, z) != leaf) return;
            SetH(v, W2, D2, H2, x, y, z, wood);
        }

        static void PlaceOak(NativeArray<byte> v, int W2, int D2, int H2,
            int ax, int az, int topAy, int baseY, byte wood, byte leaf, uint rng,
            int worldOriginX, int worldOriginZ)
        {
            // Four shape families keep the forest varied without adding new
            // block IDs or another generation system. A crown is a union of
            // ellipsoidal lobes, not a stack of full horizontal disks: the
            // latter produces rectangular shelves in a greedy mesh.
            int variant = (int)((rng >> 8) % 4);
            int radiusX = 6;
            int radiusZ = 5;
            int radiusY = 4;
            if (variant == 1)
            {
                radiusX = 7; radiusZ = 6; radiusY = 3; // broad, low crown
            }
            else if (variant == 2)
            {
                radiusX = 5; radiusZ = 5; radiusY = 5; // full, taller crown
            }
            else if (variant == 3)
            {
                radiusX = 6; radiusZ = 6; radiusY = 4; // rounded asymmetric crown
            }
            int offsetX = (int)((rng >> 12) % 5) - 2;
            int offsetZ = (int)((rng >> 16) % 5) - 2;
            if (variant == 1)
            {
                // The broad variant always has a visible asymmetric shoulder.
                if (offsetX == 0) offsetX = 1;
                if (offsetZ == 0) offsetZ = -1;
            }
            else if (variant == 3)
            {
                offsetX = -offsetX;
                offsetZ = -offsetZ;
            }

            // Keep the natural rounded bottom of the lobe union above the
            // ground. The shift is derived from the actual crown shape, so
            // taller variants do not get a flat clipped shelf or a crown
            // buried in the terrain, while the 6–8 block trunk stays readable.
            int trunkHeight = topAy - baseY + 1;
            float desiredBottom = baseY + 2.0f + (trunkHeight - 6) * 0.75f;
            float naturalBottom = min(0.4f - radiusY, -3.6f);
            float crownShift = desiredBottom - (topAy + naturalBottom);
            int minY = (int)floor(desiredBottom) - 1;
            if (minY < baseY + 1) minY = baseY + 1;
            int maxY = topAy + radiusY + 4;
            int boundX = radiusX + 4;
            int boundZ = radiusZ + 4;
            for (int dy = minY - topAy; dy <= maxY - topAy; dy++)
                for (int dx = -boundX; dx <= boundX; dx++)
                    for (int dz = -boundZ; dz <= boundZ; dz++)
                    {
                        float mainD = Square((float)dx / radiusX) +
                            Square((float)(dy - 0.4f - crownShift) / radiusY) +
                            Square((float)dz / radiusZ);
                        float lowerD = Square((float)(dx - offsetX * 0.5f) / 3.4f) +
                            Square((float)(dy + 1.5f - crownShift) / 2.1f) +
                            Square((float)(dz - offsetZ * 0.5f) / 3.1f);
                        float lobe1D = Square((float)(dx - offsetX - 2.4f) / 3.0f) +
                            Square((float)(dy - 0.1f - crownShift) / 2.5f) +
                            Square((float)(dz - offsetZ + 1.2f) / 2.8f);
                        float lobe2D = Square((float)(dx - offsetX + 2.2f) / 2.9f) +
                            Square((float)(dy - 1.7f - crownShift) / 2.6f) +
                            Square((float)(dz - offsetZ - 1.4f) / 2.7f);
                        float distance = min(mainD, min(lowerD, min(lobe1D, lobe2D)));
                        if (distance > 1.0f) continue;

                        // A dense heart and a thinner, irregular edge retain a
                        // volumetric crown without filling every outer voxel.
                        float edge = smoothstep(0.30f, 1.0f, distance);
                        float keep = lerp(0.94f, 0.34f, edge);
                        if (variant == 1) keep += 0.03f;
                        if (variant == 2) keep -= 0.03f;
                        float crownDY = dy - crownShift;
                        if (crownDY < -1) keep *= 0.74f;
                        if (crownDY > radiusY - 1) keep *= 0.82f;
                        keep = saturate(keep);
                        SetLeaf(v, W2, D2, H2, ax + dx, topAy + dy, az + dz,
                            leaf, rng, keep, worldOriginX, worldOriginZ);
                    }

            // Several short branches replace selected leaf voxels inside the
            // crown. They remain connected to existing foliage, so the result
            // is a branched oak silhouette rather than a bare post or palm.
            for (int branch = 0; branch < 3; branch++)
            {
                int dirX = ((rng >> (20 + branch * 2)) & 1u) == 0 ? -1 : 1;
                int dirZ = ((rng >> (21 + branch * 2)) & 1u) == 0 ? -1 : 1;
                int branchY = (int)floor(desiredBottom) + branch;
                int length = branch == 0 ? 4 : 3;
                for (int step = 1; step <= length; step++)
                {
                    int by = branchY + step / 2;
                    SetOakBranch(v, W2, D2, H2,
                        ax + dirX * step, by, az + dirZ * step, wood, leaf);
                }
            }
        }

        static float Square(float value) => value * value;
    }
}
