using UnityEngine;
using UnityEngine.Rendering;
using Unity.Mathematics;
using static Unity.Mathematics.math;
using LestingCraft;

namespace LestingCraft
{
    // Builds the Texture2DArrays that the voxel shaders sample:
    //   _AlbedoArray : slice = block id; rgb = albedo, a = roughness (or cutout mask for leaves)
    //   _NormalArray : slice = block id; rgb = normal,    a = ambient occlusion
    // AI-generated albedo assets are overlaid on the procedural fallback at
    // startup. Missing assets never prevent the game from starting.
    public static class BlockTextureFactory
    {
        public const int TexSize = 128;
        public const int SliceCount = 128; // power-of-two capacity for ores and stations

        public static (Texture2DArray albedo, Texture2DArray normal) Build()
        {
            var albedo = new Texture2DArray(TexSize, TexSize, SliceCount,
                TextureFormat.RGBA32, true, false);
            var normalArr = new Texture2DArray(TexSize, TexSize, SliceCount,
                TextureFormat.RGBA32, true, true);

            albedo.wrapMode = TextureWrapMode.Repeat;
            // Some Windows/D3D11 CI drivers produce severe array-texture
            // striping with high anisotropy. Bilinear mip sampling is stable
            // and still keeps block detail readable.
            albedo.filterMode = FilterMode.Bilinear;
            albedo.anisoLevel = 4;

            normalArr.wrapMode = TextureWrapMode.Repeat;
            normalArr.filterMode = FilterMode.Bilinear;
            normalArr.anisoLevel = 4;
            

            for (int id = 0; id < BlockDatabase.Count; id++)
                FillSlice(albedo, normalArr, id, (BlockType)id);

            // fill remaining slices with a neutral block so out-of-range ids don't sample garbage
            for (int id = BlockDatabase.Count; id < SliceCount; id++)
                FillSlice(albedo, normalArr, id, BlockType.Stone);

            ApplyAIAssets(albedo, normalArr);

            // Upload the mip chain while keeping the textures readable for
            // subsequent editor/runtime diagnostics.
            albedo.Apply();
            normalArr.Apply();

            return (albedo, normalArr);
        }

