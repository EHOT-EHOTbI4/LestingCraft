using UnityEngine;
using UnityEngine.Rendering;
using Unity.Mathematics;
using static Unity.Mathematics.math;
using LestingCraft;

namespace LestingCraft
{
    // Procedurally builds the Texture2DArrays that the voxel shaders sample:
    //   _AlbedoArray : slice = block id; rgb = albedo, a = roughness (or cutout mask for leaves)
    //   _NormalArray : slice = block id; rgb = normal,    a = ambient occlusion
    // Generated at runtime once at startup so the repo stays free of binary texture assets.
    public static class BlockTextureFactory
    {
        public const int TexSize = 16;
        public const int SliceCount = 64; // power-of-two slice capacity

        public static (Texture2DArray albedo, Texture2DArray normal) Build()
        {
            var albedo = new Texture2DArray(TexSize, TexSize, SliceCount,
                TextureFormat.RGBA32, false, false);
            var normalArr = new Texture2DArray(TexSize, TexSize, SliceCount,
                TextureFormat.RGBA32, false, false);

            albedo.wrapMode = TextureWrapMode.Repeat;
            albedo.filterMode = FilterMode.Bilinear;
            
            normalArr.wrapMode = TextureWrapMode.Repeat;
            normalArr.filterMode = FilterMode.Bilinear;
            

            for (int id = 0; id < BlockDatabase.Count; id++)
                FillSlice(albedo, normalArr, id, (BlockType)id);

            // fill remaining slices with a neutral block so out-of-range ids don't sample garbage
            for (int id = BlockDatabase.Count; id < SliceCount; id++)
                FillSlice(albedo, normalArr, id, BlockType.Stone);

            // upload pixel data to the GPU
            albedo.Apply();
            normalArr.Apply();

            return (albedo, normalArr);
        }

