using UnityEngine;

namespace LestingCraft
{
    public enum BlockMaterial : byte { Soil, Stone, Wood, Sand, Plant, Ice, Other }

    // Gameplay metadata is separate from rendering metadata. In particular,
    // this file does not alter BlockTextureFactory or any texture slice.
    public static class BlockGameplay
    {
        public static bool IsUnbreakable(byte blockId) => blockId == (byte)BlockType.Bedrock;
        public static bool IsLiquid(byte blockId) => BlockDatabase.Get(blockId).liquid;

        public static float GetHardness(byte blockId)
        {
            switch ((BlockType)blockId)
            {
                case BlockType.Bedrock: return -1f;
                case BlockType.Obsidian: return 8f;
                case BlockType.Stone:
                case BlockType.Cobblestone:
                case BlockType.Rock:
                case BlockType.Basalt:
                case BlockType.MossyStone: return 3f;
                case BlockType.OakWood:
                case BlockType.PineWood:
                case BlockType.BirchWood:
                case BlockType.AcaciaWood:
                case BlockType.JungleWood:
                case BlockType.Bamboo:
                case BlockType.Planks: return 2f;
                case BlockType.OakLeaves:
                case BlockType.PineLeaves:
                case BlockType.BirchLeaves:
                case BlockType.AcaciaLeaves:
                case BlockType.JungleLeaves:
                case BlockType.AutumnLeaves:
                case BlockType.GrassTuft:
                case BlockType.Fern:
                case BlockType.Reed:
                case BlockType.Flower:
                case BlockType.Bush: return 0.35f;
                case BlockType.Sand:
                case BlockType.Sandstone:
                case BlockType.CoralSand: return 0.8f;
                case BlockType.Dirt:
                case BlockType.Grass:
                case BlockType.Clay:
                case BlockType.Terracotta:
                case BlockType.Mycelium:
                case BlockType.Podzol: return 1f;
                case BlockType.Ice:
                case BlockType.PackedIce:
                case BlockType.Permafrost: return 0.6f;
                default: return 1.4f;
            }
        }

        public static BlockMaterial GetMaterial(byte blockId)
        {
            switch ((BlockType)blockId)
            {
                case BlockType.Dirt:
                case BlockType.Grass:
                case BlockType.Clay:
                case BlockType.Terracotta:
                case BlockType.Mycelium:
                case BlockType.Podzol: return BlockMaterial.Soil;
                case BlockType.Stone:
                case BlockType.Cobblestone:
                case BlockType.Rock:
                case BlockType.Basalt:
                case BlockType.Obsidian:
                case BlockType.MossyStone: return BlockMaterial.Stone;
                case BlockType.OakWood:
                case BlockType.PineWood:
                case BlockType.BirchWood:
                case BlockType.AcaciaWood:
                case BlockType.JungleWood:
                case BlockType.Bamboo:
                case BlockType.Planks: return BlockMaterial.Wood;
                case BlockType.Sand:
                case BlockType.Sandstone:
                case BlockType.CoralSand:
                case BlockType.Gravel:
                case BlockType.Ash: return BlockMaterial.Sand;
                case BlockType.Ice:
                case BlockType.PackedIce:
                case BlockType.Permafrost: return BlockMaterial.Ice;
                case BlockType.OakLeaves:
                case BlockType.PineLeaves:
                case BlockType.BirchLeaves:
                case BlockType.AcaciaLeaves:
                case BlockType.JungleLeaves:
                case BlockType.AutumnLeaves:
                case BlockType.GrassTuft:
                case BlockType.Fern:
                case BlockType.Reed:
                case BlockType.Flower:
                case BlockType.Bush: return BlockMaterial.Plant;
                default: return BlockMaterial.Other;
            }
        }

        public static bool CanMine(byte blockId, ItemStack tool, out string reason)
        {
            reason = "";
            if (IsUnbreakable(blockId)) { reason = "Этот блок нельзя разрушить"; return false; }
            if (IsLiquid(blockId)) { reason = "Жидкость нельзя разрушить как блок"; return false; }
            var type = (BlockType)blockId;
            bool needsPickaxe = type == BlockType.Stone || type == BlockType.Cobblestone ||
                type == BlockType.Rock || type == BlockType.Basalt || type == BlockType.MossyStone ||
                type == BlockType.Obsidian;
            if (!needsPickaxe) return true;
            var def = tool != null ? ItemDatabase.Get(tool.Id) : ItemDatabase.Get(ItemId.None);
            ToolTier required = type == BlockType.Obsidian ? ToolTier.Stone : ToolTier.Wood;
            if (def.toolKind != ToolKind.Pickaxe || def.toolTier < required)
            {
                reason = required == ToolTier.Stone ? "Нужна каменная кирка" : "Нужна кирка";
                return false;
            }
            return true;
        }

        public static float GetMiningTime(byte blockId, ItemStack tool)
        {
            if (!CanMine(blockId, tool, out _)) return float.PositiveInfinity;
            float hardness = GetHardness(blockId);
            if (hardness < 0f) return float.PositiveInfinity;
            float multiplier = 1f;
            if (tool != null && !tool.IsEmpty)
            {
                var def = ItemDatabase.Get(tool.Id);
                multiplier = def.miningMultiplier > 0f ? def.miningMultiplier : 1f;
                // A non-matching tool still works, but is not an advantage.
                if ((GetMaterial(blockId) == BlockMaterial.Stone && def.toolKind != ToolKind.Pickaxe) ||
                    (GetMaterial(blockId) == BlockMaterial.Wood && def.toolKind != ToolKind.Axe) ||
                    ((GetMaterial(blockId) == BlockMaterial.Soil || GetMaterial(blockId) == BlockMaterial.Sand) && def.toolKind != ToolKind.Shovel))
                    multiplier = 0.65f;
            }
            return Mathf.Max(0.08f, hardness / multiplier);
        }

        public static ItemId GetDropItem(byte blockId)
        {
            if (IsUnbreakable(blockId) || IsLiquid(blockId)) return ItemId.None;
            switch ((BlockType)blockId)
            {
                case BlockType.GrassTuft:
                case BlockType.Fern:
                case BlockType.Reed: return ItemId.Fiber;
                case BlockType.Bush: return ItemId.Berries;
                case BlockType.Rock: return ItemDatabase.GetBlockItem((byte)BlockType.Stone);
                default: return ItemDatabase.GetBlockItem(blockId);
            }
        }

        public static int GetDropCount(byte blockId)
        {
            if (blockId == (byte)BlockType.Reed) return 2;
            return 1;
        }

        public static Color GetParticleColor(byte blockId) => BlockDatabase.Get(blockId).tint;

        public static bool IsPlaceable(ItemDef item)
        {
            if (item.category != ItemCategory.Block || item.blockId == ItemDatabase.NoBlock || item.blockId == 0) return false;
            return !BlockDatabase.Get(item.blockId).liquid;
        }
    }
}