        static void FillSlice(Texture2DArray albedo, Texture2DArray normalArr, int id, BlockType block)
        {
            var def = BlockDatabase.Get((byte)block);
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
                    float fineGrain = MathUtil.Fbm2D(x * 10.0f, y * 10.0f, (int)seed + 113, 2);

                    Color col;
                    Color nrm;
                    bool cutout = false;

                    if (leaf)
                    {
                        if (block == BlockType.Torch)
                        {
                            float stick = Mathf.Abs(u - 0.5f) < 0.055f && v < 0.70f;
                            float flame = ((u - 0.5f) * (u - 0.5f) / 0.018f +
                                (v - 0.80f) * (v - 0.80f) / 0.035f) < 1f;
                            cutout = !stick && !flame;
                            col = stick ? new Color(0.42f, 0.25f, 0.10f) :
                                new Color(1.0f, lerp(0.30f, 0.92f, v), 0.08f);
                            col.a = cutout ? 0f : 1f;
                            nrm = AoNormal(ao, n3, rough);
                        }
                        else if (block == BlockType.GrassTuft || block == BlockType.Fern ||
                            block == BlockType.Reed || block == BlockType.Flower || block == BlockType.Bush)
                        {
                            // A plant texture is a mask, not a green cube. Each
                            // blade has its own height, width, curvature and
                            // taper; the crossed mesh supplies the volume.
                            bool isFern = block == BlockType.Fern;
                            bool isReed = block == BlockType.Reed;
                            bool isFlower = block == BlockType.Flower;
                            bool isBush = block == BlockType.Bush;
                            int blades = isReed ? 8 : (isFern ? 9 : (isFlower ? 6 : (isBush ? 15 : 14)));
                            float blade = 0f;
                            float flowerHead = 0f;
                            float flowerShade = 0f;
                            float bladeShade = 0f;
                            for (int k = 0; k < blades; k++)
                            {
                                float r0 = ((k * 37 + id * 17 + 11) % 101) / 100f;
                                float r1 = ((k * 61 + id * 29 + 7) % 103) / 102f;
                                float r2 = ((k * 83 + id * 13 + 19) % 107) / 106f;
                                float center = (k + 0.5f) / blades + (r0 - 0.5f) * 0.075f;
                                float top = isReed ? (0.78f + 0.21f * r0) :
                                    (isFern ? (0.55f + 0.43f * r0) :
                                    (isFlower ? (0.48f + 0.50f * r0) :
                                    (isBush ? (0.42f + 0.54f * r0) : (0.48f + 0.50f * r0))));
                                float lean = (r1 - 0.5f) * (isFern ? 0.38f : (isReed ? 0.08f : (isBush ? 0.46f : 0.34f)));
                                float curve = v / max(top, 0.01f);
                                float curvedCenter = center + lean * curve * curve;
                                float baseWidth = isReed ? (0.022f + 0.016f * r1) :
                                    (isFern ? (0.052f + 0.035f * r1) :
                                    (isFlower ? (0.022f + 0.014f * r1) :
                                    (isBush ? (0.040f + 0.035f * r1) : (0.032f + 0.022f * r1))));
                                float taper = 1f - 0.62f * Mathf.Clamp01(curve);
                                float irregularEdge = (n3 + 1f) * 0.005f;
                                if (v < top && Mathf.Abs(u - curvedCenter) < baseWidth * taper + irregularEdge)
                                {
                                    blade = 1f;
                                    bladeShade = r2;
                                }
                                if (isFlower && v > top - 0.16f && v < top &&
                                    Mathf.Abs(u - curvedCenter) < baseWidth * 1.8f)
                                {
                                    flowerHead = 1f;
                                    flowerShade = r2;
                                    blade = 1f;
                                }
                            }
                            cutout = blade < 0.5f;
                            float shade = clamp(0.82f + n2 * 0.24f + bladeShade * 0.16f, 0.62f, 1.22f);
                            col = tint * shade;
                            if (isFlower && flowerHead < 0.5f)
                                col = new Color(0.20f, 0.48f, 0.16f) * shade;
                            if (isFlower && flowerHead > 0.5f)
                            {
                                // Several restrained flower colours in one slice;
                                // per-plant variation is added by the shader later.
                                float colourIndex = flowerShade;
                                Color petal = colourIndex < 0.33f ? new Color(0.92f, 0.32f, 0.48f) :
                                    (colourIndex < 0.66f ? new Color(0.95f, 0.78f, 0.25f) : new Color(0.88f, 0.90f, 0.82f));
                                col = Color.Lerp(col, petal * (0.90f + n2 * 0.12f), 0.88f);
                            }
                            if (isReed && v > 0.82f) col = Color.Lerp(col, new Color(0.48f, 0.34f, 0.16f), 0.35f);
                            if (isBush)
                            {
                                // Broad lower leaves and lighter tips keep the
                                // bush readable as a small volume, not a cube.
                                col = Color.Lerp(col * 0.82f, col * 1.12f, smoothstep(0.15f, 0.95f, v));
                            }
                            col.a = cutout ? 0f : 1f;
                            nrm = AoNormal(ao, n3, rough);
                        }
                        else
                        {
                            // Dense noise + sparse holes for the existing tree
                            // archetypes. Their established opaque canopy path is
                            // retained while the new ground details use cutout.
                            float density = n1 * 0.6f + n2 * 0.4f + 0.55f;
                            cutout = density < 0.28f;
                            col = tint * lerp(0.75f, 1.25f, (n2 + 1f) * 0.5f);
                            col.a = cutout ? 0f : 1f;
                            nrm = AoNormal(ao, n3, rough);
                        }
                    }
                    else if (OreDatabase.IsOre((byte)block))
                    {
                        var ore = OreDatabase.Get((byte)block).Value;
                        float rock = n1 * 0.55f + n2 * 0.45f;
                        float inclusion;
                        if (ore.pattern == 0) inclusion = 1f - Mathf.Abs(n1) * 2.8f + n2 * 0.18f;
                        else if (ore.pattern == 1) inclusion = n2 * 1.25f + n3 * 0.35f;
                        else if (ore.pattern == 2) inclusion = Mathf.Abs(n3) * 1.8f + n1 * 0.22f;
                        else inclusion = Mathf.Sin((x + y) * 0.19f + n1 * 2f) * 0.65f + n2 * 0.35f;
                        float mask = smoothstep(0.18f, 0.72f, inclusion);
                        Color rockColor = tint * lerp(0.68f, 1.16f, (rock + 1f) * 0.5f);
                        Color mineral = ore.mineralColor * lerp(0.72f, 1.35f, (n2 + 1f) * 0.5f);
                        col = Color.Lerp(rockColor, mineral, mask);
                        if (n3 > 0.58f) col = Color.Lerp(col, mineral * 1.35f, 0.55f);
                        col.a = 1f;
                        nrm = AoNormal(ao, n3 + mask * 0.35f, rough);
                    }
                    else if (block == BlockType.Workbench)
                    {
                        float plank = Mathf.Abs(Mathf.Sin(y * 0.20f + n1 * 0.3f));
                        col = tint * lerp(0.72f, 1.18f, plank);
                        if (x < 7 || x > TexSize - 8 || y < 7 || y > TexSize - 8 ||
                            Mathf.Abs(y - TexSize * 0.5f) < 3f) col *= 0.48f;
                        if (Mathf.Abs(u - 0.28f) < 0.045f && v > 0.25f && v < 0.75f) col = new Color(0.30f, 0.32f, 0.34f);
                        col.a = 1f;
                        nrm = AoNormal(ao, n3, rough);
                    }
                    else if (block == BlockType.Furnace)
                    {
                        float stone = n1 * 0.6f + n2 * 0.4f;
                        col = tint * lerp(0.62f, 1.12f, (stone + 1f) * 0.5f);
                        bool opening = v < 0.52f && Mathf.Abs(u - 0.5f) < 0.29f - v * 0.12f;
                        if (opening) col = new Color(0.055f, 0.045f, 0.040f);
                        if (opening && n3 > 0.32f) col = new Color(1.0f, 0.30f, 0.045f);
                        if (y < 8 || y > TexSize - 8) col *= 0.55f;
                        col.a = 1f;
                        nrm = AoNormal(ao, n3, rough);
                    }
                    else if (block == BlockType.DeepStone || block == BlockType.CrystalStone ||
                             block == BlockType.LavaStone || block == BlockType.CaveSand)
                    {
                        float grain = n1 * 0.5f + n2 * 0.5f;
                        col = tint * lerp(0.68f, 1.18f, (grain + 1f) * 0.5f);
                        if (block == BlockType.CrystalStone && n3 > 0.42f)
                            col = Color.Lerp(col, new Color(0.36f, 0.82f, 0.88f), 0.72f);
                        if (block == BlockType.LavaStone && n3 > 0.48f)
                            col = Color.Lerp(col, new Color(1.0f, 0.24f, 0.035f), 0.82f);
                        if (block == BlockType.DeepStone && Mathf.Abs(n1) < 0.10f) col *= 0.52f;
                        col.a = 1f;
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
                        // Keep the top grass slice free of a baked soil edge.
                        // Greedy UVs repeat across large faces, so mipmaps would
                        // average that edge into broad dark patches. The terrain
                        // shader already samples the dirt slice for side faces.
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

                    float fineGrainMultiplier = 1f + fineGrain * 0.055f;
                    col.r = clamp(col.r * fineGrainMultiplier, 0f, 1f);
                    col.g = clamp(col.g * fineGrainMultiplier, 0f, 1f);
                    col.b = clamp(col.b * fineGrainMultiplier, 0f, 1f);

                    colors[y * TexSize + x] = ToColor32(col);
                    normals[y * TexSize + x] = ToColor32(nrm);
                }
            }

