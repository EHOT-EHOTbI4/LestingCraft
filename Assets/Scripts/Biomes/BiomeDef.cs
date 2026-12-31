using Unity.Mathematics;

namespace LestingCraft
{
    public enum BiomeId : byte
    {
        SnowyTaiga = 0,
        IcePeaks = 1,
        FrozenTundra = 2,
        AlpineMeadow = 3,
        GrandCanyon = 4,
        TemperateConiferous = 5,
        BirchGrove = 6,
        AutumnForest = 7,
        Jungle = 8,
        BambooForest = 9,
        HotDesert = 10,
        Oasis = 11,
        Savanna = 12,
        FoggySwamp = 13,
        VolcanicWastes = 14,
        MushroomIsland = 15,
        RockyCoast = 16,
        TropicalBeach = 17,
        DeepOcean = 18,
        SequoiaForest = 19,
        Plains = 20,
        Mountain = 21
    }

    // Tree archetypes used by the generator.
    public enum TreeType : byte
    {
        None = 0, Conifer = 1, Birch = 2, Oak = 3, Palm = 4,
        Acacia = 5, Jungle = 6, Sequoia = 7, Bamboo = 8, Glow = 9
    }

    // Blittable biome definition consumed by Burst terrain jobs.
    public struct BiomeData
    {
        public BiomeId id;
        public float temperature;       // target climate coords (Voronoi selection)
        public float moisture;
        public float continentalness;
        public float erosion;
        public float heightBase;
        public float heightVariation;
        public byte surfaceBlock;
        public byte subsurfaceBlock;
        public byte waterBlock;
        public byte treeType;
        public float treeDensity;
        public float3 tint;
    }

        public static class BiomeDatabase
        {
            public const int Count = 22;
            public static readonly BiomeData[] Biomes = Build();

            public static Unity.Collections.NativeArray<BiomeData> ToNativeArray()
            {
                var arr = new Unity.Collections.NativeArray<BiomeData>(Count, Unity.Collections.Allocator.TempJob);
                for (int i = 0; i < Count; i++) arr[i] = Biomes[i];
                return arr;
            }

