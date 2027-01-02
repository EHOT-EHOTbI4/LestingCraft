using System;
using System.Collections.Generic;
using UnityEngine;

namespace LestingCraft
{
    // Distinct procedural icons keep inventory slots readable without importing
    // a texture pack or copying another game's interface assets.
    public sealed class ItemIconFactory
    {
        readonly Dictionary<ItemId, Sprite> _items = new Dictionary<ItemId, Sprite>();
        readonly Dictionary<int, Sprite> _hearts = new Dictionary<int, Sprite>();
        readonly Dictionary<int, Sprite> _hunger = new Dictionary<int, Sprite>();
        readonly Dictionary<int, Sprite> _armorSlots = new Dictionary<int, Sprite>();
        Sprite _armorIcon;
        Sprite _saturationIcon;
        public readonly List<Texture2D> OwnedTextures = new List<Texture2D>();
        public readonly List<Sprite> OwnedSprites = new List<Sprite>();

        public Sprite Get(ItemId id)
        {
            if (_items.TryGetValue(id, out var cached)) return cached;
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[64 * 64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);
            var def = ItemDatabase.Get(id);
            DrawItem(pixels, def);
            texture.SetPixels32(pixels); texture.Apply();
            OwnedTextures.Add(texture);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
            OwnedSprites.Add(sprite); _items[id] = sprite;
            return sprite;
        }

        public Sprite GetHeart(int half)
        {
            if (_hearts.TryGetValue(half, out var cached)) return cached;
            string asset = half == 2 ? "heart_full" : half == 1 ? "heart_half" : "heart_empty";
            var sprite = LoadUISprite(asset) ?? MakeStatusIcon(half, true);
            _hearts[half] = sprite; return sprite;
        }

        public Sprite GetHunger(int half)
        {
            if (_hunger.TryGetValue(half, out var cached)) return cached;
            string asset = half == 2 ? "hunger_full" : half == 1 ? "hunger_half" : "hunger_empty";
            var sprite = LoadUISprite(asset) ?? MakeStatusIcon(half, false);
            _hunger[half] = sprite; return sprite;
        }

        public Sprite GetCrosshair() => LoadUISprite("crosshair");

        Sprite LoadUISprite(string asset)
        {
            // Load the imported texture first. Creating the sprite at runtime
            // also works on clean CI checkouts that do not commit .meta files.
            var texture = Resources.Load<Texture2D>("UI/Icons/" + asset);
            if (texture == null) return null;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f);
            OwnedSprites.Add(sprite);
            return sprite;
        }

