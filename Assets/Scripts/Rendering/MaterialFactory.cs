using UnityEngine;
using UnityEngine.Rendering;

namespace LestingCraft
{
    // Creates the voxel materials from the procedural Texture2DArrays.
    public static class MaterialFactory
    {
        public static Material CreateOpaque(Texture2DArray albedo, Texture2DArray normal)
        {
            var m = new Material(Shader.Find("LestingCraft/VoxelTerrain"))
            {
                name = "LC_VoxelTerrain"
            };
            m.SetTexture(Shader.PropertyToID("_AlbedoArray"), albedo);
            m.SetTexture(Shader.PropertyToID("_NormalArray"), normal);
            SetEmissive(m);
            return m;
        }

        public static Material CreateLeaf(Texture2DArray albedo, Texture2DArray normal)
        {
            var m = new Material(Shader.Find("LestingCraft/VoxelLeaves"))
            {
                name = "LC_VoxelLeaves"
            };
            m.SetTexture(Shader.PropertyToID("_AlbedoArray"), albedo);
            m.SetTexture(Shader.PropertyToID("_NormalArray"), normal);
            m.SetFloat(Shader.PropertyToID("_WindStrength"), 0.35f);
            return m;
        }

        public static Material CreateWater(Color shallow, Color deep, bool isLava)
        {
            var m = new Material(Shader.Find("LestingCraft/VoxelWater"))
            {
                name = isLava ? "LC_VoxelLava" : "LC_VoxelWater"
            };
            m.SetColor(Shader.PropertyToID("_ShallowColor"), shallow);
            m.SetColor(Shader.PropertyToID("_DeepColor"), deep);
            m.SetFloat(Shader.PropertyToID("_Lava"), isLava ? 1f : 0f);
            return m;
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