        static BiomeData[] Build()
        {
            var b = new BiomeData[Count];
            int i = 0;
            void Add(BiomeId id, float t, float m, float c, float e, float hb, float hv,
                     BlockType surf, BlockType sub, BlockType water, TreeType tree, float density, float3 tint)
            {
                b[i++] = new BiomeData
                {
                    id = id, temperature = t, moisture = m, continentalness = c, erosion = e,
                    heightBase = hb, heightVariation = hv,
                    surfaceBlock = (byte)surf, subsurfaceBlock = (byte)sub, waterBlock = (byte)water,
                    treeType = (byte)tree, treeDensity = density, tint = tint
                };
            }
            var g = new float3(0.30f, 0.62f, 0.24f);
            var w = new float3(0.85f, 0.90f, 0.95f);
            Add(BiomeId.SnowyTaiga,        -0.8f,  0.2f,  0.3f,  0.0f, 80, 18, BlockType.Snow,    BlockType.Dirt,     BlockType.Ice,   TreeType.Conifer, 0.025f, w);
            Add(BiomeId.IcePeaks,          -1.0f, -0.3f,  0.8f, -0.5f, 110,60, BlockType.PackedIce,BlockType.Stone,    BlockType.Ice,   TreeType.None,   0.00f, w);
            Add(BiomeId.FrozenTundra,      -0.9f, -0.1f,  0.4f,  0.0f, 70,  8,  BlockType.Permafrost,BlockType.Dirt,  BlockType.Ice,   TreeType.None,   0.001f,w);
            Add(BiomeId.AlpineMeadow,      0.1f,  0.3f,  0.7f, -0.3f, 100,25, BlockType.Grass,   BlockType.Dirt,     BlockType.Water, TreeType.Conifer,0.008f, g);
            Add(BiomeId.GrandCanyon,       0.5f, -0.6f,  0.6f,  0.9f, 92,  30, BlockType.Terracotta,BlockType.Sandstone,BlockType.Air,TreeType.None,  0.00f, new float3(0.72f,0.36f,0.22f));
            Add(BiomeId.TemperateConiferous,-0.2f, 0.3f,  0.2f,  0.0f, 78, 20, BlockType.Grass,   BlockType.Dirt,     BlockType.Water, TreeType.Conifer,0.030f, g);
            Add(BiomeId.BirchGrove,        0.1f,  0.4f,  0.1f,  0.0f, 76, 16, BlockType.Podzol,  BlockType.Dirt,     BlockType.Water, TreeType.Birch, 0.030f, new float3(0.55f,0.66f,0.28f));
            Add(BiomeId.AutumnForest,      0.2f,  0.4f,  0.0f,  0.0f, 78, 18, BlockType.Grass,   BlockType.Dirt,     BlockType.Water, TreeType.Oak,   0.030f, new float3(0.6f,0.45f,0.18f));
            Add(BiomeId.Jungle,            0.9f,  0.9f, -0.5f,  0.0f, 74, 14, BlockType.Grass,   BlockType.Dirt,     BlockType.Water, TreeType.Jungle,0.038f, new float3(0.12f,0.40f,0.14f));
            Add(BiomeId.BambooForest,      0.8f,  0.8f, -0.4f,  0.0f, 74, 10, BlockType.Grass,   BlockType.Dirt,     BlockType.Water, TreeType.Bamboo,0.045f, new float3(0.45f,0.62f,0.30f));
            Add(BiomeId.HotDesert,         0.95f,-0.9f,  0.1f,  0.2f, 72, 12, BlockType.Sand,    BlockType.Sandstone,BlockType.Air,   TreeType.None,   0.00f, new float3(0.83f,0.74f,0.50f));
            Add(BiomeId.Oasis,             0.9f,  0.6f, -0.6f, -0.3f,70,  6,  BlockType.Sand,    BlockType.Sandstone,BlockType.Water, TreeType.Palm,  0.012f, new float3(0.30f,0.55f,0.30f));
            Add(BiomeId.Savanna,           0.7f, -0.3f,  0.0f,  0.0f, 78, 16, BlockType.Grass,   BlockType.Dirt,     BlockType.Water, TreeType.Acacia,0.012f, new float3(0.70f,0.62f,0.22f));
            Add(BiomeId.FoggySwamp,        0.3f,  0.9f, -0.3f,  0.1f, 68,  6,  BlockType.Dirt,    BlockType.Dirt,     BlockType.Water, TreeType.None,   0.0f,  new float3(0.35f,0.40f,0.22f));
            Add(BiomeId.VolcanicWastes,    0.6f, -0.5f,  0.5f,  0.3f, 85, 30, BlockType.Basalt,  BlockType.Obsidian, BlockType.Lava,  TreeType.None,   0.0f,  new float3(0.22f,0.20f,0.22f));
            Add(BiomeId.MushroomIsland,    0.4f,  0.7f, -0.9f,  0.0f, 70,  8,  BlockType.Mycelium,BlockType.Dirt,    BlockType.Water, TreeType.Glow,  0.015f, new float3(0.45f,0.40f,0.55f));
            Add(BiomeId.RockyCoast,        0.2f,  0.1f, -0.8f,  0.2f, 80, 40, BlockType.Stone,   BlockType.Stone,    BlockType.Water, TreeType.None,   0.0f,  new float3(0.45f,0.45f,0.47f));
            Add(BiomeId.TropicalBeach,     0.8f,  0.2f, -0.9f, -0.2f,67,  3,  BlockType.CoralSand,BlockType.Sand,    BlockType.Water, TreeType.Palm,  0.006f, new float3(0.93f,0.90f,0.80f));
            Add(BiomeId.DeepOcean,         0.3f,  0.0f, -1.0f,  0.0f, 40,  6,  BlockType.Gravel,  BlockType.Stone,    BlockType.Water, TreeType.None,   0.0f,  new float3(0.10f,0.34f,0.55f));
            Add(BiomeId.SequoiaForest,     0.1f,  0.6f,  0.3f, -0.1f,80, 22, BlockType.Grass,   BlockType.Dirt,     BlockType.Water, TreeType.Sequoia,0.010f,new float3(0.25f,0.45f,0.20f));
            // Large open territories and explicit highland biomes prevent the
            // climate field from turning every moderate area into forest.
            Add(BiomeId.Plains,            0.05f, 0.05f, 0.10f,-0.10f,76, 5, BlockType.Grass,   BlockType.Dirt,     BlockType.Water, TreeType.Oak,   0.004f,new float3(0.38f,0.58f,0.25f));
            Add(BiomeId.Mountain,         -0.10f, 0.00f, 0.65f,-0.25f,140,35, BlockType.Stone,   BlockType.Stone,    BlockType.Water, TreeType.None,  0.000f,new float3(0.42f,0.43f,0.45f));
            return b;
        }
    }
}