        public Sprite GetSaturation()
        {
            if (_saturationIcon != null) return _saturationIcon;
            _saturationIcon = LoadUISprite("saturation_leaf");
            if (_saturationIcon != null) return _saturationIcon;
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[64 * 64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);
            // A small leaf distinguishes saturation from the drumstick hunger
            // icons without introducing another line of HUD text.
            Color edge = new Color(0.12f, 0.20f, 0.16f);
            FillPolygon(pixels, new[] { new Vector2(32, 4), new Vector2(12, 20), new Vector2(10, 40), new Vector2(22, 55), new Vector2(32, 60), new Vector2(42, 55), new Vector2(54, 40), new Vector2(52, 20) }, edge);
            FillPolygon(pixels, new[] { new Vector2(32, 10), new Vector2(17, 23), new Vector2(16, 39), new Vector2(25, 50), new Vector2(32, 54), new Vector2(39, 50), new Vector2(48, 39), new Vector2(47, 23) }, new Color(0.78f, 0.94f, 0.66f));
            DrawLine(pixels, 32, 13, 32, 51, new Color(0.38f, 0.62f, 0.34f), 3);
            texture.SetPixels32(pixels); texture.Apply(); OwnedTextures.Add(texture);
            _saturationIcon = Sprite.Create(texture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
            OwnedSprites.Add(_saturationIcon);
            return _saturationIcon;
        }

        public Sprite GetArmor()
        {
            if (_armorIcon != null) return _armorIcon;
            _armorIcon = LoadUISprite("armor_generic") ?? MakeArmorIcon(-1);
            return _armorIcon;
        }

        public Sprite GetArmorSlot(int slot)
        {
            if (_armorSlots.TryGetValue(slot, out var cached)) return cached;
            string asset = slot == 0 ? "armor_head" : slot == 1 ? "armor_chest" : slot == 2 ? "armor_legs" : "armor_feet";
            var sprite = LoadUISprite(asset);
            // The generic AI chestplate is also a valid temporary fallback
            // until the dedicated chest asset is generated.
            if (sprite == null && slot == 1) sprite = LoadUISprite("armor_generic");
            if (sprite == null) sprite = MakeArmorIcon(slot);
            _armorSlots[slot] = sprite;
            return sprite;
        }

        Sprite MakeStatusIcon(int half, bool heart)
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[64 * 64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);
            Color active = heart ? new Color(0.96f, 0.24f, 0.32f) : new Color(0.98f, 0.62f, 0.22f);
            Color inactive = new Color(0.16f, 0.19f, 0.25f);
            if (heart)
            {
                // Texture2D's y coordinate grows upwards. The lobes therefore
                // belong near the top and the point near the bottom; the old
                // drawing had them reversed and displayed an upside-down heart.
                Color outline = new Color(0.055f, 0.07f, 0.10f);
                FillCircle(pixels, 20, 42, 16, outline); FillCircle(pixels, 44, 42, 16, outline);
                FillPolygon(pixels, new[] { new Vector2(5, 39), new Vector2(59, 39), new Vector2(32, 5) }, outline);
                FillCircle(pixels, 20, 43, 13, inactive); FillCircle(pixels, 44, 43, 13, inactive);
                FillPolygon(pixels, new[] { new Vector2(8, 39), new Vector2(56, 39), new Vector2(32, 10) }, inactive);
                if (half > 0)
                {
                    FillCircle(pixels, 20, 43, 13, active);
                    if (half == 2)
                    {
                        FillCircle(pixels, 44, 43, 13, active);
                        FillPolygon(pixels, new[] { new Vector2(8, 39), new Vector2(56, 39), new Vector2(32, 10) }, active);
                    }
                    else FillPolygon(pixels, new[] { new Vector2(8, 39), new Vector2(32, 39), new Vector2(32, 10) }, active);
                    FillCircle(pixels, 16, 49, 3, Bright(active, 1.35f));
                }
            }
            else
            {
                // A compact drumstick keeps hunger readable without a caption.
                FillCircle(pixels, 25, 25, 18, new Color(0.055f, 0.07f, 0.10f));
                FillRect(pixels, 34, 32, 25, 12, new Color(0.055f, 0.07f, 0.10f));
                FillCircle(pixels, 55, 38, 8, new Color(0.055f, 0.07f, 0.10f));
                FillCircle(pixels, 55, 50, 8, new Color(0.055f, 0.07f, 0.10f));
                Color color = half > 0 ? active : inactive;
                FillCircle(pixels, 25, 25, 14, color);
                FillRect(pixels, 34, 35, 20, 7, color);
                FillCircle(pixels, 54, 38, 5, color); FillCircle(pixels, 54, 49, 5, color);
                if (half == 1)
                {
                    FillCircle(pixels, 36, 25, 15, inactive);
                    FillRect(pixels, 34, 35, 20, 7, inactive);
                    FillCircle(pixels, 54, 38, 5, inactive); FillCircle(pixels, 54, 49, 5, inactive);
                }
                if (half > 0) FillCircle(pixels, 20, 31, 4, Bright(active, 1.3f));
            }
            texture.SetPixels32(pixels); texture.Apply(); OwnedTextures.Add(texture);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
            OwnedSprites.Add(sprite); return sprite;
        }

