using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LestingCraft
{
    // Original inventory hero geometry. Every visible detail is a box in one
    // merged mesh; there are no sprite cards, primitive GameObjects or per-part
    // materials. Coordinates are voxel units and are scaled only at mesh upload.
    internal static class InventoryVoxelModelFactory
    {
        const int AtlasSize = 256;
        const int TileSize = 64;
        const int TilesPerRow = 4;

        static readonly Color Skin = new Color(0.76f, 0.53f, 0.36f);
        static readonly Color SkinLight = new Color(0.86f, 0.64f, 0.45f);
        static readonly Color SkinShadow = new Color(0.53f, 0.32f, 0.21f);
        static readonly Color Hair = new Color(0.12f, 0.075f, 0.045f);
        static readonly Color HairLight = new Color(0.23f, 0.14f, 0.08f);
        static readonly Color HairAsh = new Color(0.18f, 0.16f, 0.14f);
        static readonly Color Jacket = new Color(0.20f, 0.34f, 0.29f);
        static readonly Color JacketLight = new Color(0.29f, 0.44f, 0.35f);
        static readonly Color JacketDark = new Color(0.095f, 0.18f, 0.16f);
        static readonly Color Shirt = new Color(0.12f, 0.15f, 0.17f);
        static readonly Color Pants = new Color(0.16f, 0.20f, 0.25f);
        static readonly Color PantsLight = new Color(0.23f, 0.28f, 0.33f);
        static readonly Color PantsDark = new Color(0.085f, 0.11f, 0.15f);
        static readonly Color Leather = new Color(0.29f, 0.16f, 0.09f);
        static readonly Color LeatherLight = new Color(0.43f, 0.26f, 0.14f);
        static readonly Color LeatherDark = new Color(0.13f, 0.075f, 0.045f);
        static readonly Color Sole = new Color(0.065f, 0.06f, 0.055f);
        static readonly Color Metal = new Color(0.48f, 0.52f, 0.50f);
        static readonly Color Brass = new Color(0.58f, 0.39f, 0.16f);
        static readonly Color Canvas = new Color(0.25f, 0.29f, 0.22f);
        static readonly Color CanvasLight = new Color(0.36f, 0.39f, 0.29f);
        static readonly Color CanvasDark = new Color(0.13f, 0.17f, 0.14f);
        static readonly Color Scarf = new Color(0.38f, 0.17f, 0.12f);
        static readonly Color EyeWhite = new Color(0.68f, 0.66f, 0.58f);
        static readonly Color Iris = new Color(0.055f, 0.10f, 0.10f);
        static readonly Color Mouth = new Color(0.25f, 0.12f, 0.10f);
        static readonly Color PlatformColor = new Color(0.075f, 0.095f, 0.125f);
        static readonly Color PlatformEdge = new Color(0.12f, 0.15f, 0.19f);

        internal enum VoxelTile : byte
        {
            Skin = 0,
            SkinLight = 1,
            Hair = 2,
            HairLight = 3,
            Jacket = 4,
            JacketDark = 5,
            Pants = 6,
            PantsDark = 7,
            Leather = 8,
            LeatherDark = 9,
            Metal = 10,
            Woven = 11,
            Canvas = 12,
            Cloth = 13,
            Sole = 14,
            Platform = 15
        }

        public static Texture2D CreateAtlas()
        {
            var texture = new Texture2D(AtlasSize, AtlasSize, TextureFormat.RGBA32, true, false);
            texture.name = "LC_InventoryHeroAtlas";
            texture.filterMode = FilterMode.Trilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.anisoLevel = 4;
            var pixels = new Color32[AtlasSize * AtlasSize];
            for (int tile = 0; tile < 16; tile++)
            {
                int tileX = tile % TilesPerRow;
                int tileY = tile / TilesPerRow;
                for (int y = 0; y < TileSize; y++)
                {
                    for (int x = 0; x < TileSize; x++)
                    {
                        float n = Hash01(x + tile * 71, y + tile * 37);
                        float fine = Hash01(x * 3 + tile * 13, y * 5 + tile * 17);
                        float value = 0.86f;
                        float roughness = 0.85f;
                        switch ((VoxelTile)tile)
                        {
                            case VoxelTile.Skin:
                                value = 0.88f + n * 0.09f;
                                if (fine > 0.982f) value *= 0.76f;
                                roughness = 0.68f;
                                break;
                            case VoxelTile.SkinLight:
                                value = 0.91f + n * 0.07f;
                                roughness = 0.65f;
                                break;
                            case VoxelTile.Hair:
                                value = 0.72f + n * 0.20f + Mathf.Sin(x * 0.72f) * 0.055f;
                                roughness = 0.82f;
                                break;
                            case VoxelTile.HairLight:
                                value = 0.80f + n * 0.16f + Mathf.Sin(x * 0.55f) * 0.06f;
                                roughness = 0.80f;
                                break;
                            case VoxelTile.Jacket:
                            case VoxelTile.JacketDark:
                                value = 0.81f + n * 0.13f + Mathf.Sin((x + y) * 0.65f) * 0.035f;
                                if (x % 16 == 0 || y % 16 == 0) value *= 0.84f;
                                if (x % 16 == 0 && y % 8 < 4) value *= 0.78f;
                                roughness = 0.93f;
                                break;
                            case VoxelTile.Pants:
                            case VoxelTile.PantsDark:
                                value = 0.80f + n * 0.14f + Mathf.Sin((x + y) * 0.85f) * 0.045f;
                                if ((x - y) % 12 == 0) value *= 0.86f;
                                roughness = 0.91f;
                                break;
                            case VoxelTile.Leather:
                            case VoxelTile.LeatherDark:
                                value = 0.76f + n * 0.20f;
                                if (fine > 0.965f) value *= 0.66f;
                                roughness = 0.57f;
                                break;
                            case VoxelTile.Metal:
                                value = 0.78f + n * 0.16f + Mathf.Sin(y * 0.48f) * 0.07f;
                                roughness = 0.30f;
                                break;
                            case VoxelTile.Woven:
                                value = 0.80f + n * 0.13f + (((x / 4 + y / 4) & 1) == 0 ? 0.055f : -0.055f);
                                if (x % 8 == 0 || y % 8 == 0) value *= 0.86f;
                                roughness = 0.95f;
                                break;
                            case VoxelTile.Canvas:
                                value = 0.80f + n * 0.14f + (((x / 3 + y / 3) & 1) == 0 ? 0.045f : -0.045f);
                                roughness = 0.94f;
                                break;
                            case VoxelTile.Cloth:
                                value = 0.82f + n * 0.13f + Mathf.Sin(x * 0.9f + y * 0.2f) * 0.04f;
                                roughness = 0.90f;
                                break;
                            case VoxelTile.Sole:
                                value = 0.62f + n * 0.27f;
                                if (fine > 0.94f) value *= 0.72f;
                                roughness = 0.98f;
                                break;
                            case VoxelTile.Platform:
                                value = 0.72f + n * 0.18f;
                                roughness = 0.88f;
                                break;
                        }
                        value = Mathf.Clamp01(value);
                        byte c = (byte)Mathf.RoundToInt(value * 255f);
                        byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(roughness) * 255f);
                        int px = tileX * TileSize + x;
                        int py = tileY * TileSize + y;
                        pixels[py * AtlasSize + px] = new Color32(c, c, c, a);
                    }
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        public static Mesh Build(ItemStack[] equipment, out int boxCount, out int armorCount)
        {
            var builder = new VoxelMeshBuilder();
            bool headArmor = TryGetArmor(equipment, 0, EquipmentSlot.Head, out _);
            bool feetArmor = TryGetArmor(equipment, 3, EquipmentSlot.Feet, out _);
            BuildLegs(builder, feetArmor);
            BuildTorso(builder);
            BuildArms(builder);
            // Scale the complete head assembly around the neck, including its
            // hair/face details. The body keeps its adult length and the head
            // no longer reads as a child's oversized cube.
            var headGeometry = new VoxelMeshBuilder();
            BuildHead(headGeometry, headArmor);
            builder.AppendScaled(headGeometry, HeadPivot(), 0.75f);
            BuildBackpack(builder);
            armorCount = BuildArmor(builder, equipment);
            boxCount = builder.BoxCount;
            return builder.Build("LC_InventoryHeroMesh");
        }

        public static Mesh BuildPlatform(out int boxCount)
        {
            var builder = new VoxelMeshBuilder();
            // The stepped octagonal display base gives the feet a grounded
            // surface and gives the preview key light a real shadow receiver.
            builder.Box(0f, -1.5f, 0f, 22f, 1f, 16f, VoxelTile.Platform, PlatformEdge);
            for (int z = -8; z <= 8; z++)
            {
                int inset = Mathf.Abs(z) > 7 ? 2 : Mathf.Abs(z) > 5 ? 1 : 0;
                int halfWidth = 11 - inset;
                builder.Box(0f, -0.5f, z, halfWidth * 2f, 1f, 1f,
                    VoxelTile.Platform, z % 2 == 0 ? PlatformColor : PlatformEdge);
            }
            boxCount = builder.BoxCount;
            return builder.Build("LC_InventoryHeroPlatform");
        }

        static bool TryGetArmor(ItemStack[] equipment, int index, EquipmentSlot slot, out ItemDef def)
        {
            def = default(ItemDef);
            if (equipment == null || index < 0 || index >= equipment.Length ||
                equipment[index] == null || equipment[index].IsEmpty) return false;
            def = ItemDatabase.Get(equipment[index].Id);
            return def.category == ItemCategory.Armor && def.equipmentSlot == slot;
        }

        static int BuildArmor(VoxelMeshBuilder b, ItemStack[] equipment)
        {
            int count = 0;
            for (int i = 0; i < 4; i++)
            {
                EquipmentSlot slot = (EquipmentSlot)(i + 1);
                if (!TryGetArmor(equipment, i, slot, out ItemDef def)) continue;
                count++;
                Color armor = def.color;
                Color light = Shade(armor, 1.16f);
                Color dark = Shade(armor, 0.62f);
                if (slot == EquipmentSlot.Head)
                {
                    var headArmorGeometry = new VoxelMeshBuilder();
                    BuildHeadArmor(headArmorGeometry, armor, light, dark);
                    b.AppendScaled(headArmorGeometry, HeadPivot(), 0.75f);
                }
                else if (slot == EquipmentSlot.Chest) BuildChestArmor(b, armor, light, dark);
                else if (slot == EquipmentSlot.Legs) BuildLegArmor(b, armor, light, dark);
                else if (slot == EquipmentSlot.Feet) BuildFeetArmor(b, armor, light, dark);
            }
            return count;
        }

        static void BuildLegs(VoxelMeshBuilder b, bool feetArmor)
        {
            B(b, 0f, 27f, 0f, 12f, 5f, 6f, VoxelTile.PantsDark, PantsDark);
            B(b, 0f, 29.5f, 0f, 13f, 2f, 6.5f, VoxelTile.Leather, LeatherDark);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 3.1f;
                B(b, x, 21f, 0f, 5.2f, 12f, 5.2f, VoxelTile.Pants, Pants);
                B(b, x + side * 2.7f, 21f, 0f, 0.6f, 10f, 5f, VoxelTile.PantsDark, PantsDark);
                B(b, x, 14f, 0.3f, 5.4f, 5f, 5.4f, VoxelTile.Pants, PantsLight);
                B(b, x, 8.5f, 0f, 4.8f, 7f, 4.8f, VoxelTile.Pants, Pants);
                B(b, x, 5.8f, 0f, 5.1f, 1.5f, 5.1f, VoxelTile.PantsDark, PantsDark);
                // Cargo pocket, flap, knee reinforcement and stitched straps.
                B(b, x + side * 2.9f, 18f, 1.2f, 1.2f, 5f, 3f, VoxelTile.PantsDark, PantsDark);
                B(b, x + side * 2.9f, 20.2f, 1.3f, 1.4f, 1f, 3.2f, VoxelTile.Pants, PantsLight);
                B(b, x, 14f, 3.0f, 4.2f, 3f, 1f, VoxelTile.Leather, LeatherDark);
                B(b, x, 14f, 3.6f, 3.2f, 1.2f, 0.4f, VoxelTile.Leather, LeatherLight);
                B(b, x - 2.6f, 14f, 0.5f, 0.5f, 1f, 5.5f, VoxelTile.Leather, LeatherDark);
                B(b, x + 2.6f, 14f, 0.5f, 0.5f, 1f, 5.5f, VoxelTile.Leather, LeatherDark);
                if (!feetArmor) BuildBoot(b, x);
            }
            B(b, 0f, 29.5f, 3.4f, 13f, 2f, 1f, VoxelTile.Leather, LeatherDark);
            B(b, 0f, 29.5f, 4.1f, 2f, 2f, 0.5f, VoxelTile.Metal, Brass);
            B(b, -5f, 28.5f, 3.5f, 3f, 3f, 2f, VoxelTile.Canvas, Canvas);
            B(b, 5f, 28.5f, 3.5f, 3f, 3f, 2f, VoxelTile.Canvas, CanvasDark);
            B(b, -5f, 29.7f, 4.6f, 3.2f, 0.6f, 0.4f, VoxelTile.Leather, LeatherLight);
            B(b, 5f, 29.7f, 4.6f, 3.2f, 0.6f, 0.4f, VoxelTile.Leather, LeatherLight);
        }

        static void BuildBoot(VoxelMeshBuilder b, float x)
        {
            B(b, x, 0.8f, 1f, 5.5f, 1.6f, 8f, VoxelTile.Sole, Sole);
            B(b, x, 3f, 0.5f, 5f, 4f, 6f, VoxelTile.Leather, Leather);
            B(b, x, 2.2f, 3.5f, 5f, 2.5f, 3f, VoxelTile.Leather, LeatherLight);
            B(b, x, 3f, -2.5f, 5f, 4f, 2f, VoxelTile.LeatherDark, LeatherDark);
            B(b, x, 1.8f, 5.1f, 4.5f, 1.2f, 0.6f, VoxelTile.LeatherDark, LeatherDark);
            for (int i = 0; i < 3; i++)
            {
                float z = 0.2f + i * 1.25f;
                B(b, x, 5.1f, z, 4.2f, 0.45f, 0.35f, VoxelTile.Cloth, LeatherLight);
                B(b, x - 1.8f, 5.1f, z, 0.45f, 0.6f, 0.45f, VoxelTile.Metal, Metal);
                B(b, x + 1.8f, 5.1f, z, 0.45f, 0.6f, 0.45f, VoxelTile.Metal, Metal);
            }
        }

        static void BuildTorso(VoxelMeshBuilder b)
        {
            // Broad shoulders, a tapered waist and overlapping clothing layers
            // establish an adult silhouette rather than a childlike cube body.
            B(b, 0f, 31f, 0f, 12f, 5f, 6f, VoxelTile.JacketDark, JacketDark);
            B(b, 0f, 37f, 0f, 15f, 9f, 7f, VoxelTile.Jacket, Jacket);
            B(b, 0f, 41f, 0f, 16f, 3f, 7f, VoxelTile.Jacket, JacketLight);
            B(b, 0f, 37f, -3.6f, 14f, 10f, 1f, VoxelTile.JacketDark, JacketDark);
            B(b, 0f, 36f, 3.65f, 4f, 13f, 0.6f, VoxelTile.Cloth, Shirt);
            B(b, -4.5f, 36f, 3.8f, 5f, 13f, 0.8f, VoxelTile.Jacket, Jacket);
            B(b, 4.5f, 36f, 3.8f, 5f, 13f, 0.8f, VoxelTile.Jacket, Jacket);
            B(b, 0f, 36f, 4.25f, 0.8f, 13f, 0.5f, VoxelTile.Metal, Metal);
            for (int y = 31; y <= 42; y += 2)
                B(b, 0f, y, 4.55f, 1.2f, 0.45f, 0.35f, VoxelTile.Metal, Brass);
            // High collar, layered shoulder pads and front pockets.
            B(b, -3f, 43.5f, 1.5f, 4f, 3f, 4f, VoxelTile.JacketDark, JacketDark);
            B(b, 3f, 43.5f, 1.5f, 4f, 3f, 4f, VoxelTile.JacketDark, JacketDark);
            B(b, 0f, 43.5f, -2.5f, 8f, 3f, 2f, VoxelTile.JacketDark, JacketDark);
            B(b, -8.5f, 41f, 0f, 5f, 4f, 7f, VoxelTile.JacketDark, JacketDark);
            B(b, 8.5f, 41f, 0f, 5f, 4f, 7f, VoxelTile.JacketDark, JacketDark);
            B(b, -9f, 42.5f, 0f, 4f, 2f, 6f, VoxelTile.Jacket, JacketLight);
            B(b, 9f, 42.5f, 0f, 4f, 2f, 6f, VoxelTile.Jacket, JacketLight);
            B(b, -4f, 33f, 4.3f, 3.5f, 3f, 0.5f, VoxelTile.JacketDark, JacketDark);
            B(b, 4f, 33f, 4.3f, 3.5f, 3f, 0.5f, VoxelTile.JacketDark, JacketDark);
            B(b, -4f, 34.5f, 4.6f, 3.8f, 0.5f, 0.3f, VoxelTile.Jacket, JacketLight);
            B(b, 4f, 34.5f, 4.6f, 3.8f, 0.5f, 0.3f, VoxelTile.Jacket, JacketLight);
            for (int y = 31; y <= 41; y += 2)
            {
                B(b, -6.5f, y, 4.0f, 0.35f, 0.5f, 0.3f, VoxelTile.Cloth, JacketLight);
                B(b, 6.5f, y, 4.0f, 0.35f, 0.5f, 0.3f, VoxelTile.Cloth, JacketLight);
            }
        }

        static void BuildArms(VoxelMeshBuilder b)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 9f;
                B(b, x, 37f, 0f, 4f, 12f, 4f, VoxelTile.Jacket, Jacket);
                B(b, x + side * 2.1f, 37f, 0f, 1f, 10f, 4f, VoxelTile.JacketDark, JacketDark);
                B(b, x, 31f, 0f, 4.5f, 2f, 4.5f, VoxelTile.JacketDark, JacketDark);
                B(b, side * 9.7f, 27f, 0.5f, 3.5f, 8f, 3.5f, VoxelTile.Jacket, Jacket);
                B(b, side * 9.7f, 23.5f, 0.5f, 4f, 1.5f, 4f, VoxelTile.JacketDark, JacketDark);
                B(b, side * 10f, 21.5f, 1f, 4f, 3f, 4f, VoxelTile.Skin, Skin);
                // Separate finger voxels and a thumb keep the hands readable
                // at inventory zoom without adding any draw calls.
                for (int finger = -1; finger <= 1; finger++)
                    B(b, side * 10f + finger * 1.1f, 19.3f, 2.2f, 0.8f, 1.2f, 1.2f, VoxelTile.Skin, SkinLight);
                B(b, side * 11.8f, 21.2f, 1.8f, 1f, 1.8f, 1.4f, VoxelTile.Skin, SkinShadow);
                B(b, side * 9.7f, 27f, 2.35f, 2.5f, 2f, 0.35f, VoxelTile.JacketDark, JacketDark);
                B(b, side * 9.7f, 23.5f, 2.55f, 3.2f, 0.4f, 0.25f, VoxelTile.Cloth, JacketLight);
            }
        }

        static void BuildHead(VoxelMeshBuilder b, bool headArmor)
        {
            B(b, 0f, 44.5f, 0f, 5f, 3f, 5f, VoxelTile.Skin, SkinShadow);
            B(b, 0f, 50f, 0f, 9f, 8f, 8f, VoxelTile.Skin, Skin);
            B(b, 0f, 47f, 1f, 7f, 2f, 7f, VoxelTile.Skin, SkinShadow);
            B(b, 0f, 46.5f, 3.8f, 6f, 1f, 1f, VoxelTile.Skin, Skin);
            // Ears and their small inner planes are separate voxel layers.
            B(b, -4.7f, 50f, 0f, 1f, 3f, 2f, VoxelTile.Skin, SkinShadow);
            B(b, 4.7f, 50f, 0f, 1f, 3f, 2f, VoxelTile.Skin, SkinShadow);
            B(b, -5.1f, 50f, 0.4f, 0.35f, 1.4f, 1f, VoxelTile.SkinLight, SkinLight);
            B(b, 5.1f, 50f, 0.4f, 0.35f, 1.4f, 1f, VoxelTile.SkinLight, SkinLight);
            // Angular cheek planes, small eyes, brows, nose and a restrained
            // mouth give the face an adult survivor expression.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 2f;
                B(b, x, 51f, 4.25f, 2.4f, 1.8f, 0.4f, VoxelTile.Skin, SkinShadow);
                B(b, x, 51f, 4.48f, 1.2f, 0.55f, 0.25f, VoxelTile.Cloth, EyeWhite);
                B(b, x, 51f, 4.65f, 0.55f, 0.65f, 0.2f, VoxelTile.Hair, Iris);
                B(b, x - side * 0.15f, 51.15f, 4.78f, 0.2f, 0.25f, 0.15f, VoxelTile.SkinLight, SkinLight);
                B(b, x, 52.8f, 4.35f, 2.8f, 0.7f, 0.5f, VoxelTile.Hair, Hair);
                B(b, side * 3.5f, 48.5f, 4.1f, 2f, 2f, 0.4f, VoxelTile.SkinLight, SkinLight);
            }
            B(b, 0f, 50f, 4.5f, 1.4f, 3f, 1.2f, VoxelTile.SkinLight, SkinLight);
            B(b, 0f, 49f, 5.2f, 1.8f, 1.2f, 1.2f, VoxelTile.Skin, SkinShadow);
            B(b, -0.45f, 48.7f, 5.8f, 0.35f, 0.3f, 0.2f, VoxelTile.Skin, SkinShadow);
            B(b, 0.45f, 48.7f, 5.8f, 0.35f, 0.3f, 0.2f, VoxelTile.Skin, SkinShadow);
            B(b, 0f, 47.5f, 4.65f, 3f, 0.6f, 0.4f, VoxelTile.Cloth, Mouth);
            B(b, 0f, 47.1f, 4.75f, 2.4f, 0.4f, 0.3f, VoxelTile.SkinLight, SkinLight);
            // Short stubble and a small scar add identity without a full beard.
            B(b, -3.5f, 47f, 4.2f, 1f, 2f, 0.5f, VoxelTile.Hair, Hair);
            B(b, 3.5f, 47f, 4.2f, 1f, 2f, 0.5f, VoxelTile.Hair, HairAsh);
            B(b, 0f, 46.5f, 4.2f, 4f, 1f, 0.5f, VoxelTile.Hair, HairAsh);
            B(b, -3.8f, 50f, 4.4f, 0.35f, 2f, 0.3f, VoxelTile.SkinLight, SkinLight);
            B(b, -5.4f, 49f, 1f, 0.5f, 0.5f, 0.5f, VoxelTile.Metal, Brass);
            if (!headArmor)
            {
                B(b, 0f, 55f, -0.5f, 10f, 2f, 9f, VoxelTile.Hair, Hair);
                B(b, 0f, 51f, -4.2f, 9f, 7f, 2f, VoxelTile.Hair, Hair);
                B(b, -4.7f, 51f, -0.5f, 1.5f, 6f, 7f, VoxelTile.Hair, Hair);
                B(b, 4.7f, 52f, -1f, 1f, 4f, 6f, VoxelTile.HairLight, HairAsh);
                // Asymmetric fringe and individual strands are deliberately
                // unlike the stock Steve/Alex hair silhouettes.
                B(b, -3.5f, 53.5f, 4.3f, 4f, 2f, 1f, VoxelTile.Hair, Hair);
                B(b, -1f, 54f, 4.8f, 3f, 1.5f, 0.8f, VoxelTile.HairLight, HairLight);
                B(b, 2.5f, 53.5f, 4.5f, 2f, 2f, 0.8f, VoxelTile.Hair, HairAsh);
                for (int i = 0; i < 7; i++)
                {
                    float x = -4.5f + i * 1.5f;
                    float y = 56.2f + (i % 3) * 0.35f;
                    B(b, x, y, -0.5f + (i % 2) * 0.8f, 0.8f, 1.2f, 2.2f,
                        i % 2 == 0 ? VoxelTile.HairLight : VoxelTile.Hair, i % 2 == 0 ? HairLight : Hair);
                }
            }
            // A muted scarf is a separate layered accessory at the neck.
            B(b, 0f, 44f, 3f, 6f, 2f, 1f, VoxelTile.Cloth, Scarf);
            B(b, 3f, 39f, 4.8f, 2f, 5f, 0.6f, VoxelTile.Cloth, Scarf);
            B(b, 3f, 36.8f, 5.1f, 2.2f, 0.5f, 0.3f, VoxelTile.Cloth, LeatherLight);
        }

        static void BuildBackpack(VoxelMeshBuilder b)
        {
            B(b, 0f, 37f, -5.2f, 10f, 13f, 3f, VoxelTile.Canvas, Canvas);
            B(b, 0f, 37f, -7f, 8f, 11f, 1f, VoxelTile.Canvas, CanvasDark);
            B(b, 0f, 44f, -5.5f, 12f, 3f, 3f, VoxelTile.Cloth, CanvasLight);
            B(b, -5.5f, 44f, -5.5f, 1f, 3f, 3f, VoxelTile.Leather, LeatherDark);
            B(b, 5.5f, 44f, -5.5f, 1f, 3f, 3f, VoxelTile.Leather, LeatherDark);
            for (int side = -1; side <= 1; side += 2)
            {
                B(b, side * 4f, 37f, -3.8f, 1.5f, 10f, 1f, VoxelTile.Leather, LeatherDark);
                B(b, side * 4f, 36f, 3.9f, 1.2f, 12f, 0.6f, VoxelTile.Leather, LeatherDark);
                B(b, side * 4f, 31f, 4.25f, 1.5f, 1f, 0.4f, VoxelTile.Metal, Brass);
            }
            // Diagonal chest strap and buckle are separate voxel layers.
            for (int i = 0; i < 6; i++)
                B(b, -5f + i * 2f, 40f - i * 2f, 4.8f, 1.4f, 2f, 0.5f, VoxelTile.Leather, LeatherDark);
            B(b, 0f, 34f, 5.1f, 2f, 2f, 0.5f, VoxelTile.Metal, Brass);
            // Small belt knife: handle, guard and blade are intentionally
            // asymmetric accessories rather than part of the body mesh.
            B(b, 7f, 27f, -1f, 1f, 7f, 1f, VoxelTile.Leather, LeatherLight);
            B(b, 7f, 31f, -1f, 3f, 1f, 1f, VoxelTile.Metal, Metal);
            B(b, 7f, 33.5f, -1f, 1.5f, 3f, 0.6f, VoxelTile.Metal, Metal);
        }

        static void BuildHeadArmor(VoxelMeshBuilder b, Color armor, Color light, Color dark)
        {
            B(b, 0f, 56f, 0f, 11f, 2f, 10f, VoxelTile.Woven, armor);
            B(b, 0f, 55f, -0.5f, 9f, 2f, 8f, VoxelTile.Woven, light);
            B(b, 0f, 51f, -4.8f, 10f, 5f, 1f, VoxelTile.Woven, dark);
            B(b, -4.8f, 50.5f, 0f, 1f, 5f, 8f, VoxelTile.Woven, armor);
            B(b, 4.8f, 50.5f, 0f, 1f, 5f, 8f, VoxelTile.Woven, dark);
            B(b, 0f, 53.5f, 4.9f, 10f, 1f, 1f, VoxelTile.Woven, light);
            B(b, 0f, 57.2f, 0f, 8f, 1f, 8f, VoxelTile.Woven, light);
            for (int side = -1; side <= 1; side += 2)
            {
                B(b, side * 4.5f, 53f, 4.7f, 0.7f, 1f, 0.5f, VoxelTile.Metal, Brass);
                B(b, side * 5.5f, 48f, 0f, 0.5f, 4f, 6f, VoxelTile.Leather, LeatherDark);
            }
        }

        static void BuildChestArmor(VoxelMeshBuilder b, Color armor, Color light, Color dark)
        {
            B(b, 0f, 37f, 0f, 16f, 10f, 8f, VoxelTile.Woven, armor);
            B(b, 0f, 37f, 4.2f, 14f, 9f, 0.8f, VoxelTile.Woven, light);
            B(b, 0f, 37f, -4.2f, 14f, 9f, 0.8f, VoxelTile.Woven, dark);
            B(b, -9f, 37f, 0f, 4.5f, 10f, 4.5f, VoxelTile.Woven, armor);
            B(b, 9f, 37f, 0f, 4.5f, 10f, 4.5f, VoxelTile.Woven, dark);
            B(b, 0f, 30f, 3.9f, 14f, 2f, 1f, VoxelTile.Leather, dark);
            B(b, 0f, 37f, 4.7f, 1f, 9f, 0.5f, VoxelTile.Leather, dark);
            for (int y = 33; y <= 41; y += 2)
                B(b, 0f, y, 5f, 1.2f, 0.5f, 0.4f, VoxelTile.Metal, Brass);
            B(b, -5f, 36f, 4.5f, 3f, 3f, 0.5f, VoxelTile.Woven, dark);
            B(b, 5f, 36f, 4.5f, 3f, 3f, 0.5f, VoxelTile.Woven, dark);
            B(b, -5f, 37.5f, 4.8f, 3.2f, 0.5f, 0.3f, VoxelTile.Leather, light);
            B(b, 5f, 37.5f, 4.8f, 3.2f, 0.5f, 0.3f, VoxelTile.Leather, light);
        }

        static void BuildLegArmor(VoxelMeshBuilder b, Color armor, Color light, Color dark)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 3.1f;
                B(b, x, 18f, 0f, 5.5f, 18f, 5.5f, VoxelTile.Woven, armor);
                B(b, x, 8.5f, 0f, 5f, 7f, 5f, VoxelTile.Woven, dark);
                B(b, x, 14f, 3.2f, 4.5f, 3f, 1f, VoxelTile.Woven, light);
                B(b, x, 20.5f, 3.0f, 4.5f, 1f, 0.5f, VoxelTile.Leather, dark);
                B(b, x - 2.9f, 14f, 0.5f, 0.5f, 1f, 5.5f, VoxelTile.Leather, dark);
                B(b, x + 2.9f, 14f, 0.5f, 0.5f, 1f, 5.5f, VoxelTile.Leather, dark);
            }
        }

        static void BuildFeetArmor(VoxelMeshBuilder b, Color armor, Color light, Color dark)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 3.1f;
                B(b, x, 3f, 0.5f, 5.5f, 4.5f, 6.5f, VoxelTile.Woven, armor);
                B(b, x, 2.2f, 3.8f, 5.5f, 2.5f, 3f, VoxelTile.Woven, light);
                B(b, x, 0.8f, 1f, 6f, 1.6f, 8f, VoxelTile.Sole, Sole);
                B(b, x, 3f, -2.5f, 5.5f, 4f, 2f, VoxelTile.Woven, dark);
                for (int i = 0; i < 3; i++)
                {
                    float z = 0.2f + i * 1.25f;
                    B(b, x, 5.3f, z, 4.5f, 0.5f, 0.4f, VoxelTile.Leather, dark);
                    B(b, x - 1.9f, 5.3f, z, 0.5f, 0.7f, 0.5f, VoxelTile.Metal, Brass);
                    B(b, x + 1.9f, 5.3f, z, 0.5f, 0.7f, 0.5f, VoxelTile.Metal, Brass);
                }
            }
        }

        static void B(VoxelMeshBuilder b, float x, float y, float z,
            float sx, float sy, float sz, VoxelTile tile, Color color)
        {
            b.Box(x, y, z, sx, sy, sz, tile, color);
        }

        static Vector3 HeadPivot()
        {
            return new Vector3(0f, 46f * VoxelMeshBuilder.VoxelSize, 0f);
        }

        static Color Shade(Color color, float factor)
        {
            return new Color(Mathf.Clamp01(color.r * factor), Mathf.Clamp01(color.g * factor),
                Mathf.Clamp01(color.b * factor), color.a);
        }

        static float Hash01(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h & 0xFFFFFFu) / 16777215f;
            }
        }
    }

    internal sealed class VoxelMeshBuilder
    {
        public const float VoxelSize = 0.045f;
        const float Voxel = VoxelSize;
        const int AtlasSize = 256;
        const int TileSize = 64;
        const int TilesPerRow = 4;
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uvs = new List<Vector2>();
        readonly List<Color> _colors = new List<Color>();
        readonly List<int> _triangles = new List<int>();

        public int BoxCount { get; private set; }

        public void Box(float x, float y, float z, float sx, float sy, float sz,
            InventoryVoxelModelFactory.VoxelTile tile, Color color)
        {
            Vector3 center = new Vector3(x, y, z) * Voxel;
            Vector3 half = new Vector3(sx, sy, sz) * Voxel * 0.5f;
            float variation = 1f + Mathf.Sin(x * 12.9898f + y * 78.233f + z * 37.719f) * 0.025f;
            color = new Color(Mathf.Clamp01(color.r * variation), Mathf.Clamp01(color.g * variation),
                Mathf.Clamp01(color.b * variation), color.a);
            // p0, p1=+u, p2=+v, p3=+u+v. These axes match the project's
            // terrain mesher: cross(u,v) is the outward face normal.
            AddFace(center, half, Vector3.back, Vector3.up, half.z, half.y, Vector3.right, tile, color);
            AddFace(center, half, Vector3.forward, Vector3.up, half.z, half.y, Vector3.left, tile, color);
            AddFace(center, half, Vector3.forward, Vector3.right, half.z, half.x, Vector3.up, tile, color);
            AddFace(center, half, Vector3.right, Vector3.forward, half.x, half.z, Vector3.down, tile, color);
            AddFace(center, half, Vector3.right, Vector3.up, half.x, half.y, Vector3.forward, tile, color);
            AddFace(center, half, Vector3.left, Vector3.up, half.x, half.y, Vector3.back, tile, color);
            BoxCount++;
        }

        void AddFace(Vector3 center, Vector3 half, Vector3 u, Vector3 v,
            float halfU, float halfV, Vector3 normal,
            InventoryVoxelModelFactory.VoxelTile tile, Color color)
        {
            float halfNormal = Mathf.Abs(normal.x) * half.x +
                Mathf.Abs(normal.y) * half.y + Mathf.Abs(normal.z) * half.z;
            Vector3 faceCenter = center + normal * halfNormal;
            Vector3 p0 = faceCenter - u * halfU - v * halfV;
            Vector3 p1 = faceCenter + u * halfU - v * halfV;
            Vector3 p2 = faceCenter - u * halfU + v * halfV;
            Vector3 p3 = faceCenter + u * halfU + v * halfV;
            int index = _vertices.Count;
            _vertices.Add(p0); _vertices.Add(p1); _vertices.Add(p2); _vertices.Add(p3);
            _normals.Add(normal); _normals.Add(normal); _normals.Add(normal); _normals.Add(normal);
            _uvs.Add(TileUV(tile, 0f, 0f)); _uvs.Add(TileUV(tile, 1f, 0f));
            _uvs.Add(TileUV(tile, 0f, 1f)); _uvs.Add(TileUV(tile, 1f, 1f));
            _colors.Add(color); _colors.Add(color); _colors.Add(color); _colors.Add(color);
            _triangles.Add(index); _triangles.Add(index + 1); _triangles.Add(index + 3);
            _triangles.Add(index); _triangles.Add(index + 3); _triangles.Add(index + 2);
        }

        static Vector2 TileUV(InventoryVoxelModelFactory.VoxelTile tile, float u, float v)
        {
            int index = (int)tile;
            int tileX = index % TilesPerRow;
            int tileY = index / TilesPerRow;
            const float margin = 2f;
            float span = (TileSize - margin * 2f) / AtlasSize;
            return new Vector2((tileX * TileSize + margin) / AtlasSize + u * span,
                (tileY * TileSize + margin) / AtlasSize + v * span);
        }

        public void AppendScaled(VoxelMeshBuilder other, Vector3 pivot, float scale)
        {
            if (other == null || other == this) return;
            int offset = _vertices.Count;
            for (int i = 0; i < other._vertices.Count; i++)
                _vertices.Add(pivot + (other._vertices[i] - pivot) * scale);
            _normals.AddRange(other._normals);
            _uvs.AddRange(other._uvs);
            _colors.AddRange(other._colors);
            for (int i = 0; i < other._triangles.Count; i++)
                _triangles.Add(other._triangles[i] + offset);
            BoxCount += other.BoxCount;
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
