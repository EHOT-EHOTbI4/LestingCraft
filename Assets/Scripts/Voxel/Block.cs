using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace LestingCraft
{
    public enum BlockType : byte
    {
        Air = 0,
        Grass = 1,
        Dirt = 2,
        Stone = 3,
        Sand = 4,
        Snow = 5,
        Ice = 6,
        Water = 7,
        OakWood = 8,
        OakLeaves = 9,
        PineWood = 10,
        PineLeaves = 11,
        BirchWood = 12,
        BirchLeaves = 13,
        AcaciaWood = 14,
        AcaciaLeaves = 15,
        JungleWood = 16,
        JungleLeaves = 17,
        Sandstone = 18,
        Terracotta = 19,
        Clay = 20,
        Basalt = 21,
        Obsidian = 22,
        Lava = 23,
        Mycelium = 24,
        Glowshroom = 25,
        CoralSand = 26,
        Gravel = 27,
        Cobblestone = 28,
        Bedrock = 29,
        Podzol = 30,
        PackedIce = 31,
        Permafrost = 32,
        Ash = 33,
        Bamboo = 34,
        MossyStone = 35,
        AutumnLeaves = 36,
        Planks = 37,
        GrassTuft = 38,
        Fern = 39,
        Reed = 40,
        Flower = 41,
        Rock = 42,
        Bush = 43,
        Workbench = 44,
        Furnace = 45,
        Torch = 46,
        DeepStone = 47,
        CaveSand = 48,
        CrystalStone = 49,
        LavaStone = 50,
        IronOre = 51,
        CopperOre = 52,
        GoldOre = 53,
        SilverOre = 54,
        TinOre = 55,
        LeadOre = 56,
        ZincOre = 57,
        NickelOre = 58,
        CobaltOre = 59,
        ChromiteOre = 60,
        ManganeseOre = 61,
        BauxiteOre = 62,
        TitaniumOre = 63,
        TungstenOre = 64,
        MolybdenumOre = 65,
        UraniumOre = 66,
        PlatinumOre = 67,
        PalladiumOre = 68,
        AntimonyOre = 69,
        MercuryOre = 70
    }

    public enum MeshCategory : byte { Opaque = 0, Leaf = 1, Liquid = 2 }

    [System.Serializable]
    public struct BlockDef
    {
        public byte id;
        public string name;
        public bool solid;     // participates in player collision
        public bool opaque;    // blocks light / hides neighbour faces
        public bool liquid;
        public bool leaf;      // alpha-cutout, wind sway
        public bool groundDetail; // small crossed-quad vegetation, not a solid cube
        public float roughness;
        public float ao;       // baked-ish AO multiplier from texture
        public float emissive; // 0..1
        public Color tint;
    }

    public static class BlockDatabase
    {
        public const int Count = 71;
        // Immutable block metadata is intentionally shared across Play sessions.
        [NoAutoStaticsCleanup]
        public static readonly BlockDef[] Defs = Build();

        static BlockDef[] Build()
        {
            var d = new BlockDef[Count];
            void Set(byte id, string n, bool solid, bool opaque, bool liquid, bool leaf, float r, float ao, float em, Color t, bool groundDetail = false)
            {
                d[id] = new BlockDef { id = id, name = n, solid = solid, opaque = opaque,
                    liquid = liquid, leaf = leaf, groundDetail = groundDetail, roughness = r, ao = ao, emissive = em, tint = t };
            }
            Color white = Color.white;
            Set(0, "Air", false, false, false, false, 1f, 1f, 0f, white);
            Set(1, "Grass", true, true, false, false, 0.9f, 0.85f, 0f, new Color(0.30f,0.62f,0.24f));
            Set(2, "Dirt", true, true, false, false, 0.95f, 0.9f, 0f, new Color(0.42f,0.30f,0.20f));
            Set(3, "Stone", true, true, false, false, 0.8f, 0.8f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(4, "Sand", true, true, false, false, 0.95f, 0.95f, 0f, new Color(0.83f,0.74f,0.50f));
            Set(5, "Snow", true, true, false, false, 0.6f, 0.9f, 0f, new Color(0.92f,0.94f,0.97f));
            Set(6, "Ice", true, true, false, false, 0.1f, 0.85f, 0f, new Color(0.75f,0.88f,0.95f));
            Set(7, "Water", false, false, true, false, 0.05f, 1f, 0f, new Color(0.10f,0.34f,0.55f));
            Set(8, "OakWood", true, true, false, false, 0.75f, 0.85f, 0f, new Color(0.45f,0.32f,0.18f));
            Set(9, "OakLeaves", true, false, false, true, 0.8f, 0.8f, 0f, new Color(0.20f,0.45f,0.16f));
            Set(10, "PineWood", true, true, false, false, 0.75f, 0.85f, 0f, new Color(0.40f,0.28f,0.16f));
            Set(11, "PineLeaves", true, false, false, true, 0.85f, 0.8f, 0f, new Color(0.10f,0.35f,0.16f));
            Set(12, "BirchWood", true, true, false, false, 0.7f, 0.85f, 0f, new Color(0.78f,0.74f,0.66f));
            Set(13, "BirchLeaves", true, false, false, true, 0.8f, 0.8f, 0f, new Color(0.45f,0.62f,0.25f));
            Set(14, "AcaciaWood", true, true, false, false, 0.75f, 0.85f, 0f, new Color(0.55f,0.40f,0.22f));
            Set(15, "AcaciaLeaves", true, false, false, true, 0.8f, 0.8f, 0f, new Color(0.55f,0.62f,0.20f));
            Set(16, "JungleWood", true, true, false, false, 0.7f, 0.85f, 0f, new Color(0.48f,0.34f,0.18f));
            Set(17, "JungleLeaves", true, false, false, true, 0.85f, 0.8f, 0f, new Color(0.12f,0.40f,0.14f));
            Set(18, "Sandstone", true, true, false, false, 0.9f, 0.9f, 0f, new Color(0.80f,0.70f,0.46f));
            Set(19, "Terracotta", true, true, false, false, 0.92f, 0.9f, 0f, new Color(0.72f,0.36f,0.22f));
            Set(20, "Clay", true, true, false, false, 0.9f, 0.9f, 0f, new Color(0.78f,0.55f,0.42f));
            Set(21, "Basalt", true, true, false, false, 0.7f, 0.75f, 0f, new Color(0.22f,0.22f,0.24f));
            Set(22, "Obsidian", true, true, false, false, 0.25f, 0.7f, 0f, new Color(0.10f,0.06f,0.16f));
            Set(23, "Lava", false, false, true, false, 0.3f, 1f, 1f, new Color(1.0f,0.40f,0.05f));
            Set(24, "Mycelium", true, true, false, false, 0.9f, 0.85f, 0f, new Color(0.45f,0.40f,0.55f));
            Set(25, "Glowshroom", true, false, false, true, 0.6f, 0.8f, 1f, new Color(0.30f,0.85f,0.95f));
            Set(26, "CoralSand", true, true, false, false, 0.9f, 0.95f, 0f, new Color(0.93f,0.90f,0.80f));
            Set(27, "Gravel", true, true, false, false, 0.9f, 0.9f, 0f, new Color(0.50f,0.50f,0.52f));
            Set(28, "Cobblestone", true, true, false, false, 0.85f, 0.85f, 0f, new Color(0.42f,0.42f,0.44f));
            Set(29, "Bedrock", true, true, false, false, 0.95f, 0.8f, 0f, new Color(0.20f,0.20f,0.20f));
            Set(30, "Podzol", true, true, false, false, 0.92f, 0.88f, 0f, new Color(0.52f,0.34f,0.20f));
            Set(31, "PackedIce", true, true, false, false, 0.08f, 0.85f, 0f, new Color(0.80f,0.92f,0.98f));
            Set(32, "Permafrost", true, true, false, false, 0.9f, 0.85f, 0f, new Color(0.55f,0.52f,0.50f));
            Set(33, "Ash", true, true, false, false, 0.95f, 0.9f, 0f, new Color(0.32f,0.32f,0.34f));
            Set(34, "Bamboo", true, true, false, false, 0.7f, 0.85f, 0f, new Color(0.45f,0.62f,0.30f));
            Set(35, "MossyStone", true, true, false, false, 0.85f, 0.8f, 0f, new Color(0.35f,0.40f,0.30f));
            Set(36, "AutumnLeaves", true, false, false, true, 0.8f, 0.8f, 0f, new Color(0.78f,0.42f,0.12f));
            Set(37, "Planks", true, true, false, false, 0.78f, 0.9f, 0f, new Color(0.56f,0.40f,0.24f));
            // Small natural details are appended so existing block IDs and
            // saved hotbar selections remain stable.
            Set(38, "GrassTuft", false, false, false, true, 0.90f, 0.90f, 0f, new Color(0.28f,0.55f,0.20f), true);
            Set(39, "Fern", false, false, false, true, 0.88f, 0.85f, 0f, new Color(0.16f,0.45f,0.18f), true);
            Set(40, "Reed", false, false, false, true, 0.90f, 0.90f, 0f, new Color(0.42f,0.58f,0.24f), true);
            Set(41, "Flower", false, false, false, true, 0.85f, 0.90f, 0f, new Color(0.75f,0.35f,0.55f), true);
            Set(42, "Rock", true, true, false, false, 0.82f, 0.80f, 0f, new Color(0.38f,0.40f,0.42f));
            Set(43, "Bush", false, false, false, true, 0.88f, 0.86f, 0f, new Color(0.18f,0.43f,0.16f), true);
            Set(44, "Workbench", true, true, false, false, 0.78f, 0.88f, 0f, new Color(0.56f,0.40f,0.24f));
            Set(45, "Furnace", true, true, false, false, 0.82f, 0.78f, 0.12f, new Color(0.38f,0.38f,0.40f));
            Set(46, "Torch", false, false, false, true, 0.80f, 0.90f, 1f, new Color(1.0f,0.62f,0.20f), true);
            Set(47, "DeepStone", true, true, false, false, 0.72f, 0.72f, 0f, new Color(0.25f,0.27f,0.31f));
            Set(48, "CaveSand", true, true, false, false, 0.94f, 0.92f, 0f, new Color(0.56f,0.48f,0.34f));
            Set(49, "CrystalStone", true, true, false, false, 0.42f, 0.76f, 0.18f, new Color(0.30f,0.42f,0.48f));
            Set(50, "LavaStone", true, true, false, false, 0.68f, 0.74f, 0.35f, new Color(0.30f,0.16f,0.12f));
            Set(51, "IronOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(52, "CopperOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(53, "GoldOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(54, "SilverOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(55, "TinOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(56, "LeadOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(57, "ZincOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(58, "NickelOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(59, "CobaltOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(60, "ChromiteOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(61, "ManganeseOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(62, "BauxiteOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(63, "TitaniumOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(64, "TungstenOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(65, "MolybdenumOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(66, "UraniumOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(67, "PlatinumOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(68, "PalladiumOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(69, "AntimonyOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            Set(70, "MercuryOre", true, true, false, false, 0.68f, 0.80f, 0f, new Color(0.45f,0.45f,0.47f));
            return d;
        }

        public static BlockDef Get(byte id) => Defs[id];
        public static bool IsSolid(byte id) => Defs[id].solid;
        public static bool IsOpaque(byte id) => Defs[id].opaque;
        public static bool IsLiquid(byte id) => Defs[id].liquid;
        public static bool IsLeaf(byte id) => Defs[id].leaf;
        public static bool IsGroundDetail(byte id) => Defs[id].groundDetail;
        public static bool IsAir(byte id) => id == 0;

        public static MeshCategory Category(byte id)
        {
            if (Defs[id].liquid) return MeshCategory.Liquid;
            if (Defs[id].leaf) return MeshCategory.Leaf;
            return MeshCategory.Opaque;
        }

        // face of block a towards neighbour b should be drawn?
        public static bool FaceVisible(byte a, byte b)
        {
            if (a == 0) return false;
            if (Defs[a].liquid) return b == 0 || Defs[b].leaf;
            if (Defs[a].leaf) return b == 0 || Defs[b].liquid;
            return b == 0 || Defs[b].liquid || Defs[b].leaf;
        }
    }
}
