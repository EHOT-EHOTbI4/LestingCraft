using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace LestingCraft
{
    // Item ids are deliberately independent from BlockType ids. Block items use
    // a stable offset so adding a survival item never renumbers world blocks.
    public enum ItemId : ushort
    {
        None = 0,
        Stick = 1,
        Fiber = 2,
        Cloth = 3,
        WoodenPickaxe = 10,
        WoodenAxe = 11,
        WoodenShovel = 12,
        StonePickaxe = 13,
        StoneAxe = 14,
        StoneShovel = 15,
        StoneSword = 16,
        Apple = 20,
        Berries = 21,
        WovenCap = 30,
        WovenTunic = 31,
        WovenPants = 32,
        WovenBoots = 33,
        WoodenHoe = 17,
        StoneHoe = 18,
        IronIngot = 200,
        CopperIngot = 201,
        GoldIngot = 202,
        SilverIngot = 203,
        TinIngot = 204,
        LeadIngot = 205,
        ZincIngot = 206,
        NickelIngot = 207,
        CobaltIngot = 208,
        ChromiumIngot = 209,
        ManganeseIngot = 210,
        AluminiumIngot = 211,
        TitaniumIngot = 212,
        TungstenIngot = 213,
        MolybdenumIngot = 214,
        UraniumIngot = 215,
        PlatinumIngot = 216,
        PalladiumIngot = 217,
        AntimonyIngot = 218,
        MercuryIngot = 219,
        SteelIngot = 220,
        Diamond = 221,
        CopperPickaxe = 300,
        CopperAxe = 301,
        CopperShovel = 302,
        CopperHoe = 303,
        IronPickaxe = 304,
        IronAxe = 305,
        IronShovel = 306,
        IronHoe = 307,
        SteelPickaxe = 308,
        SteelAxe = 309,
        SteelShovel = 310,
        SteelHoe = 311,
        GoldPickaxe = 312,
        GoldAxe = 313,
        GoldShovel = 314,
        GoldHoe = 315,
        DiamondPickaxe = 316,
        DiamondAxe = 317,
        DiamondShovel = 318,
        DiamondHoe = 319,
        BlockItemBase = 100
    }

    public enum ItemCategory : byte { Block, Material, Tool, Weapon, Food, Armor }
    public enum ToolKind : byte { None, Pickaxe, Axe, Shovel, Sword, Hoe }
    public enum ToolTier : byte { Hand = 0, Wood = 1, Stone = 2, Copper = 3, Iron = 4, Steel = 5, Gold = 6, Diamond = 7 }
    public enum EquipmentSlot : byte { None, Head, Chest, Legs, Feet }

    [Serializable]
    public struct ItemDef
    {
        public ItemId id;
        public string name;
        public string description;
        public ItemCategory category;
        public int maxStack;
        public int maxDurability;
        public ToolKind toolKind;
        public ToolTier toolTier;
        public float miningMultiplier;
        public float damage;
        public float foodValue;
        public float saturationValue;
        public int armorValue;
        public EquipmentSlot equipmentSlot;
        public byte blockId;
        public Color color;
    }

    [NoAutoStaticsCleanup]
    public static class ItemDatabase
    {
        public const byte NoBlock = 255;
        public const int BlockItemBase = (int)ItemId.BlockItemBase;

        static readonly ItemDef[] SpecialDefs = BuildSpecialDefs();
        static readonly Dictionary<ItemId, ItemDef> SpecialLookup = BuildSpecialLookup();

        public static ItemDef Get(ItemId id)
        {
            int numeric = (int)id;
            if (numeric >= BlockItemBase && numeric < BlockItemBase + BlockDatabase.Count)
                return GetBlockDef((byte)(numeric - BlockItemBase));
            if (SpecialLookup.TryGetValue(id, out var def)) return def;
            return Get(ItemId.None);
        }

        public static ItemDef GetBlockDef(byte blockId)
        {
            if (blockId == 0 || blockId >= BlockDatabase.Count) return Get(ItemId.None);
            var block = BlockDatabase.Get(blockId);
            return new ItemDef
            {
                id = (ItemId)(BlockItemBase + blockId),
                name = GetBlockDisplayName(blockId, block.name),
                description = "Блок мира LestingCraft: " + block.name,
                category = ItemCategory.Block,
                maxStack = 64,
                maxDurability = 0,
                toolKind = ToolKind.None,
                toolTier = ToolTier.Hand,
                miningMultiplier = 1f,
                damage = 0f,
                foodValue = 0f,
                saturationValue = 0f,
                armorValue = 0,
                equipmentSlot = EquipmentSlot.None,
                blockId = blockId,
                color = block.tint
            };
        }

        public static ItemId GetBlockItem(byte blockId)
        {
            if (blockId == 0 || blockId >= BlockDatabase.Count) return ItemId.None;
            return (ItemId)(BlockItemBase + blockId);
        }

        public static bool TryGetBlock(ItemId itemId, out byte blockId)
        {
            int numeric = (int)itemId;
            if (numeric >= BlockItemBase && numeric < BlockItemBase + BlockDatabase.Count)
            {
                blockId = (byte)(numeric - BlockItemBase);
                return blockId != 0;
            }
            blockId = 0;
            return false;
        }

        public static bool IsTool(ItemId id)
        {
            var def = Get(id);
            return def.toolKind != ToolKind.None || def.category == ItemCategory.Tool || def.category == ItemCategory.Weapon;
        }

        public static IEnumerable<ItemDef> All()
        {
            foreach (var def in SpecialDefs)
                if (def.id != ItemId.None) yield return def;
            for (int i = 1; i < BlockDatabase.Count; i++)
            {
                var block = BlockDatabase.Get((byte)i);
                if (!block.liquid) yield return GetBlockDef((byte)i);
            }
        }

        static Dictionary<ItemId, ItemDef> BuildSpecialLookup()
        {
            var result = new Dictionary<ItemId, ItemDef>();
            foreach (var def in SpecialDefs)
                if (def.id != ItemId.None || def.name == "Пусто") result[def.id] = def;
            return result;
        }

        static ItemDef[] BuildSpecialDefs()
        {
            var defs = new ItemDef[320];
            defs[0] = new ItemDef
            {
                id = ItemId.None, name = "Пусто", description = "Пустой слот",
                category = ItemCategory.Material, maxStack = 0, blockId = NoBlock,
                color = Color.clear
            };
            void Add(ItemId id, string name, string description, ItemCategory category,
                int maxStack, Color color, ToolKind tool = ToolKind.None,
                ToolTier tier = ToolTier.Hand, float mining = 1f, float damage = 0f,
                float food = 0f, float saturation = 0f, int durability = 0,
                int armor = 0, EquipmentSlot equipment = EquipmentSlot.None)
            {
                defs[(int)id] = new ItemDef
                {
                    id = id, name = name, description = description, category = category,
                    maxStack = maxStack, maxDurability = durability, toolKind = tool,
                    toolTier = tier, miningMultiplier = mining, damage = damage,
                    foodValue = food, saturationValue = saturation, armorValue = armor,
                    equipmentSlot = equipment, blockId = NoBlock, color = color
                };
            }
            Add(ItemId.Stick, "Палка", "Основная деталь для инструментов.", ItemCategory.Material, 64, new Color(0.55f, 0.38f, 0.20f));
            Add(ItemId.Fiber, "Волокно", "Растительное волокно для ткани и плетёной брони.", ItemCategory.Material, 64, new Color(0.48f, 0.68f, 0.28f));
            Add(ItemId.Cloth, "Ткань", "Плотная ткань из растительных волокон.", ItemCategory.Material, 64, new Color(0.72f, 0.68f, 0.52f));
            Add(ItemId.WoodenPickaxe, "Деревянная кирка", "Быстрая добыча камня и руды.", ItemCategory.Tool, 1, new Color(0.62f, 0.43f, 0.22f), ToolKind.Pickaxe, ToolTier.Wood, 2.5f, 2f, durability: 60);
            Add(ItemId.WoodenAxe, "Деревянный топор", "Быстро валит дерево.", ItemCategory.Tool, 1, new Color(0.62f, 0.43f, 0.22f), ToolKind.Axe, ToolTier.Wood, 3f, 3f, durability: 60);
            Add(ItemId.WoodenShovel, "Деревянная лопата", "Ускоряет работу с землёй и песком.", ItemCategory.Tool, 1, new Color(0.62f, 0.43f, 0.22f), ToolKind.Shovel, ToolTier.Wood, 2.5f, 2f, durability: 60);
            Add(ItemId.StonePickaxe, "Каменная кирка", "Позволяет добывать прочный камень и обсидиан.", ItemCategory.Tool, 1, new Color(0.48f, 0.50f, 0.54f), ToolKind.Pickaxe, ToolTier.Stone, 4f, 4f, durability: 140);
            Add(ItemId.StoneAxe, "Каменный топор", "Прочный инструмент для древесины.", ItemCategory.Tool, 1, new Color(0.48f, 0.50f, 0.54f), ToolKind.Axe, ToolTier.Stone, 4f, 5f, durability: 140);
            Add(ItemId.StoneShovel, "Каменная лопата", "Быстро обрабатывает грунт.", ItemCategory.Tool, 1, new Color(0.48f, 0.50f, 0.54f), ToolKind.Shovel, ToolTier.Stone, 4f, 3f, durability: 140);
            Add(ItemId.StoneSword, "Каменный меч", "Близкий бой и защита от опасности.", ItemCategory.Weapon, 1, new Color(0.48f, 0.50f, 0.54f), ToolKind.Sword, ToolTier.Stone, 1f, 7f, durability: 140);
            Add(ItemId.Apple, "Яблоко", "Лесной плод. Восстанавливает голод.", ItemCategory.Food, 16, new Color(0.82f, 0.20f, 0.16f), food: 4f, saturation: 3f);
            Add(ItemId.Berries, "Ягоды", "Небольшой лесной перекус.", ItemCategory.Food, 32, new Color(0.55f, 0.20f, 0.65f), food: 2f, saturation: 1f);
            Add(ItemId.WovenCap, "Плетёный головной убор", "Лёгкая защита головы из волокна.", ItemCategory.Armor, 1, new Color(0.68f, 0.62f, 0.42f), armor: 1, equipment: EquipmentSlot.Head);
            Add(ItemId.WovenTunic, "Плетёная куртка", "Защита туловища из плотной ткани.", ItemCategory.Armor, 1, new Color(0.68f, 0.62f, 0.42f), armor: 3, equipment: EquipmentSlot.Chest);
            Add(ItemId.WovenPants, "Плетёные штаны", "Защита ног из волокна.", ItemCategory.Armor, 1, new Color(0.68f, 0.62f, 0.42f), armor: 2, equipment: EquipmentSlot.Legs);
            Add(ItemId.WovenBoots, "Плетёные ботинки", "Защита стоп и смягчение падений.", ItemCategory.Armor, 1, new Color(0.68f, 0.62f, 0.42f), armor: 1, equipment: EquipmentSlot.Feet);

            ItemId[] ingotIds =
            {
                ItemId.IronIngot, ItemId.CopperIngot, ItemId.GoldIngot, ItemId.SilverIngot,
                ItemId.TinIngot, ItemId.LeadIngot, ItemId.ZincIngot, ItemId.NickelIngot,
                ItemId.CobaltIngot, ItemId.ChromiumIngot, ItemId.ManganeseIngot, ItemId.AluminiumIngot,
                ItemId.TitaniumIngot, ItemId.TungstenIngot, ItemId.MolybdenumIngot, ItemId.UraniumIngot,
                ItemId.PlatinumIngot, ItemId.PalladiumIngot, ItemId.AntimonyIngot, ItemId.MercuryIngot,
                ItemId.SteelIngot
            };
            string[] ingotNames =
            {
                "Железный", "Медный", "Золотой", "Серебряный", "Оловянный",
                "Свинецовый", "Цинковый", "Никелевый", "Кобальтовый", "Хромовый",
                "Марганцевый", "Алюминиевый", "Титановый", "Вольфрамовый", "Молибденовый",
                "Урановый", "Платиновый", "Палладиевый", "Сурьмяный", "Ртутный", "Стальной"
            };
            Color[] ingotColors =
            {
                new Color(0.62f, 0.48f, 0.36f), new Color(0.85f, 0.36f, 0.16f),
                new Color(1.00f, 0.78f, 0.18f), new Color(0.82f, 0.86f, 0.90f),
                new Color(0.65f, 0.72f, 0.72f), new Color(0.38f, 0.42f, 0.48f),
                new Color(0.55f, 0.65f, 0.62f), new Color(0.62f, 0.68f, 0.58f),
                new Color(0.20f, 0.35f, 0.75f), new Color(0.25f, 0.18f, 0.12f),
                new Color(0.48f, 0.32f, 0.58f), new Color(0.72f, 0.48f, 0.28f),
                new Color(0.55f, 0.58f, 0.62f), new Color(0.30f, 0.32f, 0.36f),
                new Color(0.42f, 0.48f, 0.52f), new Color(0.30f, 0.75f, 0.30f),
                new Color(0.82f, 0.80f, 0.72f), new Color(0.72f, 0.76f, 0.82f),
                new Color(0.58f, 0.62f, 0.68f), new Color(0.65f, 0.72f, 0.78f),
                new Color(0.42f, 0.46f, 0.52f)
            };
            for (int i = 0; i < ingotIds.Length; i++)
                Add(ingotIds[i], ingotNames[i] + " слиток", "Продукт плавки руды в печи.", ItemCategory.Material, 64, ingotColors[i]);
            Add(ItemId.Diamond, "Алмаз", "Редкий кристалл, выпадающий из кристального подземного камня.", ItemCategory.Material, 16, new Color(0.30f, 0.85f, 0.72f));

            void AddTool(ItemId id, string name, ToolKind kind, ToolTier tier, int durability,
                float mining, float damage, Color color)
            {
                Add(id, name, "Инструмент с собственной прочностью и скоростью работы.", ItemCategory.Tool, 1,
                    color, kind, tier, mining, damage, durability: durability);
            }
            AddTool(ItemId.WoodenHoe, "Деревянная мотыга", ToolKind.Hoe, ToolTier.Wood, 60, 1.4f, 1f, new Color(0.62f, 0.43f, 0.22f));
            AddTool(ItemId.StoneHoe, "Каменная мотыга", ToolKind.Hoe, ToolTier.Stone, 140, 2.2f, 2f, new Color(0.48f, 0.50f, 0.54f));

            ItemId[] toolIds =
            {
                ItemId.CopperPickaxe, ItemId.CopperAxe, ItemId.CopperShovel, ItemId.CopperHoe,
                ItemId.IronPickaxe, ItemId.IronAxe, ItemId.IronShovel, ItemId.IronHoe,
                ItemId.SteelPickaxe, ItemId.SteelAxe, ItemId.SteelShovel, ItemId.SteelHoe,
                ItemId.GoldPickaxe, ItemId.GoldAxe, ItemId.GoldShovel, ItemId.GoldHoe,
                ItemId.DiamondPickaxe, ItemId.DiamondAxe, ItemId.DiamondShovel, ItemId.DiamondHoe
            };
            string[] materialNames = { "Медный", "Железный", "Стальной", "Золотой", "Алмазный" };
            string[] toolNames = { "кирка", "топор", "лопата", "мотыга" };
            ToolKind[] kinds = { ToolKind.Pickaxe, ToolKind.Axe, ToolKind.Shovel, ToolKind.Hoe };
            ToolTier[] tiers = { ToolTier.Copper, ToolTier.Iron, ToolTier.Steel, ToolTier.Gold, ToolTier.Diamond };
            int[] durability = { 180, 240, 360, 100, 600 };
            float[] materialSpeed = { 5f, 6f, 8f, 7f, 10f };
            float[] kindSpeed = { 1f, 1.15f, 0.90f, 0.45f };
            Color[] toolColors =
            {
                new Color(0.85f, 0.36f, 0.16f), new Color(0.62f, 0.64f, 0.66f),
                new Color(0.42f, 0.46f, 0.52f), new Color(1.00f, 0.78f, 0.18f),
                new Color(0.30f, 0.85f, 0.72f)
            };
            for (int i = 0; i < toolIds.Length; i++)
            {
                int material = i / 4;
                int kind = i % 4;
                AddTool(toolIds[i], materialNames[material] + " " + toolNames[kind], kinds[kind], tiers[material],
                    durability[material], materialSpeed[material] * kindSpeed[kind],
                    2f + material * 1.5f + kind, toolColors[material]);
            }
            return defs;
        }

        static string GetBlockDisplayName(byte id, string fallback)
        {
            var ore = OreDatabase.Get(id);
            if (ore.HasValue) return ore.Value.name;
            switch ((BlockType)id)
            {
                case BlockType.Workbench: return "Верстак";
                case BlockType.Furnace: return "Печь";
                case BlockType.Torch: return "Факел";
                case BlockType.DeepStone: return "Глубинный камень";
                case BlockType.CaveSand: return "Подземный песок";
                case BlockType.CrystalStone: return "Кристальный камень";
                case BlockType.LavaStone: return "Лавовый камень";
                case BlockType.Grass: return "Трава";
                case BlockType.Dirt: return "Земля";
                case BlockType.Stone: return "Камень";
                case BlockType.Sand: return "Песок";
                case BlockType.Snow: return "Снег";
                case BlockType.Ice: return "Лёд";
                case BlockType.OakWood: return "Дубовое бревно";
                case BlockType.OakLeaves: return "Дубовая листва";
                case BlockType.PineWood: return "Хвойное бревно";
                case BlockType.PineLeaves: return "Хвойная листва";
                case BlockType.BirchWood: return "Берёзовое бревно";
                case BlockType.BirchLeaves: return "Берёзовая листва";
                case BlockType.AcaciaWood: return "Акациевое бревно";
                case BlockType.AcaciaLeaves: return "Акациевая листва";
                case BlockType.JungleWood: return "Тропическое бревно";
                case BlockType.JungleLeaves: return "Тропическая листва";
                case BlockType.Sandstone: return "Песчаник";
                case BlockType.Cobblestone: return "Булыжник";
                case BlockType.Planks: return "Доски";
                case BlockType.Glowshroom: return "Светогриб";
                case BlockType.GrassTuft: return "Травяной пучок";
                case BlockType.Fern: return "Папоротник";
                case BlockType.Reed: return "Тростник";
                case BlockType.Flower: return "Цветок";
                case BlockType.Rock: return "Каменный валун";
                case BlockType.Bush: return "Ягодный куст";
                case BlockType.Bedrock: return "Бедрок";
                case BlockType.Obsidian: return "Обсидиан";
                default: return fallback;
            }
        }
    }
}
