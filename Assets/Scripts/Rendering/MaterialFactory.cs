using UnityEngine;
using UnityEngine.Rendering;

namespace LestingCraft
{
    // Creates the voxel materials from the procedural Texture2DArrays.
    public static class MaterialFactory
    {
        public static Material CreateOpaque(Texture2DArray albedo, Texture2DArray normal)
        {
            var m = NewMaterial(Shader.Find("LestingCraft/VoxelTerrain"), "LC/Mat_VoxelTerrain", "LC_VoxelTerrain");
            m.SetTexture(Shader.PropertyToID("_AlbedoArray"), albedo);
            m.SetTexture(Shader.PropertyToID("_NormalArray"), normal);
            SetEmissive(m);
            return m;
        }

        public static Material CreateLeaf(Texture2DArray albedo, Texture2DArray normal)
        {
            var m = NewMaterial(Shader.Find("LestingCraft/VoxelLeaves"), "LC/Mat_VoxelLeaves", "LC_VoxelLeaves");
            m.SetTexture(Shader.PropertyToID("_AlbedoArray"), albedo);
            m.SetTexture(Shader.PropertyToID("_NormalArray"), normal);
            m.SetFloat(Shader.PropertyToID("_WindStrength"), 0.35f);
            m.SetFloat(Shader.PropertyToID("_CutoutMinSlice"), (float)BlockType.GrassTuft);
            m.SetFloat(Shader.PropertyToID("_CutoutMaxSlice"), (float)BlockType.Flower);
            return m;
        }

        public static Material CreateWater(Color shallow, Color deep, bool isLava,
            Texture2DArray albedo = null, Texture2DArray normal = null)
        {
            var m = NewMaterial(Shader.Find("LestingCraft/VoxelWater"), "LC/Mat_VoxelWater", isLava ? "LC_VoxelLava" : "LC_VoxelWater");
            m.SetColor(Shader.PropertyToID("_ShallowColor"), shallow);
            m.SetColor(Shader.PropertyToID("_DeepColor"), deep);
            m.SetFloat(Shader.PropertyToID("_Lava"), isLava ? 1f : 0f);
            m.SetFloat(Shader.PropertyToID("_WaterSlice"), isLava ? (float)BlockType.Lava : (float)BlockType.Water);
            if (albedo != null) m.SetTexture(Shader.PropertyToID("_AlbedoArray"), albedo);
            if (normal != null) m.SetTexture(Shader.PropertyToID("_NormalArray"), normal);

            // Selected textures from Unity's Shader Graph 17.7 Production
            // Ready Shaders sample. Resources keeps them in standalone builds;
            // the shader retains its procedural fallback if one is missing.
            // Lava keeps its existing material path and never binds these
            // water-only textures.
            bool useUnityWater = false;
            if (!isLava)
            {
                var ripple = Resources.Load<Texture2D>("Textures/Water/puddle_norm");
                var foam = Resources.Load<Texture2D>("Textures/Water/foam_detail_tiling");
                var foamMask = Resources.Load<Texture2D>("Textures/Water/foam_mask");
                var caustics = Resources.Load<Texture2D>("Textures/Water/water_caustics");
                if (ripple != null) m.SetTexture(Shader.PropertyToID("_WaterNormal"), ripple);
                if (foam != null) m.SetTexture(Shader.PropertyToID("_FoamTexture"), foam);
                if (foamMask != null) m.SetTexture(Shader.PropertyToID("_FoamMask"), foamMask);
                if (caustics != null) m.SetTexture(Shader.PropertyToID("_CausticsTexture"), caustics);
                useUnityWater = ripple != null && foam != null && foamMask != null && caustics != null;
            }
            m.SetFloat(Shader.PropertyToID("_UseWaterTextures"), useUnityWater ? 1f : 0f);
            m.SetColor(Shader.PropertyToID("_SkyColor"), new Color(0.42f, 0.58f, 0.72f, 1f));
            return m;
        }

        // Create a Material from the shader. If Shader.Find returns null (shaders
        // were stripped from the IL2CPP build and not preserved via asset
        // references), fall back to loading the pre-built material asset (under
        // Resources/) so the runtime keeps working regardless of stripping.
        static Material NewMaterial(Shader shader, string fallbackResourcePath, string name)
        {
            if (shader == null)
            {
                var mat = Resources.Load<Material>(fallbackResourcePath);
                if (mat != null)
                {
                    // Duplicate so each chunk gets its own material instance
                    mat = Object.Instantiate(mat);
                    mat.name = name;
                    return mat;
                }
                Debug.LogError($"[LestingCraft] Shader not found and no fallback material at Resources path '{fallbackResourcePath}'.");
                return new Material(Shader.Find("Universal Render Pipeline/Lit"));
            }
            if (!shader.isSupported)
            {
                System.IO.File.WriteAllText("shader_error.txt",
                    $"Unsupported voxel shader: {shader.name} ({name})");
                Debug.LogError($"[LestingCraft] Shader is not supported: {shader.name}");
            }
            return new Material(shader) { name = name };
        }

        static void SetEmissive(Material m)
        {
            var emissive = new float[BlockTextureFactory.SliceCount];
            for (int i = 0; i < BlockDatabase.Count; i++)
            {
                var def = BlockDatabase.Defs[i];
                emissive[i] = def.emissive * def.tint.grayscale;
            }
            for (int i = 0; i < emissive.Length; i++)
                m.SetFloat(Shader.PropertyToID("_BlockEmissive[" + i + "]"), emissive[i]);
        }
    }
}
