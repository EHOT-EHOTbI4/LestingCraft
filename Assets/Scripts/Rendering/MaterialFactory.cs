using UnityEngine;
using UnityEngine.Rendering;

namespace LestingCraft
{
    // Creates the voxel materials from the procedural Texture2DArrays.
    public static class MaterialFactory
    {
        public static Material CreateOpaque(Texture2DArray albedo, Texture2DArray normal)
        {
            var m = NewMaterial(Shader.Find("LestingCraft/VoxelTerrain"), "Assets/Settings/Mat_VoxelTerrain.mat", "LC_VoxelTerrain");
            m.SetTexture(Shader.PropertyToID("_AlbedoArray"), albedo);
            m.SetTexture(Shader.PropertyToID("_NormalArray"), normal);
            SetEmissive(m);
            return m;
        }

        public static Material CreateLeaf(Texture2DArray albedo, Texture2DArray normal)
        {
            var m = NewMaterial(Shader.Find("LestingCraft/VoxelLeaves"), "Assets/Settings/Mat_VoxelLeaves.mat", "LC_VoxelLeaves");
            m.SetTexture(Shader.PropertyToID("_AlbedoArray"), albedo);
            m.SetTexture(Shader.PropertyToID("_NormalArray"), normal);
            m.SetFloat(Shader.PropertyToID("_WindStrength"), 0.35f);
            return m;
        }

        public static Material CreateWater(Color shallow, Color deep, bool isLava)
        {
            var m = NewMaterial(Shader.Find("LestingCraft/VoxelWater"), "Assets/Settings/Mat_VoxelWater.mat", isLava ? "LC_VoxelLava" : "LC_VoxelWater");
            m.SetColor(Shader.PropertyToID("_ShallowColor"), shallow);
            m.SetColor(Shader.PropertyToID("_DeepColor"), deep);
            m.SetFloat(Shader.PropertyToID("_Lava"), isLava ? 1f : 0f);
            return m;
        }

        // Create a Material from the shader. If Shader.Find returns null (shaders
        // were stripped from the IL2CPP build and not preserved via asset
        // references), fall back to loading the pre-built material asset so the
        // runtime keeps working regardless of stripping.
        static Material NewMaterial(Shader shader, string fallbackAssetPath, string name)
        {
            if (shader == null)
            {
                var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(fallbackAssetPath);
                if (mat != null)
                {
                    // Duplicate so each chunk gets its own material instance
                    mat = Object.Instantiate(mat);
                    mat.name = name;
                    return mat;
                }
                Debug.LogError($"[LestingCraft] Shader not found and no fallback material at '{fallbackAssetPath}'.");
                return new Material(Shader.Find("Universal Render Pipeline/Lit"));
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
