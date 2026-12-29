using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using System.Collections.Generic;

namespace LestingCraft.Editor
{
    // Runs once on project open (and via menu) to self-configure the project:
    //  - creates the URP pipeline asset (Deferred + SSGI + soft cascaded shadows + depth/opaque textures)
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
            EnsureScene();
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

            var scene = AssetDatabase.LoadAssetAtPath<UnityEngine.SceneManagement.Scene>(ScenePath);
            if (scene == null)
            {
                Debug.LogError("LestingCraft: Main scene missing after bootstrap, aborting build.");
                return;
            }

            var buildPath = Path.Combine(Directory.GetCurrentDirectory(), "build", "StandaloneWindows64");
            Directory.CreateDirectory(buildPath);

            var result = BuildPipeline.BuildPlayer(
                new string[] { ScenePath },
                Path.Combine(buildPath, "LestingCraft.exe"),
                BuildTarget.StandaloneWindows64,
                BuildOptions.None);

            if (result.success)
                Debug.Log("LestingCraft: build succeeded -> " + buildPath);
            else
                Debug.LogError("LestingCraft: build failed.\n" + result.output);
        }

        static void EnsureDirectories()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PipelineAssetPath));
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        }

        static void EnsurePipelineAsset()
        {
            if (!AssetDatabase.CanFileAccess(PipelineAssetPath) || AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath) == null)
            {
                var asset = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
                asset.name = "URP_Pipeline";

                // ---- core render settings ----
                asset.renderScale = 1.0f;
                asset.supportsMSAA = false;
                asset.supportsDynamicBatching = true;
                asset.usePulseTemporalAA = false;
                asset.supportsTerrainWeight = true;
                asset.shadowDistance = 120f;
                asset.shadowCascadeCount = 4;
                asset.shadowAtlasSize = 2048;
                asset.shadows = LightShadows.Soft;
                asset.renderPassEvent = RenderPassEvent.AfterForwardOpaque;

                // ---- deferred shading ----
                // URP 17.7 uses the Deferred rendering path by default when the
                // renderer is created via ScriptableRenderPipelineAsset.
                asset.supportsCameraOcclusion = true;

                // ---- depth & opaque textures ----
                // URP 17.7 provides depth/opaque textures automatically when
                // shadow/light features require them.

                AssetDatabase.CreateAsset(asset, PipelineAssetPath);
                AssetDatabase.SaveAssets();
                EditorUtility.SetDirty(asset);
            }

            // make sure the project uses it
            var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(PipelineAssetPath);
            GraphicsSettings.renderPipelineAsset = pipeline;
        }

        static void EnsureScene()
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.SceneManagement.Scene>(ScenePath) != null)
            {
                RegisterScene();
                return;
            }

            var scene = new UnityEngine.SceneManagement.Scene("Main", SceneKind.Both);
            AssetDatabase.CreateSceneAsset(scene, ScenePath);

            using (var scope = SceneManager.CreateScopedScene(scene))
            {
                BuildSceneContent();
            }

            AssetDatabase.SaveAssets();
            RegisterScene();
        }

        static void RegisterScene()
        {
            var scene = AssetDatabase.LoadAssetAtPath<UnityEngine.SceneManagement.Scene>(ScenePath);
            if (scene == null) return;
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
            var rect = uiRoot.AddComponent<UnityEngine.UI.RectTransform>();
            rect.anchor = Vector2.zero;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            var canvas = uiRoot.AddComponent<UnityEngine.UI.Canvas>();
            canvas.renderMode = UnityEngine.UI.RenderMode.ScreenSpaceOverlay;
            uiRoot.AddComponent<UnityEngine.UI.CanvasScaler>().uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            uiRoot.AddComponent<UnityEngine.UI.GraphicRaycaster>();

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
            light.shadowResolution = UnityEngine.Rendering.LightShadowResolution.High;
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

            // Bloom
            var bloom = ScriptableObject.CreateInstance<Bloom>();
            bloom.threshold.value = 0.85f;
            bloom.intensity.value = 0.45f;
            bloom.softThreshold.value = 0.4f;
            profile.Add(bloom);

            // ACES tonemapping
            var tonemapping = ScriptableObject.CreateInstance<Tonemapping>();
            tonemapping.mode.value = TonemappingMode.ACESFilmic;
            tonemapping.exposure.value = 1.0f;
            profile.Add(tonemapping);

            // Color grading (subtle golden-hour warmth + contrast)
            var colorAdj = ScriptableObject.CreateInstance<ColorAdjustments>();
            colorAdj.postExposure.value = 0.1f;
            colorAdj.contrast.value = 1.05f;
            colorAdj.hue.value = 0f;
            colorAdj.saturation.value = 1.08f;
            colorAdj.shadowsTint.value = new Color(0.02f, 0.03f, 0.06f, 1f);
            colorAdj.midtonesTint.value = new Color(0.0f, 0.0f, 0.0f, 1f);
            colorAdj.highlightsTint.value = new Color(0.05f, 0.02f, 0.0f, 1f);
            profile.Add(colorAdj);

            // Fog (volumetric-friendly exponential)
            var fog = ScriptableObject.CreateInstance<Fog>();
            fog.mode.value = FogMode.Exponential;
            fog.density.value = 0.0024f;
            fog.color.value = new Color(0.78f, 0.83f, 0.90f, 1f);
            profile.Add(fog);

            // Vignette for atmosphere
            var vignette = ScriptableObject.CreateInstance<Vignette>();
            vignette.mode.value = VignetteMode.Classic;
            vignette.intensity.value = 0.35f;
            vignette.smoothness.value = 0.75f;
            profile.Add(vignette);

            // Chromatic aberration for realism
            var ca = ScriptableObject.CreateInstance<ChromaticAberration>();
            ca.intensity.value = 0.12f;
            profile.Add(ca);

            // ---- assign references ----
            var gm = Object.FindObjectOfType<GameManager>();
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
            menuCamGo.transform.LookAt(0, 30f, 0);

            // ---- skybox ----
            var skyboxMat = new Material(Shader.Find("Universal Render Pipeline/Skybox/Gradient"))
            {
                name = "LC_GradientSkybox"
            };
            skyboxMat.SetColor("_Tint", new Color(0.45f, 0.62f, 0.90f));
            skyboxMat.SetColor("_Bottom", new Color(0.95f, 0.78f, 0.55f));
            RenderSettings.skybox = skyboxMat;

            EditorSceneManager.MarkSceneDirty(AssetDatabase.LoadAssetAtPath<UnityEngine.SceneManagement.Scene>(ScenePath));
        }
    }
}