            albedo.SetPixels32(colors, id, 0);
            normalArr.SetPixels32(normals, id, 0);
        }

        static void ApplyAIAssets(Texture2DArray albedo, Texture2DArray normalArr)
        {
            ApplyAIAsset(albedo, normalArr, BlockType.Grass, "grass_terrain", 0.04f);
            ApplyAIAsset(albedo, normalArr, BlockType.Dirt, "dirt_soil", 0.10f);
            ApplyAIAsset(albedo, normalArr, BlockType.Stone, "stone_rock", 0.10f);
            ApplyAIAsset(albedo, normalArr, BlockType.Sand, "sand_terrain", 0.04f);
            ApplyAIAsset(albedo, normalArr, BlockType.Snow, "snow_ice", 0.03f);
            ApplyAIAsset(albedo, normalArr, BlockType.Ice, "snow_ice", 0.20f);
            ApplyAIAsset(albedo, normalArr, BlockType.Water, "water_surface", 0.10f);
            ApplyAIAsset(albedo, normalArr, BlockType.OakWood, "tree_bark", 0.10f);
            ApplyAIAsset(albedo, normalArr, BlockType.OakLeaves, "forest_leaves", 0.08f);
            ApplyAIAsset(albedo, normalArr, BlockType.PineWood, "tree_bark", 0.12f);
            ApplyAIAsset(albedo, normalArr, BlockType.PineLeaves, "forest_leaves", 0.22f);
            ApplyAIAsset(albedo, normalArr, BlockType.BirchWood, "tree_bark", 0.08f);
            ApplyAIAsset(albedo, normalArr, BlockType.BirchLeaves, "forest_leaves", 0.12f);
            ApplyAIAsset(albedo, normalArr, BlockType.AcaciaWood, "tree_bark", 0.10f);
            ApplyAIAsset(albedo, normalArr, BlockType.AcaciaLeaves, "forest_leaves", 0.25f);
            ApplyAIAsset(albedo, normalArr, BlockType.JungleWood, "tree_bark", 0.10f);
            ApplyAIAsset(albedo, normalArr, BlockType.JungleLeaves, "forest_leaves", 0.18f);
            ApplyAIAsset(albedo, normalArr, BlockType.Sandstone, "sand_terrain", 0.10f);
            ApplyAIAsset(albedo, normalArr, BlockType.Terracotta, "dirt_soil", 0.25f);
            ApplyAIAsset(albedo, normalArr, BlockType.Clay, "dirt_soil", 0.18f);
            ApplyAIAsset(albedo, normalArr, BlockType.Basalt, "stone_rock", 0.30f);
            ApplyAIAsset(albedo, normalArr, BlockType.Obsidian, "stone_rock", 0.35f);
            ApplyAIAsset(albedo, normalArr, BlockType.Mycelium, "grass_terrain", 0.25f);
            ApplyAIAsset(albedo, normalArr, BlockType.Glowshroom, "forest_leaves", 0.35f);
            ApplyAIAsset(albedo, normalArr, BlockType.CoralSand, "sand_terrain", 0.06f);
            ApplyAIAsset(albedo, normalArr, BlockType.Gravel, "stone_rock", 0.18f);
            ApplyAIAsset(albedo, normalArr, BlockType.Cobblestone, "cobblestone", 0.10f);
            ApplyAIAsset(albedo, normalArr, BlockType.Bedrock, "stone_rock", 0.35f);
            ApplyAIAsset(albedo, normalArr, BlockType.Podzol, "dirt_soil", 0.15f);
            ApplyAIAsset(albedo, normalArr, BlockType.PackedIce, "snow_ice", 0.25f);
            ApplyAIAsset(albedo, normalArr, BlockType.Permafrost, "snow_ice", 0.20f);
            ApplyAIAsset(albedo, normalArr, BlockType.Ash, "stone_rock", 0.30f);
            ApplyAIAsset(albedo, normalArr, BlockType.Bamboo, "tree_bark", 0.25f);
            ApplyAIAsset(albedo, normalArr, BlockType.MossyStone, "cobblestone", 0.25f);
            ApplyAIAsset(albedo, normalArr, BlockType.AutumnLeaves, "forest_leaves", 0.45f);
            ApplyAIAsset(albedo, normalArr, BlockType.Planks, "wooden_planks", 0.04f);
        }

