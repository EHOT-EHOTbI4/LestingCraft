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
        BlockItemBase = 100
    }

    public enum ItemCategory : byte { Block, Material, Tool, Weapon, Food, Armor }
    public enum ToolKind : byte { None, Pickaxe, Axe, Shovel, Sword }
    public enum ToolTier : byte { Hand = 0, Wood = 1, Stone = 2 }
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
            foreach (var def in SpecialDefs) result[def.id] = def;
            return result;
        }

        static ItemDef[] BuildSpecialDefs()
        {
            var defs = new ItemDef[34];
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
            return defs;
        }

        static string GetBlockDisplayName(byte id, string fallback)
        {
            switch ((BlockType)id)
            {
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