        Sprite MakeArmorIcon(int slot)
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[64 * 64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);
            Color edge = new Color(0.055f, 0.075f, 0.11f);
            Color metal = slot < 0 ? new Color(0.48f, 0.72f, 0.68f) : new Color(0.52f, 0.62f, 0.70f);
            if (slot < 0)
            {
                FillPolygon(pixels, new[] { new Vector2(32, 59), new Vector2(56, 49), new Vector2(51, 25), new Vector2(32, 6), new Vector2(13, 25), new Vector2(8, 49) }, edge);
                FillPolygon(pixels, new[] { new Vector2(32, 53), new Vector2(50, 45), new Vector2(46, 27), new Vector2(32, 13), new Vector2(18, 27), new Vector2(14, 45) }, metal);
                DrawLine(pixels, 32, 18, 32, 47, Bright(metal, 1.25f), 3);
            }
            else if (slot == 0)
            {
                FillPolygon(pixels, new[] { new Vector2(14, 45), new Vector2(23, 55), new Vector2(43, 55), new Vector2(52, 45), new Vector2(48, 29), new Vector2(18, 29) }, edge);
                FillPolygon(pixels, new[] { new Vector2(18, 44), new Vector2(25, 50), new Vector2(41, 50), new Vector2(47, 44), new Vector2(44, 34), new Vector2(21, 34) }, metal);
                FillRect(pixels, 14, 27, 38, 7, metal);
            }
            else if (slot == 1)
            {
                FillPolygon(pixels, new[] { new Vector2(18, 54), new Vector2(46, 54), new Vector2(55, 43), new Vector2(46, 35), new Vector2(46, 10), new Vector2(18, 10), new Vector2(18, 35), new Vector2(9, 43) }, edge);
                FillPolygon(pixels, new[] { new Vector2(21, 49), new Vector2(43, 49), new Vector2(49, 42), new Vector2(41, 38), new Vector2(41, 16), new Vector2(23, 16), new Vector2(23, 38), new Vector2(15, 42) }, metal);
                DrawLine(pixels, 32, 18, 32, 46, Bright(metal, 1.2f), 2);
            }
            else if (slot == 2)
            {
                FillPolygon(pixels, new[] { new Vector2(17, 54), new Vector2(47, 54), new Vector2(45, 28), new Vector2(38, 8), new Vector2(29, 8), new Vector2(29, 29), new Vector2(17, 29) }, edge);
                FillPolygon(pixels, new[] { new Vector2(21, 49), new Vector2(43, 49), new Vector2(40, 29), new Vector2(35, 14), new Vector2(32, 14), new Vector2(32, 34), new Vector2(21, 34) }, metal);
                FillPolygon(pixels, new[] { new Vector2(47, 54), new Vector2(35, 54), new Vector2(35, 29), new Vector2(41, 29), new Vector2(45, 10), new Vector2(52, 10), new Vector2(53, 29) }, metal);
            }
            else
            {
                FillPolygon(pixels, new[] { new Vector2(15, 48), new Vector2(29, 48), new Vector2(29, 20), new Vector2(48, 20), new Vector2(54, 10), new Vector2(15, 10) }, edge);
                FillPolygon(pixels, new[] { new Vector2(20, 43), new Vector2(25, 43), new Vector2(25, 26), new Vector2(44, 26), new Vector2(48, 16), new Vector2(20, 16) }, metal);
                FillRect(pixels, 20, 12, 28, 5, Bright(metal, 0.8f));
            }
            texture.SetPixels32(pixels); texture.Apply(); OwnedTextures.Add(texture);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
            OwnedSprites.Add(sprite); return sprite;
        }

        void DrawItem(Color32[] p, ItemDef def)
        {
            Color c = def.color;
            if (def.category == ItemCategory.Block)
            {
                Color top = Bright(c, 1.25f), left = Dark(c, 0.68f), right = Dark(c, 0.88f);
                FillPolygon(p, new[] { new Vector2(32, 5), new Vector2(57, 18), new Vector2(32, 31), new Vector2(7, 18) }, top);
                FillPolygon(p, new[] { new Vector2(7, 18), new Vector2(32, 31), new Vector2(32, 59), new Vector2(7, 46) }, left);
                FillPolygon(p, new[] { new Vector2(32, 31), new Vector2(57, 18), new Vector2(57, 46), new Vector2(32, 59) }, right);
                DrawLine(p, 7, 18, 32, 5, Dark(c, 0.45f), 2); DrawLine(p, 32, 5, 57, 18, Dark(c, 0.45f), 2);
                return;
            }
            if (def.category == ItemCategory.Food)
            {
                FillCircle(p, 30, 35, 19, c); FillCircle(p, 24, 28, 6, Bright(c, 1.35f));
                DrawLine(p, 31, 17, 38, 7, new Color(0.25f, 0.50f, 0.20f), 4);
                FillPolygon(p, new[] { new Vector2(37, 10), new Vector2(51, 7), new Vector2(45, 18) }, new Color(0.30f, 0.65f, 0.25f));
                return;
            }
            if (def.category == ItemCategory.Armor)
            {
                FillPolygon(p, new[] { new Vector2(17, 14), new Vector2(47, 14), new Vector2(57, 28), new Vector2(47, 36), new Vector2(47, 56), new Vector2(17, 56), new Vector2(17, 36), new Vector2(7, 28) }, c);
                DrawLine(p, 32, 18, 32, 52, Dark(c, 0.65f), 3); return;
            }
            if (def.category == ItemCategory.Tool || def.category == ItemCategory.Weapon)
            {
                DrawLine(p, 17, 54, 43, 17, new Color(0.55f, 0.36f, 0.18f), 6);
                if (def.toolKind == ToolKind.Sword)
                {
                    DrawLine(p, 25, 43, 49, 8, Bright(c, 1.2f), 7); DrawLine(p, 18, 39, 34, 48, Dark(c, 0.65f), 5);
                }
                else
                {
                    DrawLine(p, 28, 17, 52, 25, c, 8); DrawLine(p, 28, 17, 19, 27, Dark(c, 0.75f), 6);
                }
                return;
            }
            FillPolygon(p, new[] { new Vector2(32, 8), new Vector2(53, 22), new Vector2(48, 50), new Vector2(16, 50), new Vector2(11, 22) }, c);
            DrawLine(p, 20, 25, 43, 25, Bright(c, 1.25f), 3);
        }

        static Color Bright(Color c, float amount) => new Color(Mathf.Min(1f, c.r * amount), Mathf.Min(1f, c.g * amount), Mathf.Min(1f, c.b * amount), 1f);
        static Color Dark(Color c, float amount) => new Color(c.r * amount, c.g * amount, c.b * amount, 1f);
        static void Set(Color32[] p, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= 64 || y >= 64) return;
            p[y * 64 + x] = new Color32((byte)Mathf.RoundToInt(c.r * 255), (byte)Mathf.RoundToInt(c.g * 255), (byte)Mathf.RoundToInt(c.b * 255), 255);
        }
        static void FillRect(Color32[] p, int x, int y, int w, int h, Color c)
        {
            for (int yy = y; yy < y + h; yy++) for (int xx = x; xx < x + w; xx++) Set(p, xx, yy, c);
        }
        static void FillCircle(Color32[] p, int cx, int cy, int radius, Color c)
        {
            for (int y = cy - radius; y <= cy + radius; y++) for (int x = cx - radius; x <= cx + radius; x++)
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius) Set(p, x, y, c);
        }
        static void DrawLine(Color32[] p, int x0, int y0, int x1, int y1, Color c, int width)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0f : (float)i / steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)); int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                FillCircle(p, x, y, Math.Max(1, width / 2), c);
            }
        }
        static void FillPolygon(Color32[] p, Vector2[] points, Color c)
        {
            float minY = points[0].y, maxY = points[0].y;
            for (int i = 1; i < points.Length; i++) { minY = Mathf.Min(minY, points[i].y); maxY = Mathf.Max(maxY, points[i].y); }
            for (int y = Mathf.FloorToInt(minY); y <= Mathf.CeilToInt(maxY); y++)
            {
                var intersections = new List<float>();
                for (int i = 0; i < points.Length; i++)
                {
                    var a = points[i]; var b = points[(i + 1) % points.Length];
                    if ((a.y <= y && b.y > y) || (b.y <= y && a.y > y)) intersections.Add(a.x + (y - a.y) / (b.y - a.y) * (b.x - a.x));
                }
                intersections.Sort();
                for (int i = 0; i + 1 < intersections.Count; i += 2)
                    for (int x = Mathf.CeilToInt(intersections[i]); x <= Mathf.FloorToInt(intersections[i + 1]); x++) Set(p, x, y, c);
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < OwnedSprites.Count; i++) if (OwnedSprites[i] != null) UnityEngine.Object.Destroy(OwnedSprites[i]);
            for (int i = 0; i < OwnedTextures.Count; i++) if (OwnedTextures[i] != null) UnityEngine.Object.Destroy(OwnedTextures[i]);
            OwnedSprites.Clear(); OwnedTextures.Clear(); _items.Clear(); _hearts.Clear(); _hunger.Clear();
            _armorSlots.Clear(); _armorIcon = null; _saturationIcon = null;
        }
    }
}
