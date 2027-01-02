using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace LestingCraft
{
    public enum OreRarity : byte { Common, Uncommon, Rare, VeryRare }

    public struct OreDefinition
    {
        public BlockType block;
        public string name;
        public OreRarity rarity;
        public int minDepth;
        public int maxDepth;
        public float hardness;
        public ToolTier requiredTier;
        public ItemId smelted;
        public float smeltTime;
        public Color mineralColor;
        public byte pattern;
    }

    [NoAutoStaticsCleanup]
    public static class OreDatabase
    {
        public const int Count = 20;
        public static readonly OreDefinition[] Defs = Build();

        static OreDefinition[] Build()
        {
            return new[]
            {
                D(BlockType.IronOre, "Железная руда", OreRarity.Common, 5, 80, 3.2f, ToolTier.Wood, ItemId.IronIngot, 8f, new Color(0.62f, 0.48f, 0.36f), 0),
                D(BlockType.CopperOre, "Медная руда", OreRarity.Common, 8, 90, 3.4f, ToolTier.Wood, ItemId.CopperIngot, 9f, new Color(0.85f, 0.36f, 0.16f), 1),
                D(BlockType.GoldOre, "Золотая руда", OreRarity.Rare, 5, 35, 4.0f, ToolTier.Stone, ItemId.GoldIngot, 12f, new Color(1.00f, 0.78f, 0.18f), 2),
                D(BlockType.SilverOre, "Серебряная руда", OreRarity.Uncommon, 20, 100, 3.8f, ToolTier.Stone, ItemId.SilverIngot, 11f, new Color(0.82f, 0.86f, 0.90f), 3),
                D(BlockType.TinOre, "Оловянная руда", OreRarity.Uncommon, 10, 70, 3.5f, ToolTier.Wood, ItemId.TinIngot, 10f, new Color(0.65f, 0.72f, 0.72f), 1),
                D(BlockType.LeadOre, "Свинецовая руда", OreRarity.Uncommon, 15, 90, 3.8f, ToolTier.Stone, ItemId.LeadIngot, 11f, new Color(0.38f, 0.42f, 0.48f), 0),
                D(BlockType.ZincOre, "Цинковая руда", OreRarity.Uncommon, 10, 80, 3.6f, ToolTier.Stone, ItemId.ZincIngot, 10f, new Color(0.55f, 0.65f, 0.62f), 3),
                D(BlockType.NickelOre, "Никелевая руда", OreRarity.Rare, 25, 110, 4.2f, ToolTier.Iron, ItemId.NickelIngot, 13f, new Color(0.62f, 0.68f, 0.58f), 2),
                D(BlockType.CobaltOre, "Кобальтовая руда", OreRarity.Rare, 35, 130, 4.5f, ToolTier.Iron, ItemId.CobaltIngot, 14f, new Color(0.20f, 0.35f, 0.75f), 3),
                D(BlockType.ChromiteOre, "Хромитовая руда", OreRarity.Rare, 30, 120, 4.8f, ToolTier.Steel, ItemId.ChromiumIngot, 15f, new Color(0.25f, 0.18f, 0.12f), 0),
                D(BlockType.ManganeseOre, "Марганцевая руда", OreRarity.Uncommon, 20, 100, 4.0f, ToolTier.Stone, ItemId.ManganeseIngot, 12f, new Color(0.48f, 0.32f, 0.58f), 2),
                D(BlockType.BauxiteOre, "Бокситовая руда", OreRarity.Common, 5, 60, 3.3f, ToolTier.Wood, ItemId.AluminiumIngot, 12f, new Color(0.72f, 0.48f, 0.28f), 1),
                D(BlockType.TitaniumOre, "Титановая руда", OreRarity.Rare, 40, 150, 5.0f, ToolTier.Steel, ItemId.TitaniumIngot, 16f, new Color(0.55f, 0.58f, 0.62f), 3),
                D(BlockType.TungstenOre, "Вольфрамовая руда", OreRarity.VeryRare, 60, 180, 5.8f, ToolTier.Steel, ItemId.TungstenIngot, 18f, new Color(0.30f, 0.32f, 0.36f), 0),
                D(BlockType.MolybdenumOre, "Молибденовая руда", OreRarity.VeryRare, 50, 160, 5.5f, ToolTier.Steel, ItemId.MolybdenumIngot, 17f, new Color(0.42f, 0.48f, 0.52f), 2),
                D(BlockType.UraniumOre, "Урановая руда", OreRarity.VeryRare, 70, 190, 5.7f, ToolTier.Iron, ItemId.UraniumIngot, 20f, new Color(0.30f, 0.75f, 0.30f), 3),
                D(BlockType.PlatinumOre, "Платиновая руда", OreRarity.VeryRare, 80, 200, 6.0f, ToolTier.Diamond, ItemId.PlatinumIngot, 22f, new Color(0.82f, 0.80f, 0.72f), 1),
                D(BlockType.PalladiumOre, "Палладиевая руда", OreRarity.VeryRare, 90, 210, 6.2f, ToolTier.Diamond, ItemId.PalladiumIngot, 23f, new Color(0.72f, 0.76f, 0.82f), 2),
                D(BlockType.AntimonyOre, "Сурьма", OreRarity.Uncommon, 15, 100, 4.1f, ToolTier.Iron, ItemId.AntimonyIngot, 13f, new Color(0.58f, 0.62f, 0.68f), 0),
                D(BlockType.MercuryOre, "Ртутная руда", OreRarity.Rare, 60, 180, 4.6f, ToolTier.Stone, ItemId.MercuryIngot, 16f, new Color(0.65f, 0.72f, 0.78f), 3)
            };
        }

        static OreDefinition D(BlockType block, string name, OreRarity rarity, int minDepth, int maxDepth,
            float hardness, ToolTier tier, ItemId smelted, float smeltTime, Color color, byte pattern)
        {
            return new OreDefinition
            {
                block = block, name = name, rarity = rarity, minDepth = minDepth, maxDepth = maxDepth,
                hardness = hardness, requiredTier = tier, smelted = smelted, smeltTime = smeltTime,
                mineralColor = color, pattern = pattern
            };
        }

        public static bool IsOre(byte blockId)
        {
            for (int i = 0; i < Defs.Length; i++) if ((byte)Defs[i].block == blockId) return true;
            return false;
        }

        public static OreDefinition? Get(byte blockId)
        {
            for (int i = 0; i < Defs.Length; i++) if ((byte)Defs[i].block == blockId) return Defs[i];
            return null;
        }

        public static ToolTier GetRequiredTier(byte blockId)
        {
            var definition = Get(blockId);
            return definition.HasValue ? definition.Value.requiredTier : ToolTier.Hand;
        }

        public static float GetHardness(byte blockId)
        {
            var definition = Get(blockId);
            return definition.HasValue ? definition.Value.hardness : 0f;
        }

        // Kept as a managed convenience API for gameplay and tests. Terrain
        // generation calls OreVeinGenerator directly so Burst never has to
        // compile this string-bearing metadata table.
        public static bool TryGetVeinBlock(int wx, int y, int wz, int seed, out byte block)
        {
            return OreVeinGenerator.TryGetVeinBlock(wx, y, wz, seed, out block);
        }
    }

    // Blittable, numeric-only view of the vein parameters. OreDefinition also
    // carries display strings for the inventory; keeping those strings out of
    // this type is required by the Burst terrain job.
    public struct OreVeinDefinition
    {
        public BlockType block;
        public OreRarity rarity;
        public int minDepth;
        public int maxDepth;

        public OreVeinDefinition(BlockType block, OreRarity rarity, int minDepth, int maxDepth)
        {
            this.block = block;
            this.rarity = rarity;
            this.minDepth = minDepth;
            this.maxDepth = maxDepth;
        }
    }

    // Pure Burst-friendly vein field. The values mirror OreDatabase.Defs;
    // SurvivalLogicTests checks the two tables stay in sync.
    public static class OreVeinGenerator
    {
        public const int Count = 20;

        public static OreVeinDefinition Get(int index)
        {
            switch (index)
            {
                case 0: return new OreVeinDefinition(BlockType.IronOre, OreRarity.Common, 5, 80);
                case 1: return new OreVeinDefinition(BlockType.CopperOre, OreRarity.Common, 8, 90);
                case 2: return new OreVeinDefinition(BlockType.GoldOre, OreRarity.Rare, 5, 35);
                case 3: return new OreVeinDefinition(BlockType.SilverOre, OreRarity.Uncommon, 20, 100);
                case 4: return new OreVeinDefinition(BlockType.TinOre, OreRarity.Uncommon, 10, 70);
                case 5: return new OreVeinDefinition(BlockType.LeadOre, OreRarity.Uncommon, 15, 90);
                case 6: return new OreVeinDefinition(BlockType.ZincOre, OreRarity.Uncommon, 10, 80);
                case 7: return new OreVeinDefinition(BlockType.NickelOre, OreRarity.Rare, 25, 110);
                case 8: return new OreVeinDefinition(BlockType.CobaltOre, OreRarity.Rare, 35, 130);
                case 9: return new OreVeinDefinition(BlockType.ChromiteOre, OreRarity.Rare, 30, 120);
                case 10: return new OreVeinDefinition(BlockType.ManganeseOre, OreRarity.Uncommon, 20, 100);
                case 11: return new OreVeinDefinition(BlockType.BauxiteOre, OreRarity.Common, 5, 60);
                case 12: return new OreVeinDefinition(BlockType.TitaniumOre, OreRarity.Rare, 40, 150);
                case 13: return new OreVeinDefinition(BlockType.TungstenOre, OreRarity.VeryRare, 60, 180);
                case 14: return new OreVeinDefinition(BlockType.MolybdenumOre, OreRarity.VeryRare, 50, 160);
                case 15: return new OreVeinDefinition(BlockType.UraniumOre, OreRarity.VeryRare, 70, 190);
                case 16: return new OreVeinDefinition(BlockType.PlatinumOre, OreRarity.VeryRare, 80, 200);
                case 17: return new OreVeinDefinition(BlockType.PalladiumOre, OreRarity.VeryRare, 90, 210);
                case 18: return new OreVeinDefinition(BlockType.AntimonyOre, OreRarity.Uncommon, 15, 100);
                case 19: return new OreVeinDefinition(BlockType.MercuryOre, OreRarity.Rare, 60, 180);
                default: return new OreVeinDefinition(BlockType.Air, OreRarity.Common, 0, 0);
            }
        }

        // A vein is selected in 3x3x3 cells. The shared noise makes clusters,
        // while depth and rarity gates prevent every ore from appearing everywhere.
        public static bool TryGetVeinBlock(int wx, int y, int wz, int seed, out byte block)
        {
            block = 0;
            if (y < 3 || y >= 220) return false;
            uint hash = MathUtil.Hash3(wx / 3, y / 3, wz / 3, seed + 601);
            // Reject most voxels before evaluating the more expensive vein
            // noise. The remaining world-space cells still form clusters.
            if ((MathUtil.Hash3(wx, y, wz, seed + 602) & 3u) != 0u) return false;
            float vein = MathUtil.Fbm3D(wx * 0.16f, y * 0.16f, wz * 0.16f, seed + 600, 2);
            if (vein < 0.34f) return false;
            int start = (int)(hash % (uint)Count);
            uint roll = (hash >> 8) & 255u;
            for (int i = 0; i < Count; i++)
            {
                var definition = Get((start + i) % Count);
                if (y < definition.minDepth || y > definition.maxDepth) continue;
                float threshold = definition.rarity == OreRarity.Common ? 0.34f :
                    definition.rarity == OreRarity.Uncommon ? 0.46f :
                    definition.rarity == OreRarity.Rare ? 0.58f : 0.68f;
                if (vein < threshold) continue;
                int frequency = definition.rarity == OreRarity.Common ? 220 :
                    definition.rarity == OreRarity.Uncommon ? 150 :
                    definition.rarity == OreRarity.Rare ? 80 : 38;
                if (roll >= frequency) continue;
                block = (byte)definition.block;
                return true;
            }
            return false;
        }
    }
}