        static void FillSlice(Texture2DArray albedo, Texture2DArray normalArr, int id, BlockType block)
        {
            var def = BlockDatabase.Get((byte)id);
            bool leaf = def.leaf;
            float rough = def.roughness;
            float ao = def.ao;
            Color tint = def.tint;

            var colors = new Color32[TexSize * TexSize];
            var normals = new Color32[TexSize * TexSize];
            uint seed = (uint)(id * 1009 + 37);

            for (int y = 0; y < TexSize; y++)
            {
                for (int x = 0; x < TexSize; x++)
                {
                    float u = (x + 0.5f) / TexSize;
                    float v = (y + 0.5f) / TexSize;

                    float n1 = MathUtil.Fbm2D(x * 0.9f, y * 0.9f, (int)seed, 3); // [-1,1]
                    float n2 = MathUtil.Fbm2D(x * 2.4f, y * 2.4f, (int)seed + 31, 3);
                    float n3 = MathUtil.Fbm2D(x * 5.0f, y * 5.0f, (int)seed + 71, 2);

                    Color col;
                    Color nrm;
                    bool cutout = false;

                    if (leaf)
                    {
                        // dense noise + sparse holes -> alpha-cutout look
                        float density = n1 * 0.6f + n2 * 0.4f + 0.55f;
                        cutout = density < 0.28f;
                        col = tint * lerp(0.75f, 1.25f, (n2 + 1f) * 0.5f);
                        col.a = cutout ? 0f : 1f; // shader uses albedo.a as cutout mask
                        nrm = AoNormal(ao, n3, rough);
                    }
                    else if (block == BlockType.Lava)
                    {
                        float crust = n1 * 0.5f + 0.5f;
                        float crack = n3;
                        float glow = crack > 0.35f ? 1.2f : 0.35f;
                        col = new Color(1.0f, lerp(0.15f, 0.65f, crust) * glow, lerp(0.03f, 0.15f, crust) * glow, 1f);
                        nrm = AoNormal(ao, n3, rough);
                    }
                    else if (block == BlockType.Ice || block == BlockType.PackedIce)
                    {
                        float crack = n3 * 0.5f;
                        col = tint * lerp(0.85f, 1.05f, (n2 + 1f) * 0.5f) + new Color(crack * 0.06f, crack * 0.06f, crack * 0.06f);
                        col.a = 1f;
                        nrm = AoNormal(ao, n3, 0.08f);
                    }
                    else if (block == BlockType.Snow)
                    {
                        float sparkle = n3 > 0.25f ? 1.05f : 1f;
                        col = tint * lerp(0.9f, 1.0f, (n2 + 1f) * 0.5f) * sparkle;
                        col.a = 1f;
                        nrm = AoNormal(ao, n3, rough);
                    }
                    else if (block == BlockType.Obsidian)
                    {
                        float sheen = n3 * 0.4f;
                        col = tint * lerp(0.7f, 1.3f, (n1 + 1f) * 0.5f) + new Color(sheen * 0.25f, sheen * 0.25f, sheen * 0.25f);
                        col.a = 1f;
                        nrm = AoNormal(ao, n3, 0.25f);
                    }
                    else if (block == BlockType.Sand || block == BlockType.Sandstone ||
                             block == BlockType.Gravel || block == BlockType.Clay)
                    {
                        float grain = n1 * 0.45f + n2 * 0.55f;
                        col = tint * lerp(0.8f, 1.15f, (grain + 1f) * 0.5f);
                        col.a = 1f;
                        nrm = AoNormal(ao, n3, rough);
                    }
                    else if (block == BlockType.Grass || block == BlockType.Mycelium ||
                             block == BlockType.Permafrost || block == BlockType.Podzol)
                    {
                        float grass = (block == BlockType.Grass) ? n1 * 0.6f + n2 * 0.4f : n1 * 0.4f + n2 * 0.6f;
                        col = tint * lerp(0.75f, 1.2f, (grass + 1f) * 0.5f);
                        if (block == BlockType.Grass)
                        {
                            // darker soil tint at the bottom edge for organic contrast
                            col *= lerp(1.0f, 0.55f, smoothstep(0.75f, 1.0f, v));
                        }
                        col.a = 1f;
                        nrm = AoNormal(ao, n3, rough);
                    }
                    else
                    {
                        // stone/wood/terracotta family: speckled noise
                        float speck = n1 * 0.55f + n2 * 0.45f;
                        col = tint * lerp(0.78f, 1.18f, (speck + 1f) * 0.5f);
                        col.a = 1f;
                        nrm = AoNormal(ao, n3, rough);
                    }

                    col.r = clamp(col.r, 0f, 1f);
                    col.g = clamp(col.g, 0f, 1f);
                    col.b = clamp(col.b, 0f, 1f);

                    colors[y * TexSize + x] = ToColor32(col);
                    normals[y * TexSize + x] = ToColor32(nrm);
                }
            }

            try
            {
                albedo.SetPixels32(colors, id, 0);
                normalArr.SetPixels32(normals, id, 0);
            }
            catch (System.Exception e)
            {
                var info = "id=" + id + " colorsLen=" + colors.Length +
                           " tex=" + albedo.width + "x" + albedo.height + "x" + albedo.depth +
                           " mip=" + albedo.mipmapCount + " readable=" + albedo.isReadable +
                           " fmt=" + albedo.format + " | " + e.GetType().Name + ": " + e.Message;
                System.IO.File.AppendAllText("texture_error.txt", info + "\n");
                throw;
            }
        }

        static Color32 ToColor32(Color c)
        {
            return new Color32(
                (byte)(Mathf.Clamp01(c.r) * 255f),
                (byte)(Mathf.Clamp01(c.g) * 255f),
                (byte)(Mathf.Clamp01(c.b) * 255f),
                (byte)(Mathf.Clamp01(c.a) * 255f));
        }

        static Color AoNormal(float ao, float n3, float rough)
        {
            // procedural bump: higher noise -> steeper normal, plus AO in alpha
            float strength = 0.5f + rough * 1.2f;
            float nx = n3;
            float ny = MathUtil.Fbm2D(0.13f, 0.87f, (int)(ao * 100f), 2); // stable per-pixel offset
            float nz = 1f;
            float len = sqrt(nx * nx + ny * ny + nz * nz);
            float3 n = float3(nx * strength, ny * strength, nz) / len;
            return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f,
                clamp(ao * lerp(0.7f, 1f, (n3 + 1f) * 0.5f), 0f, 1f));
        }
    }
}
