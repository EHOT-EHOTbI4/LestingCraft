using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace LestingCraft
{
    // Creates all scene content (World, Player, Camera, UI, lighting, Volume, skybox)
    // at runtime when the Main scene loads. This replaces the editor-time
    // BuildSceneContent() which could not run during batch-mode CI because
    // EditorSceneManager.NewScene aborts with a MayUpdate assertion during
    // InitializeOnLoad. Running at runtime (AfterSceneLoad) works identically
    // in the editor and in the built .exe, and needs no script GUIDs in the
    // scene YAML.
    public static class RuntimeBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            // Only run once: if GameManager already exists, the scene content
            // was already created (e.g. re-entering play mode in the editor).
            if (Object.FindAnyObjectByType<GameManager>() != null) return;

            BuildSceneContent();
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
            // GameManager.Awake() already calls DontDestroyOnLoad.
            var gmGo = new GameObject("GameManager");
            var gm = gmGo.AddComponent<GameManager>();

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

            // ---- skybox ----
            var skyboxShader = Shader.Find("Universal Render Pipeline/Skybox/Gradient");
            if (skyboxShader != null)
            {
                var skyboxMat = new Material(skyboxShader) { name = "LC_GradientSkybox" };
                skyboxMat.SetColor("_Tint", new Color(0.45f, 0.62f, 0.90f));
                skyboxMat.SetColor("_Bottom", new Color(0.95f, 0.78f, 0.55f));
                RenderSettings.skybox = skyboxMat;
            }
        }
    }
}
