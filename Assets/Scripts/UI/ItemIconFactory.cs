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
            var sprite = MakeStatusIcon(half, true);
            _hearts[half] = sprite; return sprite;
        }

        public Sprite GetHunger(int half)
        {
            if (_hunger.TryGetValue(half, out var cached)) return cached;
            var sprite = MakeStatusIcon(half, false);
            _hunger[half] = sprite; return sprite;
        }

        Sprite MakeStatusIcon(int half, bool heart)
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[64 * 64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);
            Color active = heart ? new Color(0.92f, 0.20f, 0.28f) : new Color(0.95f, 0.58f, 0.20f);
            Color inactive = new Color(0.20f, 0.23f, 0.29f);
            if (heart)
            {
                FillCircle(pixels, 20, 23, 14, inactive); FillCircle(pixels, 44, 23, 14, inactive);
                FillPolygon(pixels, new[] { new Vector2(7, 27), new Vector2(57, 27), new Vector2(32, 58) }, inactive);
                if (half >= 0)
                {
                    Color color = half == 2 ? active : inactive;
                    if (half == 1)
                    {
                        FillCircle(pixels, 20, 23, 14, color);
                        FillPolygon(pixels, new[] { new Vector2(7, 27), new Vector2(32, 27), new Vector2(32, 58) }, color);
                    }
                    else { FillCircle(pixels, 20, 23, 14, color); FillCircle(pixels, 44, 23, 14, color); FillPolygon(pixels, new[] { new Vector2(7, 27), new Vector2(57, 27), new Vector2(32, 58) }, color); }
                }
            }
            else
            {
                FillCircle(pixels, 27, 25, 17, inactive);
                FillRect(pixels, 36, 33, 22, 9, inactive);
                FillCircle(pixels, 55, 39, 7, inactive); FillCircle(pixels, 55, 49, 7, inactive);
                if (half >= 0)
                {
                    Color color = half == 2 ? active : inactive;
                    if (half == 1) { FillCircle(pixels, 20, 25, 17, color); FillRect(pixels, 27, 33, 12, 9, color); }
                    else { FillCircle(pixels, 27, 25, 17, color); FillRect(pixels, 36, 33, 22, 9, color); FillCircle(pixels, 55, 39, 7, color); FillCircle(pixels, 55, 49, 7, color); }
                }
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
        }
    }
}
