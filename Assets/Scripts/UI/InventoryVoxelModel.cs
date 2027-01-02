using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LestingCraft
{
    // Inventory hero geometry. Every visible detail is an axis-aligned voxel
    // box in one merged mesh. Primary volumes meet at explicit joins; surface
    // details omit their hidden face so overlapping internal geometry cannot
    // produce z-fighting or dark seams.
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
            bool headArmor = TryGetArmor(equipment, 0, EquipmentSlot.Head, out ItemDef headDef);
            bool chestArmor = TryGetArmor(equipment, 1, EquipmentSlot.Chest, out ItemDef chestDef);
            bool legsArmor = TryGetArmor(equipment, 2, EquipmentSlot.Legs, out ItemDef legsDef);
            bool feetArmor = TryGetArmor(equipment, 3, EquipmentSlot.Feet, out ItemDef feetDef);
            armorCount = (headArmor ? 1 : 0) + (chestArmor ? 1 : 0) +
                (legsArmor ? 1 : 0) + (feetArmor ? 1 : 0);

            // Equipment selects the outer material of the actual body volumes.
            // There is no second, intersecting armor mesh underneath the cloth.
            BuildLegs(builder, legsArmor, legsDef.color, feetArmor, feetDef.color);
            BuildTorso(builder, chestArmor, chestDef.color);
            BuildArms(builder, chestArmor, chestDef.color);

            // The head remains a separate assembly only so the established
            // 0.75 head scale and neck pivot are preserved exactly.
            var headGeometry = new VoxelMeshBuilder();
            BuildHead(headGeometry, headArmor, headDef.color);
            builder.AppendScaled(headGeometry, HeadPivot(), 0.75f);
            BuildBackpack(builder);
            boxCount = builder.BoxCount;
            return builder.Build("LC_InventoryHeroMesh");
        }

        public static Mesh BuildPlatform(out int boxCount)
        {
            var builder = new VoxelMeshBuilder();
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

        static void BuildLegs(VoxelMeshBuilder b, bool legsArmor, Color legArmor,
            bool feetArmor, Color feetArmorColor)
        {
            VoxelTile legTile = legsArmor ? VoxelTile.Woven : VoxelTile.Pants;
            Color legBase = legsArmor ? legArmor : Pants;
            Color legLight = legsArmor ? Shade(legArmor, 1.16f) : PantsLight;
            Color legDark = legsArmor ? Shade(legArmor, 0.62f) : PantsDark;

            // Pelvis and belt meet the torso and legs without overlapping
            // volumes. The pelvis bottom remains visible between the legs.
            B(b, 0f, 26.25f, 0f, 12f, 4.5f, 6f, legTile, legDark);
            B(b, 0f, 29.5f, 0f, 13f, 2f, 6.5f, VoxelTile.Leather, LeatherDark,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);
            FrontDetail(b, 0f, 29.5f, 3.25f, 2.2f, 2f, 0.3f, VoxelTile.Metal, Brass);
            FrontDetail(b, 0f, 29.5f, 3.55f, 1.1f, 1.1f, 0.15f, VoxelTile.Cloth, LeatherDark);

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 3.1f;
                // Each join emits only one of the two touching faces. This
                // keeps the outer rim while removing internal coincident faces.
                B(b, x, 19.5f, 0f, 5.2f, 9f, 5.2f, legTile, legBase,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Top &
                    ~VoxelMeshBuilder.FaceMask.Bottom);
                B(b, x, 13.25f, 0f, 5.4f, 3.5f, 5.4f, legTile, legLight,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);
                B(b, x, 8.75f, 0f, 4.8f, 5.5f, 4.8f, legTile, legBase,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);
                B(b, x, 5.5f, 0f, 5.1f, 1f, 5.1f, legTile, legDark,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);

                // Cargo pocket and flap are attached to the outer leg, not
                // buried inside it. Armor replaces the cloth cargo pocket.
                if (!legsArmor)
                {
                    SideDetail(b, side > 0, side * 5.7f, 18f, 0.8f,
                        3.5f, 3f, 0.6f, VoxelTile.PantsDark, PantsDark);
                    SideDetail(b, side > 0, side * 5.7f, 20.1f, 0.8f,
                        0.5f, 3.2f, 0.7f, VoxelTile.Pants, PantsLight);
                }

                // A restrained knee pad with a symmetric inset and rivets.
                // Armor uses the armor palette instead of dark leather patches.
                VoxelTile kneeTile = legsArmor ? VoxelTile.Woven : VoxelTile.Leather;
                Color kneeBase = legsArmor ? Shade(legArmor, 0.72f) : Leather;
                Color kneeLight = legsArmor ? Shade(legArmor, 1.12f) : LeatherLight;
                Color kneeStrap = legsArmor ? Shade(legArmor, 0.55f) : LeatherDark;
                FrontDetail(b, x, 13.25f, 2.7f, 4.2f, 2.4f, 0.5f, kneeTile, kneeBase);
                FrontDetail(b, x, 13.25f, 3.2f, 3.2f, 1.2f, 0.2f, kneeTile, kneeLight);
                FrontDetail(b, x, 14.75f, 2.7f, 5.4f, 0.4f, 0.3f, kneeTile, kneeStrap);
                for (int rivet = -1; rivet <= 1; rivet += 2)
                    FrontDetail(b, x + rivet * 1.35f, 13.25f, 3.4f,
                        0.35f, 0.35f, 0.15f, VoxelTile.Metal, Brass);

                // Front hip pouches are broad, attached pockets rather than
                // thin side tabs. Their flaps and buttons are symmetric.
                FrontDetail(b, side * 4f, 26.5f, 3f, 3f, 3f, 0.6f,
                    VoxelTile.Canvas, Canvas);
                FrontDetail(b, side * 4f, 27.75f, 3.6f, 3.2f, 1f, 0.3f,
                    VoxelTile.Leather, LeatherLight);
                FrontDetail(b, side * 4f, 27.8f, 3.9f, 0.5f, 0.5f, 0.1f,
                    VoxelTile.Metal, Brass);

                BuildBoot(b, x, feetArmor, feetArmorColor);
            }
        }

        static void BuildBoot(VoxelMeshBuilder b, float x, bool armored, Color armor)
        {
            VoxelTile upperTile = armored ? VoxelTile.Woven : VoxelTile.Leather;
            Color upper = armored ? armor : Leather;
            Color upperLight = armored ? Shade(armor, 1.16f) : LeatherLight;
            Color upperDark = armored ? Shade(armor, 0.62f) : LeatherDark;

            // Sole, upper, toe and heel meet at explicit planes. Hidden join
            // faces are omitted, while the sole rim and boot top remain visible.
            B(b, x, 0.5f, 1f, 5.5f, 1f, 8f, VoxelTile.Sole, Sole);
            B(b, x, 3f, 0.5f, 5f, 4f, 6f, upperTile, upper,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);
            B(b, x, 2.25f, 4.25f, 5f, 2.5f, 1.5f, upperTile, upperLight,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom &
                ~VoxelMeshBuilder.FaceMask.Back);
            B(b, x, 3f, -2.75f, 5f, 4f, 0.5f, upperTile, upperDark,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom &
                ~VoxelMeshBuilder.FaceMask.Front);
            // The toe cap is left clean; a large dark front inset read as a
            // hole rather than as part of the boot.

            // Laces and eyelets sit on the exposed front part of the boot top,
            // clear of the ankle volume and the toe cap.
            for (int i = 0; i < 3; i++)
            {
                float z = 2.75f + i * 0.3f;
                TopDetail(b, x, 5f, z, 3.2f, 0.18f, 0.1f, VoxelTile.Cloth, LeatherLight);
                TopDetail(b, x - 1.9f, 5f, z, 0.3f, 0.35f, 0.2f, VoxelTile.Metal, Metal);
                TopDetail(b, x + 1.9f, 5f, z, 0.3f, 0.35f, 0.2f, VoxelTile.Metal, Metal);
            }
        }

        static void BuildTorso(VoxelMeshBuilder b, bool chestArmor, Color armor)
        {
            VoxelTile clothTile = chestArmor ? VoxelTile.Woven : VoxelTile.Jacket;
            Color cloth = chestArmor ? armor : Jacket;
            Color clothLight = chestArmor ? Shade(armor, 1.16f) : JacketLight;
            Color clothDark = chestArmor ? Shade(armor, 0.62f) : JacketDark;

            // Three stacked torso volumes form the original tapered silhouette
            // without the old overlapping chest/shoulder cubes.
            B(b, 0f, 32f, 0f, 12f, 3f, 6f, clothTile, clothDark,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);
            B(b, 0f, 37.5f, 0f, 16f, 8f, 7f, clothTile, cloth,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);
            B(b, 0f, 42.25f, 0f, 16f, 1.5f, 7f, clothTile, clothLight,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);

            // Front shirt and jacket panels are separate surface layers with
            // small symmetric gaps, not intersecting full-body boxes.
            B(b, 0f, 32f, 3.1f, 3.6f, 3f, 0.2f, VoxelTile.Cloth, Shirt,
                VoxelMeshBuilder.FaceMask.Right | VoxelMeshBuilder.FaceMask.Left |
                VoxelMeshBuilder.FaceMask.Top | VoxelMeshBuilder.FaceMask.Front);
            FrontDetail(b, 0f, 37.5f, 3.5f, 3.6f, 8f, 0.2f, VoxelTile.Cloth, Shirt);
            FrontDetail(b, 0f, 42.25f, 3.5f, 3.6f, 1.5f, 0.2f, VoxelTile.Cloth, Shirt);
            for (int side = -1; side <= 1; side += 2)
            {
                B(b, side * 4.1f, 32f, 3.15f, 3.8f, 3f, 0.3f, clothTile, cloth,
                    VoxelMeshBuilder.FaceMask.Right | VoxelMeshBuilder.FaceMask.Left |
                    VoxelMeshBuilder.FaceMask.Top | VoxelMeshBuilder.FaceMask.Front);
                FrontDetail(b, side * 5f, 37.5f, 3.5f, 5.8f, 8f, 0.5f, clothTile, cloth);
                FrontDetail(b, side * 5f, 42.25f, 3.5f, 5.8f, 1.5f, 0.5f, clothTile, cloth);
            }

            // Central zipper and its fasteners follow the three front planes.
            B(b, 0f, 32f, 3.275f, 0.8f, 3f, 0.15f, VoxelTile.Metal, Metal,
                VoxelMeshBuilder.FaceMask.Right | VoxelMeshBuilder.FaceMask.Left |
                VoxelMeshBuilder.FaceMask.Top | VoxelMeshBuilder.FaceMask.Front);
            FrontDetail(b, 0f, 37.5f, 3.7f, 0.8f, 8f, 0.15f, VoxelTile.Metal, Metal);
            FrontDetail(b, 0f, 42.25f, 3.7f, 0.8f, 1.5f, 0.15f, VoxelTile.Metal, Metal);
            FrontDetail(b, 0f, 31.5f, 3.35f, 1.2f, 0.45f, 0.15f, VoxelTile.Metal, Brass);
            for (int y = 34; y <= 40; y += 2)
                FrontDetail(b, 0f, y, 3.85f, 1.2f, 0.45f, 0.15f, VoxelTile.Metal, Brass);
            FrontDetail(b, 0f, 42.25f, 3.85f, 1.2f, 0.45f, 0.15f, VoxelTile.Metal, Brass);

            for (int side = -1; side <= 1; side += 2)
            {
                float pocketX = side * 4.5f;
                // Pocket and flap share a clean seam; their internal horizontal
                // faces are omitted instead of z-fighting.
                B(b, pocketX, 35f, 4.15f, 3.5f, 3f, 0.3f, clothTile, cloth,
                    VoxelMeshBuilder.FaceMask.Right | VoxelMeshBuilder.FaceMask.Left |
                    VoxelMeshBuilder.FaceMask.Bottom | VoxelMeshBuilder.FaceMask.Front);
                B(b, pocketX, 36.75f, 4.15f, 3.8f, 0.5f, 0.3f, clothTile, clothLight,
                    VoxelMeshBuilder.FaceMask.Right | VoxelMeshBuilder.FaceMask.Left |
                    VoxelMeshBuilder.FaceMask.Top | VoxelMeshBuilder.FaceMask.Front);
                FrontDetail(b, pocketX, 36.75f, 4.3f, 0.6f, 0.6f, 0.15f, VoxelTile.Metal, Brass);

                // Outer jacket strap and buckle are symmetric and clear of the
                // pockets. The random diagonal strap and floating knife are gone.
                FrontDetail(b, side * 7.2f, 38.25f, 4f, 0.8f, 9.5f, 0.25f,
                    VoxelTile.Leather, LeatherDark);
                FrontDetail(b, side * 7.2f, 34.5f, 4.25f, 1.1f, 0.8f, 0.15f,
                    VoxelTile.Metal, Brass);
            }

            // Neck and collar form a ring around a real opening. Inner collar
            // faces are omitted where they meet the neck or adjacent panels.
            B(b, 0f, 44.5f, 0f, 5f, 3f, 5f, VoxelTile.Skin, SkinShadow,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom &
                ~VoxelMeshBuilder.FaceMask.Top);
            for (int side = -1; side <= 1; side += 2)
            {
                var inner = side > 0 ? VoxelMeshBuilder.FaceMask.Left : VoxelMeshBuilder.FaceMask.Right;
                B(b, side * 3.5f, 44.5f, 0f, 2f, 3f, 5f, clothTile, clothDark,
                    VoxelMeshBuilder.FaceMask.All & ~inner &
                    ~VoxelMeshBuilder.FaceMask.Bottom & ~VoxelMeshBuilder.FaceMask.Top);
            }
            B(b, 0f, 44.5f, 3f, 9f, 3f, 1f, clothTile, clothDark,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Back &
                ~VoxelMeshBuilder.FaceMask.Bottom & ~VoxelMeshBuilder.FaceMask.Top);
            B(b, 0f, 44.5f, -3f, 9f, 3f, 1f, clothTile, clothDark,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Front &
                ~VoxelMeshBuilder.FaceMask.Bottom & ~VoxelMeshBuilder.FaceMask.Top);

            // The scarf remains a useful accessory, now attached to the collar
            // and jacket instead of floating in front of the chest.
            FrontDetail(b, 0f, 44.75f, 3.5f, 6f, 1.5f, 0.3f, VoxelTile.Cloth, Scarf);
            B(b, 3f, 43.25f, 3.75f, 2f, 0.5f, 0.5f, VoxelTile.Cloth, Scarf,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Back);
            B(b, 3f, 40.35f, 4.125f, 2f, 6.3f, 0.25f, VoxelTile.Cloth, Scarf,
                VoxelMeshBuilder.FaceMask.Right | VoxelMeshBuilder.FaceMask.Left |
                VoxelMeshBuilder.FaceMask.Top | VoxelMeshBuilder.FaceMask.Front);
            FrontDetail(b, 3f, 37.45f, 4.25f, 2.2f, 0.5f, 0.15f, VoxelTile.Leather, LeatherLight);
        }

        static void BuildArms(VoxelMeshBuilder b, bool chestArmor, Color armor)
        {
            VoxelTile upperTile = chestArmor ? VoxelTile.Woven : VoxelTile.Jacket;
            Color upper = chestArmor ? armor : Jacket;
            Color upperLight = chestArmor ? Shade(armor, 1.16f) : JacketLight;
            Color upperDark = chestArmor ? Shade(armor, 0.62f) : JacketDark;

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 10f;
                var inner = side > 0 ? VoxelMeshBuilder.FaceMask.Left : VoxelMeshBuilder.FaceMask.Right;
                // The inner sleeve face is omitted where it meets the torso.
                B(b, x, 38.25f, 0f, 4f, 9.5f, 7f, upperTile, upper,
                    VoxelMeshBuilder.FaceMask.All & ~inner & ~VoxelMeshBuilder.FaceMask.Bottom);
                B(b, x, 29.25f, 0f, 4f, 8.5f, 6f, VoxelTile.Jacket, Jacket,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);
                B(b, x, 24.5f, 0f, 4.5f, 1f, 4.5f, VoxelTile.JacketDark, JacketDark,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);
                B(b, x, 43.5f, 0f, 4.5f, 1f, 7f, upperTile, upperLight,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);

                // One symmetrical elbow patch and cuff strap replace the old
                // intersecting shoulder pads and dark random sleeve blocks.
                FrontDetail(b, x, 29.25f, 3f, 2.2f, 2.2f, 0.12f, VoxelTile.Jacket, JacketLight);
                FrontDetail(b, x, 24.5f, 2.25f, 3.2f, 0.4f, 0.15f, VoxelTile.Cloth, JacketLight);

                // Palm, fingers and thumb form a connected hand. Fingers share
                // the palm's front plane and have small, deliberate gaps.
                B(b, x, 22f, 0f, 4f, 4f, 4f, VoxelTile.Skin, Skin);
                for (int finger = -1; finger <= 1; finger++)
                {
                    float length = finger == 0 ? 1.8f : 1.5f;
                    B(b, x + finger * 1.2f, 20f - length * 0.5f, 1.4f,
                        0.9f, length, 1.2f, VoxelTile.Skin, Skin);
                }
                SideDetail(b, side < 0, side * 8f, 21.5f, 1.1f,
                    1.4f, 1.2f, 0.8f, VoxelTile.Skin, Skin);
            }
        }

        static void BuildHead(VoxelMeshBuilder b, bool headArmor, Color armor)
        {
            // A single head volume replaces the overlapping jaw/cheek cubes.
            // With a cap, hidden skin faces are removed because the cap is the
            // actual outer shell rather than another intersecting mesh.
            var headFaces = headArmor
                ? VoxelMeshBuilder.FaceMask.Front | VoxelMeshBuilder.FaceMask.Bottom
                : VoxelMeshBuilder.FaceMask.All;
            B(b, 0f, 50f, 0f, 9f, 8f, 8f, VoxelTile.Skin, Skin, headFaces);

            // Symmetric ears attach to the skin or to the cap's outer side.
            for (int side = -1; side <= 1; side += 2)
            {
                float earSurface = headArmor ? 5.5f : 4.5f;
                SideDetail(b, side > 0, side * earSurface, 49.5f, 0f,
                    2.5f, 2f, 0.6f, VoxelTile.Skin, SkinShadow);
                SideDetail(b, side > 0, side * (earSurface + 0.6f), 49.5f, 0.4f,
                    1.2f, 1f, 0.1f, VoxelTile.Skin, SkinLight);
            }

            // Unified facial features: shallow, attached relief panels with
            // identical dimensions on both sides and no random stubble/scar.
            for (int side = -1; side <= 1; side += 2)
            {
                FrontDetail(b, side * 3f, 48.5f, 4f, 1.2f, 1f, 0.06f, VoxelTile.Skin, SkinLight);
                FrontDetail(b, side * 2f, 51.2f, 4f, 2.2f, 1.4f, 0.15f, VoxelTile.Skin, SkinShadow);
                FrontDetail(b, side * 2f, 51.2f, 4.15f, 1.3f, 0.55f, 0.1f, VoxelTile.Cloth, EyeWhite);
                FrontDetail(b, side * 2f, 51.2f, 4.25f, 0.45f, 0.65f, 0.1f, VoxelTile.Hair, Iris);
                FrontDetail(b, side * 2f, 52.2f, 4f, 2.6f, 0.4f, 0.25f, VoxelTile.Hair, Hair);
            }
            // A shorter, attached nose preserves the voxel face without the
            // previous long protruding column.
            FrontDetail(b, 0f, 50.1f, 4f, 1.1f, 2.2f, 0.45f, VoxelTile.Skin, SkinLight);
            FrontDetail(b, 0f, 49.35f, 4.45f, 1.5f, 0.7f, 0.2f, VoxelTile.Skin, Skin);
            for (int side = -1; side <= 1; side += 2)
                FrontDetail(b, side * 0.4f, 49.25f, 4.65f, 0.18f, 0.18f, 0.05f,
                    VoxelTile.Skin, SkinShadow);
            FrontDetail(b, 0f, 47.5f, 4f, 2.4f, 0.35f, 0.12f, VoxelTile.Cloth, Mouth);
            FrontDetail(b, 0f, 47.15f, 4f, 2f, 0.18f, 0.08f, VoxelTile.Skin, SkinLight);
            FrontDetail(b, 0f, 46.55f, 4f, 4f, 0.4f, 0.06f, VoxelTile.Skin, SkinShadow);

            if (headArmor)
            {
                Color light = Shade(armor, 1.16f);
                Color dark = Shade(armor, 0.62f);
                // Cap shell: top, back and sides meet at explicit boundaries.
                B(b, 0f, 55f, -0.5f, 11f, 2f, 9f, VoxelTile.Woven, armor,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);
                B(b, 0f, 50f, -4.5f, 9f, 8f, 1f, VoxelTile.Woven, dark,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Front);
                for (int side = -1; side <= 1; side += 2)
                {
                    var inner = side > 0 ? VoxelMeshBuilder.FaceMask.Left : VoxelMeshBuilder.FaceMask.Right;
                    B(b, side * 5f, 50f, 0f, 1f, 8f, 8f, VoxelTile.Woven, armor,
                        VoxelMeshBuilder.FaceMask.All & ~inner);
                    SideDetail(b, side > 0, side * 5.5f, 52.5f, 0f,
                        2f, 6f, 0.2f, VoxelTile.Leather, LeatherDark);
                }
                B(b, 0f, 53.5f, 4.5f, 10f, 1f, 1f, VoxelTile.Woven, light,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Back);
                B(b, 0f, 56.5f, -0.5f, 8f, 1f, 8f, VoxelTile.Woven, light,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);
                for (int side = -1; side <= 1; side += 2)
                    FrontDetail(b, side * 4.5f, 53.5f, 5f, 0.7f, 1f, 0.2f,
                        VoxelTile.Metal, Brass);
            }
            else
            {
                // Original short dark hairstyle, rebuilt as a coherent cap and
                // side/back shell without protruding random spikes.
                B(b, 0f, 55f, -0.5f, 11f, 2f, 9f, VoxelTile.Hair, Hair,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);
                B(b, 0f, 50f, -4.5f, 9f, 8f, 1f, VoxelTile.Hair, Hair,
                    VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Front);
                for (int side = -1; side <= 1; side += 2)
                {
                    var inner = side > 0 ? VoxelMeshBuilder.FaceMask.Left : VoxelMeshBuilder.FaceMask.Right;
                    B(b, side * 5f, 52.5f, 0f, 1f, 3f, 8f, VoxelTile.Hair, Hair,
                        VoxelMeshBuilder.FaceMask.All & ~inner);
                }

                // A continuous fringe with one restrained highlight preserves
                // the original asymmetric hairstyle without stray geometry.
                FrontDetail(b, 0f, 53.25f, 4f, 9f, 1.5f, 0.35f, VoxelTile.Hair, Hair);
                FrontDetail(b, -2.5f, 53.25f, 4.35f, 4f, 1.5f, 0.15f,
                    VoxelTile.HairLight, HairLight);
            }
        }

        static void BuildBackpack(VoxelMeshBuilder b)
        {
            // The pack touches the torso back; its hidden front face is omitted.
            B(b, 0f, 38.25f, -5f, 10f, 9.5f, 3f, VoxelTile.Canvas, Canvas,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Front);
            BackDetail(b, 0f, 38f, -6.5f, 8f, 7f, 0.2f, VoxelTile.Canvas, CanvasDark);
            B(b, 0f, 43.75f, -5.25f, 9f, 1.5f, 3.5f, VoxelTile.Cloth, CanvasLight,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom &
                ~VoxelMeshBuilder.FaceMask.Front);
            for (int side = -1; side <= 1; side += 2)
            {
                BackDetail(b, side * 4f, 37.5f, -6.7f, 1f, 8f, 0.2f,
                    VoxelTile.Leather, LeatherDark);
                BackDetail(b, side * 4f, 43.75f, -7f, 1f, 1.5f, 0.3f,
                    VoxelTile.Leather, LeatherDark);
            }
        }

        static void B(VoxelMeshBuilder b, float x, float y, float z,
            float sx, float sy, float sz, VoxelTile tile, Color color,
            VoxelMeshBuilder.FaceMask faces = VoxelMeshBuilder.FaceMask.All)
        {
            // Visibility is resolved by the union mesher from complete boxes;
            // source face masks must not remove exposed rim faces.
            b.Box(x, y, z, sx, sy, sz, tile, color, VoxelMeshBuilder.FaceMask.All);
        }

        static void FrontDetail(VoxelMeshBuilder b, float x, float y, float surfaceZ,
            float sx, float sy, float depth, VoxelTile tile, Color color)
        {
            B(b, x, y, surfaceZ + depth * 0.5f, sx, sy, depth, tile, color,
                VoxelMeshBuilder.FaceMask.Right | VoxelMeshBuilder.FaceMask.Left |
                VoxelMeshBuilder.FaceMask.Top | VoxelMeshBuilder.FaceMask.Bottom |
                VoxelMeshBuilder.FaceMask.Front);
        }

        static void BackDetail(VoxelMeshBuilder b, float x, float y, float surfaceZ,
            float sx, float sy, float depth, VoxelTile tile, Color color)
        {
            B(b, x, y, surfaceZ - depth * 0.5f, sx, sy, depth, tile, color,
                VoxelMeshBuilder.FaceMask.Right | VoxelMeshBuilder.FaceMask.Left |
                VoxelMeshBuilder.FaceMask.Top | VoxelMeshBuilder.FaceMask.Bottom |
                VoxelMeshBuilder.FaceMask.Back);
        }

        static void SideDetail(VoxelMeshBuilder b, bool right, float surfaceX,
            float y, float z, float sy, float sz, float depth, VoxelTile tile, Color color)
        {
            float centerX = right ? surfaceX + depth * 0.5f : surfaceX - depth * 0.5f;
            var faces = right
                ? VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Left
                : VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Right;
            B(b, centerX, y, z, depth, sy, sz, tile, color, faces);
        }

        static void TopDetail(VoxelMeshBuilder b, float x, float surfaceY, float z,
            float sx, float sz, float height, VoxelTile tile, Color color)
        {
            B(b, x, surfaceY + height * 0.5f, z, sx, height, sz, tile, color,
                VoxelMeshBuilder.FaceMask.All & ~VoxelMeshBuilder.FaceMask.Bottom);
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
        const float Epsilon = 0.00001f;

        [System.Flags]
        public enum FaceMask : byte
        {
            None = 0,
            Right = 1,
            Left = 2,
            Top = 4,
            Bottom = 8,
            Front = 16,
            Back = 32,
            All = 63
        }

        struct BoxData
        {
            public Vector3 Min;
            public Vector3 Max;
            public InventoryVoxelModelFactory.VoxelTile Tile;
            public Color Color;
            public FaceMask Faces;
        }

        struct Rect2
        {
            public float MinU;
            public float MaxU;
            public float MinV;
            public float MaxV;

            public Rect2(float minU, float maxU, float minV, float maxV)
            {
                MinU = minU; MaxU = maxU; MinV = minV; MaxV = maxV;
            }
        }

        readonly List<BoxData> _boxes = new List<BoxData>();
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uvs = new List<Vector2>();
        readonly List<Color> _colors = new List<Color>();
        readonly List<int> _triangles = new List<int>();

        public int BoxCount { get; private set; }

        public void Box(float x, float y, float z, float sx, float sy, float sz,
            InventoryVoxelModelFactory.VoxelTile tile, Color color,
            FaceMask faces = FaceMask.All)
        {
            Vector3 center = new Vector3(x, y, z) * Voxel;
            Vector3 half = new Vector3(sx, sy, sz) * Voxel * 0.5f;
            float variation = 1f + Mathf.Sin(x * 12.9898f + y * 78.233f + z * 37.719f) * 0.025f;
            color = new Color(Mathf.Clamp01(color.r * variation), Mathf.Clamp01(color.g * variation),
                Mathf.Clamp01(color.b * variation), color.a);
            _boxes.Add(new BoxData
            {
                Min = center - half,
                Max = center + half,
                Tile = tile,
                Color = color,
                Faces = faces
            });
            BoxCount++;
        }

        public void AppendScaled(VoxelMeshBuilder other, Vector3 pivot, float scale)
        {
            if (other == null || other == this) return;
            for (int i = 0; i < other._boxes.Count; i++)
            {
                BoxData source = other._boxes[i];
                Vector3 center = (source.Min + source.Max) * 0.5f;
                Vector3 half = (source.Max - source.Min) * 0.5f;
                center = pivot + (center - pivot) * scale;
                half *= scale;
                _boxes.Add(new BoxData
                {
                    Min = center - half,
                    Max = center + half,
                    Tile = source.Tile,
                    Color = source.Color,
                    Faces = source.Faces
                });
            }
            BoxCount += other.BoxCount;
        }

        public Mesh Build(string name)
        {
            _vertices.Clear();
            _normals.Clear();
            _uvs.Clear();
            _colors.Clear();
            _triangles.Clear();
            for (int i = 0; i < _boxes.Count; i++) EmitBox(_boxes[i], i);
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        void EmitBox(BoxData box, int boxIndex)
        {
            // These frames intentionally match the project's terrain mesher:
            // cross(u,v) is the outward normal and the triangle winding is
            // identical to the previously validated inventory mesh.
            EmitFace(box, boxIndex, Vector3.right, Vector3.back, Vector3.up, FaceMask.Right);
            EmitFace(box, boxIndex, Vector3.left, Vector3.forward, Vector3.up, FaceMask.Left);
            EmitFace(box, boxIndex, Vector3.up, Vector3.forward, Vector3.right, FaceMask.Top);
            EmitFace(box, boxIndex, Vector3.down, Vector3.right, Vector3.forward, FaceMask.Bottom);
            EmitFace(box, boxIndex, Vector3.forward, Vector3.right, Vector3.up, FaceMask.Front);
            EmitFace(box, boxIndex, Vector3.back, Vector3.left, Vector3.up, FaceMask.Back);
        }

        void EmitFace(BoxData box, int boxIndex, Vector3 normal, Vector3 u, Vector3 v, FaceMask mask)
        {
            if ((box.Faces & mask) == 0) return;
            int axis = normal.x != 0f ? 0 : normal.y != 0f ? 1 : 2;
            Vector3 half = (box.Max - box.Min) * 0.5f;
            Vector3 center = (box.Min + box.Max) * 0.5f;
            float plane = AxisValue(box.Min, box.Max, axis, normal);
            float direction = axis == 0 ? normal.x : axis == 1 ? normal.y : normal.z;
            float halfNormal = Mathf.Abs(normal.x) * half.x +
                Mathf.Abs(normal.y) * half.y + Mathf.Abs(normal.z) * half.z;
            Vector3 faceCenter = center + normal * halfNormal;

            Projection(box.Min, box.Max, u, out float fullMinU, out float fullMaxU);
            Projection(box.Min, box.Max, v, out float fullMinV, out float fullMaxV);
            var rectangles = new List<Rect2>
            {
                new Rect2(fullMinU, fullMaxU, fullMinV, fullMaxV)
            };

            // Only a box with volume on the exterior side can cover this
            // face. Coplanar overlaps are resolved deterministically in favor
            // of the later detail, preventing both z-fighting and erased rims.
            for (int i = 0; i < _boxes.Count && rectangles.Count > 0; i++)
            {
                if (i == boxIndex) continue;
                BoxData other = _boxes[i];
                if (!CoversFace(other, axis, plane, direction, boxIndex, i)) continue;
                Projection(other.Min, other.Max, u, out float minU, out float maxU);
                Projection(other.Min, other.Max, v, out float minV, out float maxV);
                rectangles = Subtract(rectangles, new Rect2(minU, maxU, minV, maxV));
            }

            float sizeU = fullMaxU - fullMinU;
            float sizeV = fullMaxV - fullMinV;
            if (sizeU <= Epsilon || sizeV <= Epsilon) return;
            float fullCenterU = (fullMinU + fullMaxU) * 0.5f;
            float fullCenterV = (fullMinV + fullMaxV) * 0.5f;
            for (int i = 0; i < rectangles.Count; i++)
            {
                Rect2 rect = rectangles[i];
                float width = rect.MaxU - rect.MinU;
                float height = rect.MaxV - rect.MinV;
                if (width <= Epsilon || height <= Epsilon) continue;
                float centerU = (rect.MinU + rect.MaxU) * 0.5f;
                float centerV = (rect.MinV + rect.MaxV) * 0.5f;
                Vector3 adjustedCenter = faceCenter + u * (centerU - fullCenterU) + v * (centerV - fullCenterV);
                float u0 = (rect.MinU - fullMinU) / sizeU;
                float u1 = (rect.MaxU - fullMinU) / sizeU;
                float v0 = (rect.MinV - fullMinV) / sizeV;
                float v1 = (rect.MaxV - fullMinV) / sizeV;
                AddFace(adjustedCenter, u, v, width * 0.5f, height * 0.5f, normal,
                    box.Tile, box.Color, u0, v0, u1, v1);
            }
        }

        static float AxisValue(Vector3 min, Vector3 max, int axis, Vector3 normal)
        {
            if (axis == 0) return normal.x > 0f ? max.x : min.x;
            if (axis == 1) return normal.y > 0f ? max.y : min.y;
            return normal.z > 0f ? max.z : min.z;
        }

        static bool CoversFace(BoxData other, int axis, float plane, float direction,
            int currentIndex, int otherIndex)
        {
            float min = axis == 0 ? other.Min.x : axis == 1 ? other.Min.y : other.Min.z;
            float max = axis == 0 ? other.Max.x : axis == 1 ? other.Max.y : other.Max.z;
            if (max < plane - Epsilon || min > plane + Epsilon) return false;
            if (direction > 0f)
            {
                bool extendsOutside = max > plane + Epsilon;
                bool coplanar = Mathf.Abs(max - plane) <= Epsilon;
                if (!extendsOutside && !coplanar) return false;
                if (coplanar && !extendsOutside) return otherIndex > currentIndex;
                return true;
            }
            bool extendsOutsideNegative = min < plane - Epsilon;
            bool coplanarNegative = Mathf.Abs(min - plane) <= Epsilon;
            if (!extendsOutsideNegative && !coplanarNegative) return false;
            if (coplanarNegative && !extendsOutsideNegative) return otherIndex > currentIndex;
            return true;
        }

        static void Projection(Vector3 min, Vector3 max, Vector3 axis, out float minProjection, out float maxProjection)
        {
            float a = Vector3.Dot(min, axis);
            float b = Vector3.Dot(max, axis);
            minProjection = Mathf.Min(a, b);
            maxProjection = Mathf.Max(a, b);
        }

        static List<Rect2> Subtract(List<Rect2> source, Rect2 cut)
        {
            var result = new List<Rect2>();
            for (int i = 0; i < source.Count; i++)
            {
                Rect2 rect = source[i];
                float left = Mathf.Max(rect.MinU, cut.MinU);
                float right = Mathf.Min(rect.MaxU, cut.MaxU);
                float bottom = Mathf.Max(rect.MinV, cut.MinV);
                float top = Mathf.Min(rect.MaxV, cut.MaxV);
                if (right <= left + Epsilon || top <= bottom + Epsilon)
                {
                    result.Add(rect);
                    continue;
                }
                if (bottom > rect.MinV + Epsilon)
                    result.Add(new Rect2(rect.MinU, rect.MaxU, rect.MinV, bottom));
                if (top < rect.MaxV - Epsilon)
                    result.Add(new Rect2(rect.MinU, rect.MaxU, top, rect.MaxV));
                if (left > rect.MinU + Epsilon)
                    result.Add(new Rect2(rect.MinU, left, bottom, top));
                if (right < rect.MaxU - Epsilon)
                    result.Add(new Rect2(right, rect.MaxU, bottom, top));
            }
            return result;
        }

        void AddFace(Vector3 faceCenter, Vector3 u, Vector3 v, float halfU, float halfV,
            Vector3 normal, InventoryVoxelModelFactory.VoxelTile tile, Color color,
            float u0, float v0, float u1, float v1)
        {
            Vector3 p0 = faceCenter - u * halfU - v * halfV;
            Vector3 p1 = faceCenter + u * halfU - v * halfV;
            Vector3 p2 = faceCenter - u * halfU + v * halfV;
            Vector3 p3 = faceCenter + u * halfU + v * halfV;
            // Rectangle subtraction can leave a numerical sliver at a shared
            // plane. Do not emit a quad whose triangles fail the mesh audit.
            if (Vector3.Cross(p1 - p0, p3 - p0).sqrMagnitude < 1e-12f ||
                Vector3.Cross(p3 - p0, p2 - p0).sqrMagnitude < 1e-12f) return;
            int index = _vertices.Count;
            _vertices.Add(p0); _vertices.Add(p1); _vertices.Add(p2); _vertices.Add(p3);
            _normals.Add(normal); _normals.Add(normal); _normals.Add(normal); _normals.Add(normal);
            _uvs.Add(TileUV(tile, u0, v0)); _uvs.Add(TileUV(tile, u1, v0));
            _uvs.Add(TileUV(tile, u0, v1)); _uvs.Add(TileUV(tile, u1, v1));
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
    }
}
