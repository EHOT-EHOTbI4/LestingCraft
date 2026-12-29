using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using System.IO;

namespace LestingCraft.Editor
{
    // Runs once on project open (and via menu) to self-configure the project:
    //  - creates the URP pipeline asset (Deferred, soft cascaded shadows)
    //  - writes a minimal empty Main scene to disk (bypassing EditorSceneManager.NewScene,
    //    which aborts during InitializeOnLoad with a MayUpdate assertion in batch mode)
    //  - registers the scene in Build Settings
    // All actual scene content (World, Player, Camera, UI, lighting, Volume) is created
    // at runtime by RuntimeBootstrap ([RuntimeInitializeOnLoadMethod]) when the scene loads.
    // This keeps the editor bootstrap simple and CI-friendly: no NewScene call, no
    // domain-reload timing issues, no script GUID references in the scene YAML.
    public static class PipelineBootstrap
    {
        const string PipelineAssetPath = "Assets/Settings/URP_Pipeline.asset";
        const string ScenePath = "Assets/Scenes/Main.unity";

        // Minimal valid Unity scene YAML: just the Scene object with the scene magic number.
        // Unity recognises this as a valid empty scene and can build it. All GameObjects
        // are added at runtime by RuntimeBootstrap.
        const string EmptySceneYaml =
            "%YAML 1.1\n" +
            "%TAG !u! tag:unity3d.com,2011:\n" +
            "--- !u!120 &1200000\n" +
            "{\n" +
            "  scene: 1200000,\n" +
            "}\n";

        [InitializeOnLoadMethod]
        static void OnOpenProject()
        {
            // Runs on every editor open (including batch-mode CI startup), before
            // game-ci's -executeMethod BuildProject runs. Creates the URP pipeline
            // asset + empty Main scene and registers the scene in Build Settings so
            // the default -buildTarget build picks it up.
            EnsureDirectories();
            EnsurePipelineAsset();
            EnsureScene();
            EnsureShaderMaterials();
        }

        [MenuItem("LestingCraft/Bootstrap Project (Pipeline + Scene)")]
        public static void Bootstrap()
        {
            EnsureDirectories();
            EnsurePipelineAsset();
            EnsureScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("LestingCraft",
                "Bootstrap complete. URP pipeline asset and Main scene are ready.", "OK");
        }

        static void EnsureDirectories()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PipelineAssetPath));
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        }

        static void EnsurePipelineAsset()
        {
            if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath) == null)
            {
                var asset = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
                asset.name = "URP_Pipeline";

                // ---- core render settings (subset valid in URP 17.7 / Unity 6) ----
                asset.renderScale = 1.0f;
                asset.shadowDistance = 120f;
                asset.shadowCascadeCount = 4;

                AssetDatabase.CreateAsset(asset, PipelineAssetPath);
                AssetDatabase.SaveAssets();
                EditorUtility.SetDirty(asset);
            }

            // make sure the project uses it
            var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(PipelineAssetPath);
            GraphicsSettings.defaultRenderPipeline = pipeline;
        }

        static void EnsureScene()
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(ScenePath) == null)
            {
                // Write a minimal empty scene YAML directly to disk.
                // This avoids EditorSceneManager.NewScene, which aborts during
                // InitializeOnLoad with a MayUpdate assertion in batch-mode CI,
                // leaving no scene for the build to find.
                File.WriteAllText(ScenePath, EmptySceneYaml);
                AssetDatabase.Refresh();
            }

            RegisterScene();
        }

        static void EnsureShaderMaterials()
        {
            // Create Material assets referencing the three voxel shaders so Unity
            // does not strip them from the build via shader stripping (they are
            // only referenced at runtime via Shader.Find, which Unity cannot
            // statically trace and would otherwise discard).
            //
            // Materials are placed under Assets/Resources/LC/ so they are
            // (a) included in the build (preventing shader stripping) and
            // (b) loadable at runtime via Resources.Load (runtime-safe fallback
            //     when Shader.Find unexpectedly returns null).
            //
            // We load shaders by asset path (with an explicit import) rather than
            // via Shader.Find: InitializeOnLoadMethod runs before the asset
            // database finishes importing, so Shader.Find returns null at this
            // point and the materials would never be created.
            Directory.CreateDirectory(Path.GetDirectoryName("Assets/Resources/LC/Mat_VoxelTerrain.mat"));
            AssetDatabase.Refresh();
            CreateMaterialIfMissing("Assets/Resources/LC/Mat_VoxelTerrain.mat",
                "Assets/Shaders/VoxelTerrain.shader");
            CreateMaterialIfMissing("Assets/Resources/LC/Mat_VoxelLeaves.mat",
                "Assets/Shaders/VoxelLeaves.shader");
            CreateMaterialIfMissing("Assets/Resources/LC/Mat_VoxelWater.mat",
                "Assets/Shaders/VoxelWater.shader");
        }

        static void CreateMaterialIfMissing(string matPath, string shaderPath)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(matPath) != null) return;
            AssetDatabase.ImportAsset(shaderPath, ImportAssetOptions.ForceUpdate);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (shader == null)
            {
                Debug.LogWarning($"[LestingCraft] Shader at '{shaderPath}' not found — material {matPath} not created.");
                return;
            }
            var mat = new Material(shader);
            mat.name = Path.GetFileNameWithoutExtension(matPath);
            AssetDatabase.CreateAsset(mat, matPath);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
        }

        static void RegisterScene()
        {
            // Write EditorBuildSettings.asset directly to disk. AssetDatabase.SaveAssets()
            // may not flush ProjectSettings/EditorBuildSettings.asset reliably during
            // InitializeOnLoad in batch mode, and LoadAssetAtPath returns null for the
            // just-written scene (async import). The YAML references the scene by its
            // serializedFileID (1200000 = scene magic number), which is stable regardless
            // of GUID assignment.
            var buildSettingsYaml =
                "%YAML 1.1\n" +
                "%TAG !u! tag:unity3d.com,2011:\n" +
                "--- !u!129 &12900000\n" +
                "{\n" +
                "  m_Enabled: 1,\n" +
                "  m_Scenes:\n" +
                "    - serializedFileID: 1200000\n" +
                "      isEnabled: 1,\n" +
                "}\n";
            File.WriteAllText("ProjectSettings/EditorBuildSettings.asset", buildSettingsYaml);

            // Also update in-memory state so the editor UI reflects the registration.
            var buildScenes = EditorBuildSettings.scenes;
            bool found = false;
            for (int i = 0; i < buildScenes.Length; i++)
            {
                if (buildScenes[i].path == ScenePath) { found = true; break; }
            }
            if (!found)
            {
                var newList = new System.Collections.Generic.List<EditorBuildSettingsScene>();
                newList.Add(new EditorBuildSettingsScene(ScenePath, true));
                foreach (var s in buildScenes) newList.Add(s);
                EditorBuildSettings.scenes = newList.ToArray();
            }
        }
    }
}