        static void ApplyAIAsset(Texture2DArray albedo, Texture2DArray normalArr,
            BlockType block, string assetName, float tintStrength)
        {
            Texture2D source = Resources.Load<Texture2D>("Textures/AI/" + assetName);
            if (source == null)
            {
                Debug.LogWarning("[LestingCraft] AI texture missing, using procedural fallback: " + assetName);
                return;
            }
            if (source.width != TexSize || source.height != TexSize)
            {
                Debug.LogWarning($"[LestingCraft] AI texture {assetName} has unexpected size {source.width}x{source.height}.");
                return;
            }

            Color32[] sourcePixels = source.GetPixels32();
            if (sourcePixels == null || sourcePixels.Length != TexSize * TexSize) return;
            Color32[] proceduralPixels = albedo.GetPixels32((int)block, 0);
            if (proceduralPixels == null || proceduralPixels.Length != TexSize * TexSize) return;

            var def = BlockDatabase.Get((byte)block);
            Color tint = Color.Lerp(Color.white, def.tint, tintStrength);
            var colors = new Color32[TexSize * TexSize];
            var height = new float[TexSize * TexSize];
            // Keep some procedural grain under the AI overlay. Replacing the
            // whole ground slice made large faces look blurred and repetitive.
            // Keep the procedural voxel grain visible through the photographic
            // overlay. A full-strength overlay made large ground faces blurry.
            float sourceWeight = def.groundDetail ? 0f : (def.leaf ? 0.58f : 0.48f);

            for (int i = 0; i < sourcePixels.Length; i++)
            {
                Color32 p = sourcePixels[i];
                float r = p.r / 255f;
                float g = p.g / 255f;
                float b = p.b / 255f;
                height[i] = 0.2126f * r + 0.7152f * g + 0.0722f * b;
                Color sourceColor = new Color(
                    Mathf.Clamp01(r * tint.r),
                    Mathf.Clamp01(g * tint.g),
                    Mathf.Clamp01(b * tint.b),
                    def.leaf ? 1f : def.roughness);
                colors[i] = ToColor32(Color.Lerp(proceduralPixels[i], sourceColor, sourceWeight));
            }

            albedo.SetPixels32(colors, (int)block, 0);
            normalArr.SetPixels32(BuildNormalMap(height, def), (int)block, 0);
        }

        static Color32[] BuildNormalMap(float[] height, BlockDef def)
        {
            var result = new Color32[height.Length];
            float strength = 2.0f + (1f - def.roughness) * 2.0f;
            float baseAo = Mathf.Lerp(1f, def.ao, 0.25f);

            float H(int x, int y) => height[((y + TexSize) % TexSize) * TexSize + ((x + TexSize) % TexSize)];

            for (int y = 0; y < TexSize; y++)
            {
                for (int x = 0; x < TexSize; x++)
                {
                    int i = y * TexSize + x;
                    float dx = (H(x + 1, y) - H(x - 1, y)) * strength;
                    float dy = (H(x, y + 1) - H(x, y - 1)) * strength;
                    float3 n = normalize(new float3(-dx, -dy, 1f));
                    float ao = Mathf.Clamp01(baseAo * (0.94f + 0.06f * height[i]));
                    result[i] = ToColor32(new Color(
                        n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, ao));
                }
            }
            return result;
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
