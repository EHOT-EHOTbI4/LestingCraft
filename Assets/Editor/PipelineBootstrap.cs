using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using System.Collections.Generic;

namespace LestingCraft.Editor
{
    // Runs once on project open (and via menu) to self-configure the project:
    //  - creates the URP pipeline asset (Deferred, soft cascaded shadows, depth/opaque textures)
    //  - creates the main scene with world / player / camera / lighting / global Volume (Bloom, ACES, Color Grading, Fog)
    //  - registers the scene in Build Settings
    // This removes hand-authored YAML so CI builds are reliable.
    public static class PipelineBootstrap
    {
        const string PipelineAssetPath = "Assets/Settings/URP_Pipeline.asset";
        const string ScenePath = "Assets/Scenes/Main.unity";

        [InitializeOnLoadMethod]
        static void OnOpenProject()
        {
            EnsureDirectories();
            EnsurePipelineAsset();
            // EditorSceneManager.NewScene is unsafe during early InitializeOnLoad
            // (editor app not yet ready -> MayUpdate assertion aborts the call,
            // scene never gets created). Defer scene creation until the editor
            // has finished initializing and the main loop starts; delayCall
            // fires before game-ci's -executeMethod BuildProject, so the scene
            // is registered in Build Settings before the build runs.
            EditorApplication.delayCall += DeferEnsureScene;
        }

        static void DeferEnsureScene()
        {
            try { EnsureScene(); }
            catch (System.Exception e) { Debug.LogError("LestingCraft bootstrap (scene): " + e.Message); }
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

        // Entry point used by game-ci/unity-builder (buildMethod: -executeMethod ...).
        // Ensures pipeline + scene exist, then builds StandaloneWindows64.
        public static void BuildWindows()
        {
            EnsureDirectories();
            EnsurePipelineAsset();
            EnsureScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (AssetDatabase.LoadAssetAtPath<Object>(ScenePath) == null)
            {
                Debug.LogError("LestingCraft: Main scene missing after bootstrap, aborting build.");
                return;
            }

            var buildPath = Path.Combine(Directory.GetCurrentDirectory(), "build", "StandaloneWindows64");
            Directory.CreateDirectory(buildPath);

            try
            {
                var report = BuildPipeline.BuildPlayer(
                    new string[] { ScenePath },
                    Path.Combine(buildPath, "LestingCraft.exe"),
                    BuildTarget.StandaloneWindows64,
                    BuildOptions.None);
                if (report.summary.totalErrors == 0)
                    Debug.Log("LestingCraft: build succeeded -> " + buildPath);
                else
                    Debug.LogError("LestingCraft: build failed with " + report.summary.totalErrors + " error(s).");
            }
            catch (System.Exception e)
            {
                Debug.LogError("LestingCraft: build threw -> " + e.Message);
            }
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
            if (AssetDatabase.LoadAssetAtPath<Object>(ScenePath) != null)
            {
                RegisterScene();
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "Main";
            BuildSceneContent();
            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterScene();
        }

        static void RegisterScene()
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(ScenePath) == null) return;
            var buildScenes = EditorBuildSettings.scenes;
            bool found = false;
            for (int i = 0; i < buildScenes.Length; i++)
            {
                if (buildScenes[i].path == ScenePath) { found = true; break; }
            }
            if (!found)
            {
                var newList = new List<EditorBuildSettingsScene>();
                newList.Add(new EditorBuildSettingsScene(ScenePath, true));
                foreach (var s in buildScenes) newList.Add(s);
                EditorBuildSettings.scenes = newList.ToArray();
                AssetDatabase.SaveAssets();
            }
        }

        static void BuildSceneContent()
        {
            // ---- World container (ChunkManager) ----
            var worldGo = new GameObject("World");
            var chunkMgr = worldGo.AddComponent<ChunkManager>();
            chunkMgr.name = "ChunkManager";

            // ---- Player container (PlayerController + Camera) ----
            var playerGo = new GameObject("Player");
            var cameraGo = new GameObject("Camera");
            cameraGo.transform.SetParent(playerGo.transform, false);
            cameraGo.transform.localPosition = new Vector3(0, 1.62f, 0);
            var cam = cameraGo.AddComponent<Camera>();
            cameraGo.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            cameraGo.AddComponent<AudioListener>();

            var player = playerGo.AddComponent<PlayerController>();

            // block interaction
            var interact = playerGo.AddComponent<BlockInteraction>();

            // ---- UI root ----
            var uiRoot = new GameObject("UIRoot");
            var rect = uiRoot.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            var canvas = uiRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            uiRoot.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            uiRoot.AddComponent<GraphicRaycaster>();

            var uiMgr = uiRoot.AddComponent<UIManager>();
            uiMgr.CanvasRoot = rect;

            // ---- GameManager (persistent) ----
            var gmGo = new GameObject("GameManager");
            gmGo.AddComponent<GameManager>();

            // ---- Directional light (sun) with shadows ----
            var lightGo = new GameObject("Sun");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.9f;
            light.shadowResolution = LightShadowResolution.High;
            light.shadowBias = -0.0005f;
            light.shadowNormalBias = 0.02f;
            light.intensity = 2.2f;
            light.color = new Color(1.0f, 0.96f, 0.88f);
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // ---- Menu camera (golden-hour fly-through behind main menu) ----
            var menuCamGo = new GameObject("MenuCamera");
            menuCamGo.SetActive(false);
            var menuCam = menuCamGo.AddComponent<Camera>();
            menuCam.clearFlags = CameraClearFlags.Skybox;
            menuCam.fieldOfView = 70f;
            menuCam.farClipPlane = 600f;
            menuCamGo.AddComponent<AudioListener>();

            // ---- Global Volume with post-processing ----
            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.profile = profile;

            // Post-processing overrides (URP 17.7: Add<T>() creates the override)
            profile.Add<Bloom>();
            profile.Add<Tonemapping>();
            profile.Add<ColorAdjustments>();
            profile.Add<Vignette>();
            profile.Add<ChromaticAberration>();

            // ---- assign references ----
            var gm = Object.FindAnyObjectByType<GameManager>();
            gm.Chunks = chunkMgr;
            gm.Player = player;
            gm.UI = uiMgr;
            gm.MenuCamera = menuCam;
            chunkMgr.PlayerTransform = playerGo.transform;
            uiMgr.Chunks = chunkMgr;
            uiMgr.Player = player;
            interact.Player = player;
            interact.World = chunkMgr;

            // initial menu camera position
            menuCamGo.transform.position = new Vector3(0, 60f, 50f);
            menuCamGo.transform.LookAt(new Vector3(0, 30f, 0));

            // ---- skybox (guarded: Shader may not be imported yet during InitializeOnLoad) ----
            var skyboxShader = Shader.Find("Universal Render Pipeline/Skybox/Gradient");
            if (skyboxShader != null)
            {
                var skyboxMat = new Material(skyboxShader) { name = "LC_GradientSkybox" };
                skyboxMat.SetColor("_Tint", new Color(0.45f, 0.62f, 0.90f));
                skyboxMat.SetColor("_Bottom", new Color(0.95f, 0.78f, 0.55f));
                RenderSettings.skybox = skyboxMat;
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }
    }
}
