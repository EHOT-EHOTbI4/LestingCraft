using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;
using System.IO;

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

            // ---- CI screenshot mode ----
            // When launched with --lc-screenshot, auto-start a world, wait for
            // chunks to generate, capture a PNG, then quit. Used by the GitHub
            // Actions workflow to produce a real in-game screenshot artifact.
            if (HasScreenshotArg())
            {
                var runner = new GameObject("ScreenshotRunner");
                runner.AddComponent<ScreenshotRunner>();
            }
        }

        static bool HasScreenshotArg()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--lc-screenshot") return true;
            }
            return false;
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

    // MonoBehaviour runner that captures a screenshot for CI.
    // Needs a MonoBehaviour to use StartCoroutine (static classes can't).
    public class ScreenshotRunner : MonoBehaviour
    {
        IEnumerator ScreenshotRoutine()
        {
            // Wait one frame for scene content to be fully set up.
            yield return null;

            var gm = Object.FindAnyObjectByType<GameManager>();
            var chunks = gm != null ? gm.Chunks : null;

            // Auto-start the game (skip menu).
            if (gm != null)
            {
                gm.StartGame(gm.DefaultSeed);
            }

            // Wait for the world to generate. Poll ChunkCount as a proxy for
            // "world has generated something".
            float wait = 0f;
            const float timeout = 30f;
            while (wait < timeout)
            {
                yield return new WaitForSeconds(0.5f);
                wait += 0.5f;
                if (chunks != null && chunks.ChunkCount > 0)
                {
                    // Give a little extra time for meshing + rendering.
                    if (wait > 4f) break;
                }
            }

            // Extra settle time for rendering to catch up.
            yield return new WaitForSeconds(2f);

            // Capture screenshot to the current working directory (the workflow
            // runs the exe from build/StandaloneWindows64, so the PNG lands there).
            // Uses Texture2D.ReadPixels + EncodeToPNG (core-module APIs) instead of
            // ScreenCapture, which lives in the UnityEngine.ScreenCaptureModule
            // assembly that is not referenced in this project.
            string path = "screenshot.png";
            try
            {
                // Ensure the frame we want is fully presented before reading pixels.
                yield return new WaitForEndOfFrame();

                int width = Screen.width;
                int height = Screen.height;
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                byte[] bytes = tex.EncodeToPNG();
                File.WriteAllBytes(path, bytes);
                Debug.Log("LestingCraft: screenshot captured -> " + path + " (" + width + "x" + height + ", " + bytes.Length + " bytes)");
            }
            catch (System.Exception e)
            {
                Debug.LogError("LestingCraft: screenshot failed -> " + e.Message);
            }

            // Give Unity a frame before quitting.
            yield return new WaitForEndOfFrame();

            Application.Quit();
        }

        void Start()
        {
            StartCoroutine(ScreenshotRoutine());
        }
    }
}
