using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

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

            bool screenshotMode = HasScreenshotArg();
            if (screenshotMode)
            {
                ChunkManager.EnableMeshDiagnostics = true;
                // CI launches the player without a focused console window.
                // Without this, Unity can throttle rendering and retain an old
                // canvas frame even though the UI state has already changed.
                Application.runInBackground = true;
            }
            BuildSceneContent();

            // ---- CI screenshot mode ----
            // When launched with --lc-screenshot, auto-start a world, wait for
            // chunks to generate, capture a PNG, then quit. Used by the GitHub
            // Actions workflow to produce a real in-game screenshot artifact.
            if (screenshotMode)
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
            cameraGo.AddComponent<AudioListener>();
            cameraGo.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            cam.enabled = false; // GameManager enables exactly one camera by state

            var player = playerGo.AddComponent<PlayerController>();
            player.PlayerCamera = cam;

            // block interaction and survival components
            var interact = playerGo.AddComponent<BlockInteraction>();
            interact.PlayerCamera = cam;
            var survival = playerGo.AddComponent<PlayerSurvival>();
            survival.Player = player;
            var profile = playerGo.AddComponent<PlayerProfile>();
            var avatar = playerGo.AddComponent<PlayerAvatar>();
            avatar.Player = player;
            avatar.Interaction = interact;
            avatar.Survival = survival;
            avatar.PlayerCamera = cam;
            var nickname = playerGo.AddComponent<PlayerNickname>();
            nickname.Profile = profile;
            nickname.Player = player;
            nickname.PlayerCamera = cam;

            var audioGo = new GameObject("GameAudio");
            audioGo.AddComponent<GameAudio>();
            var drops = worldGo.AddComponent<DropManager>();
            drops.World = chunkMgr;
            drops.Player = player;
            var furnaces = worldGo.AddComponent<FurnaceManager>();

            // ---- UI root ----
            // Keep the UI inactive until all references have been assigned.
            // UIManager builds its hierarchy in Awake, so activating it too
            // early would leave CanvasRoot null.
            var uiRoot = new GameObject("UIRoot", typeof(RectTransform));
            uiRoot.SetActive(false);
            var rect = uiRoot.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            var canvas = uiRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var uiScaler = uiRoot.AddComponent<CanvasScaler>();
            uiScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            uiScaler.referenceResolution = new Vector2(1280f, 720f);
            uiScaler.matchWidthOrHeight = 0.5f;
            uiRoot.AddComponent<GraphicRaycaster>();
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var eventSystemGo = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }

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
            // Keep cast shadows readable without turning shaded voxel sides
            // into black patches; the shader supplies additional sky fill.
            light.shadowStrength = 0.60f;
            light.shadowResolution = LightShadowResolution.High;
            // Positive depth bias and a texel-scaled normal bias prevent the
            // voxel surfaces from shadowing themselves. Negative/near-zero
            // values produce severe acne on large greedy-meshed faces.
            light.shadowBias = 0.08f;
            light.shadowNormalBias = 0.65f;
            light.intensity = 1.15f;
            // Layer 31 is reserved for the isolated inventory studio. Excluding
            // it here prevents the world sun from flattening the preview's
            // dedicated key/fill/rim lighting and shadows.
            light.cullingMask = ~(1 << 31);
            light.color = new Color(1.0f, 0.98f, 0.95f);
            // Keep the sun behind the CI camera's left shoulder. The capture
            // looks toward +X, so the visible -X faces receive direct light.
            lightGo.transform.rotation = Quaternion.Euler(48f, 145f, 0f);

            // ---- Menu camera (golden-hour fly-through behind main menu) ----
            var menuCamGo = new GameObject("MenuCamera");
            var menuCam = menuCamGo.AddComponent<Camera>();
            menuCam.clearFlags = CameraClearFlags.Skybox;
            menuCam.fieldOfView = 70f;
            menuCam.farClipPlane = 600f;
            menuCam.enabled = false;

            // ---- Global Volume with post-processing ----
            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            var volumeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.profile = volumeProfile;

            // Post-processing overrides (URP 17.7: Add<T>() creates the override)
            var bloom = volumeProfile.Add<Bloom>();
            var tonemapping = volumeProfile.Add<Tonemapping>();
            var colorAdjustments = volumeProfile.Add<ColorAdjustments>();
            var vignette = volumeProfile.Add<Vignette>();
            var chromaticAberration = volumeProfile.Add<ChromaticAberration>();

            if (bloom != null)
            {
                bloom.active = true;
                bloom.threshold.value = 1.15f;
                bloom.intensity.value = 0.08f;
                bloom.scatter.value = 0.65f;
            }
            if (tonemapping != null)
            {
                tonemapping.active = true;
                tonemapping.mode.value = TonemappingMode.ACES;
            }
            if (colorAdjustments != null)
            {
                colorAdjustments.active = true;
                colorAdjustments.postExposure.value = -0.25f;
                colorAdjustments.saturation.value = 1.0f;
                colorAdjustments.contrast.value = 4f;
            }
            if (vignette != null)
            {
                vignette.active = true;
                vignette.intensity.value = 0.08f;
            }
            if (chromaticAberration != null)
            {
                chromaticAberration.active = true;
                chromaticAberration.intensity.value = 0.008f;
            }

            // ---- assign references ----
            gm.Chunks = chunkMgr;
            gm.Player = player;
            gm.UI = uiMgr;
            gm.MenuCamera = menuCam;
            furnaces.Game = gm;
            var save = gmGo.AddComponent<SaveSystem>();
            save.Game = gm;
            gm.Save = save;
            chunkMgr.PlayerTransform = playerGo.transform;
            uiMgr.Chunks = chunkMgr;
            uiMgr.Player = player;
            interact.Player = player;
            interact.World = chunkMgr;
            cam.GetUniversalAdditionalCameraData().volumeLayerMask = ~0;
            menuCam.GetUniversalAdditionalCameraData().volumeLayerMask = ~0;

            // Activate UI only after CanvasRoot, Chunks and Player are wired.
            uiRoot.SetActive(true);

            // Gameplay UI has its own overlay canvas so the original menu
            // system remains independent from inventory/crafting/chat panels.
            var gameplayUIRoot = new GameObject("GameplayUIRoot", typeof(RectTransform));
            gameplayUIRoot.SetActive(false);
            var gameplayRect = (RectTransform)gameplayUIRoot.transform;
            gameplayRect.anchorMin = Vector2.zero;
            gameplayRect.anchorMax = Vector2.one;
            gameplayRect.pivot = Vector2.zero;
            gameplayRect.sizeDelta = Vector2.zero;
            var gameplayCanvas = gameplayUIRoot.AddComponent<Canvas>();
            gameplayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            gameplayCanvas.sortingOrder = 10;
            var gameplayScaler = gameplayUIRoot.AddComponent<CanvasScaler>();
            gameplayScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            gameplayScaler.referenceResolution = new Vector2(1280f, 720f);
            gameplayScaler.matchWidthOrHeight = 0.5f;
            gameplayUIRoot.AddComponent<GraphicRaycaster>();
            var gameplayUI = gameplayUIRoot.AddComponent<GameplayUIManager>();
            gameplayUI.CanvasRoot = gameplayRect;
            gameplayUI.Game = gm;
            gameplayUI.Player = player;
            gameplayUI.Interaction = interact;
            gm.GameplayUI = gameplayUI;
            gameplayUIRoot.SetActive(true);

            // initial menu camera position
            menuCamGo.transform.position = new Vector3(0, 60f, 50f);
            menuCamGo.transform.LookAt(new Vector3(0, 30f, 0));

            // ---- skybox ----
            // Use the CC0 partly-cloudy panorama through a small URP skybox
            // shader. The serialized fallback material keeps the shader alive
            // in stripped standalone builds.
            Material skyboxMat = null;
            var skyboxShader = Shader.Find("LestingCraft/Skybox/PartlyCloudy");
            if (skyboxShader != null)
                skyboxMat = new Material(skyboxShader) { name = "LC_PartlyCloudySkybox" };
            else
            {
                var fallbackSky = Resources.Load<Material>("LC/Mat_Sky");
                if (fallbackSky != null)
                {
                    skyboxMat = Object.Instantiate(fallbackSky);
                    skyboxMat.name = "LC_PartlyCloudySkybox";
                }
            }
            if (skyboxMat != null)
            {
                var skyTexture = Resources.Load<Texture2D>("Textures/Sky/partly_cloudy");
                if (skyTexture != null) skyboxMat.SetTexture("_SkyTexture", skyTexture);
                skyboxMat.SetColor("_HorizonColor", new Color(0.68f, 0.78f, 0.88f, 1f));
                RenderSettings.skybox = skyboxMat;
            }

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.43f, 0.56f);
            RenderSettings.ambientIntensity = 0.25f;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.68f, 0.78f, 0.88f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0018f;
        }
    }

    // MonoBehaviour runner that captures a screenshot for CI.
    // Needs a MonoBehaviour to use StartCoroutine (static classes can't).
    public class ScreenshotRunner : MonoBehaviour
    {
        bool _lastUICaptureOk;
        bool _inventoryEquipmentOk = true;
        Camera _uiCaptureCamera;

        // This point is deliberately selected from the deterministic height
        // field: it has a dry foreground, nearby water and high terrain in the
        // same view. It is a CI camera location, not a gameplay mechanic.
        const float ViewX = 100f;
        const float ViewZ = -102f;

        IEnumerator ScreenshotRoutine()
        {
            yield return null;
            var gm = Object.FindAnyObjectByType<GameManager>();
            var chunks = gm != null ? gm.Chunks : null;
            if (gm == null || chunks == null || gm.Player == null)
            {
                File.WriteAllText("screenshot_status.txt", "FAIL missing GameManager, ChunkManager or Player");
                Application.Quit(1);
                yield break;
            }

            var logicFailures = SurvivalLogicTests.Run();
            File.WriteAllText("survival_selftest.txt", logicFailures.Count == 0
                ? "OK inventory, crafting, mining, survival and serialization checks passed"
                : "FAIL " + string.Join(" | ", logicFailures.ToArray()));
            if (logicFailures.Count > 0)
            {
                File.WriteAllText("screenshot_status.txt", "FAIL survival logic self tests");
                Application.Quit(1);
                yield break;
            }

            bool uiCapturesOk = true;
            File.WriteAllText("ui_capture_state.txt", "");
            var menuUI = Object.FindAnyObjectByType<UIManager>();
            if (menuUI != null)
            {
                menuUI.ShowMainMenu();
                yield return new WaitForSecondsRealtime(0.5f);
                Canvas.ForceUpdateCanvases();
                yield return CaptureUIFrame("screenshot_main_menu.png");
                uiCapturesOk &= _lastUICaptureOk;
                menuUI.ShowSettings(false);
                if (!menuUI.SettingsVisible) uiCapturesOk = false;
                yield return new WaitForSecondsRealtime(0.3f);
                Canvas.ForceUpdateCanvases();
                yield return CaptureUIFrame("screenshot_settings.png");
                uiCapturesOk &= _lastUICaptureOk;
                menuUI.HideSettings();
                if (menuUI.SettingsVisible) uiCapturesOk = false;
                yield return new WaitForSecondsRealtime(0.3f);
            }
            else uiCapturesOk = false;

            // A slightly larger CI-only streaming radius gives the overview a
            // meaningful landscape while normal gameplay keeps ViewDistance=6.
            gm.StartGame(gm.DefaultSeed);
            // Keep the CI player frozen while the world streams and while
            // individual panels are being captured. ClosePanels briefly
            // resumes the player, so restore UIOpen before every yield below.
            gm.SetUIOpen(true);
            // StartGame starts the menu/HUD fades. Capture only after those
            // transitions have finished; otherwise the first UI frame can be
            // recorded halfway through the transition in a standalone player.
            yield return new WaitForSecondsRealtime(0.5f);
            Canvas.ForceUpdateCanvases();
            var gameplayUI = Object.FindAnyObjectByType<GameplayUIManager>();
            List<string> uiFailures;
            try
            {
                // The component is created on an initially inactive root. Do
                // not rely on Start ordering in a standalone player.
                if (gameplayUI != null) gameplayUI.EnsureInitialized();
                uiFailures = gameplayUI != null ? gameplayUI.RuntimeSmokeTest() : new List<string> { "GameplayUIManager is missing" };
            }
            catch (System.Exception e)
            {
                uiFailures = new List<string> { "UI initialization failed: " + e };
            }
            File.WriteAllText("survival_ui_selftest.txt", uiFailures.Count == 0
                ? "OK gameplay panels, slots, crafting grid and panel state transitions"
                : "FAIL " + string.Join(" | ", uiFailures.ToArray()));
            if (uiFailures.Count > 0)
            {
                File.WriteAllText("screenshot_status.txt", "FAIL survival UI self tests");
                Application.Quit(1);
                yield break;
            }
            gm.SetUIOpen(true);
            if (gameplayUI != null)
            {
                // UI acceptance captures need a terrain view too. Use the
                // menu camera as a stable CI camera while the player is paused
                // or a gameplay panel temporarily releases the cursor.
                float uiWorldWait = 0f;
                while (!gm.WorldReady && uiWorldWait < 10f)
                {
                    yield return new WaitForSecondsRealtime(0.5f);
                    uiWorldWait += 0.5f;
                }
                var playerCamera = gm.Player.ActiveCamera;
                var uiCamera = gm.MenuCamera != null ? gm.MenuCamera : playerCamera;
                _uiCaptureCamera = uiCamera;
                if (uiCamera != null)
                {
                    if (gm.MenuCamera != null && playerCamera != null) playerCamera.enabled = false;
                    // SetCameraMode(false) also deactivates MenuCamera's
                    // GameObject. Enabling the component alone is not enough.
                    uiCamera.gameObject.SetActive(true);
                    uiCamera.enabled = true;
                    Vector3 uiSpawn = gm.Player.transform.position;
                    int uiSurface = chunks.GetSurfaceHeight(Mathf.FloorToInt(uiSpawn.x), Mathf.FloorToInt(uiSpawn.z));
                    float uiEyeY = uiSurface > 0 ? uiSurface + 1.62f : uiSpawn.y + 1.62f;
                    Vector3 uiPosition = new Vector3(uiSpawn.x, uiEyeY, uiSpawn.z);
                    uiCamera.transform.position = uiPosition;
                    uiCamera.transform.LookAt(new Vector3(uiSpawn.x + 32f, uiEyeY - 5f, uiSpawn.z - 24f));
                    if (playerCamera != null && playerCamera != uiCamera)
                    {
                        playerCamera.transform.position = uiPosition;
                        playerCamera.transform.rotation = uiCamera.transform.rotation;
                    }
                }
                else uiCapturesOk = false;

                gameplayUI.OpenInventory();
                yield return WaitForUIRender();
                yield return CaptureUIFrame("screenshot_survival_inventory.png");
                uiCapturesOk &= _lastUICaptureOk;
                File.AppendAllText("ui_capture_state.txt", "inventory " + gameplayUI.RuntimeStateDiagnostic() + "\n");
                yield return CaptureInventoryArmor(gameplayUI);
                uiCapturesOk &= _inventoryEquipmentOk;
                gameplayUI.ClosePanels();
                gm.SetUIOpen(true);
                yield return WaitForUIRender();

                gameplayUI.OpenCrafting();
                yield return WaitForUIRender();
                yield return CaptureUIFrame("screenshot_survival_crafting.png");
                uiCapturesOk &= _lastUICaptureOk;
                File.AppendAllText("ui_capture_state.txt", "crafting " + gameplayUI.RuntimeStateDiagnostic() + "\n");
                gameplayUI.ClosePanels();
                gm.SetUIOpen(true);
                yield return WaitForUIRender();

                if (gm.Chat != null)
                    gm.Chat.TrySendLocal("Проверка чата: Привет, мир! → ✓ — ×", "CI");
                gameplayUI.OpenChat();
                yield return WaitForUIRender();
                yield return CaptureUIFrame("screenshot_survival_chat.png");
                uiCapturesOk &= _lastUICaptureOk;
                File.AppendAllText("ui_capture_state.txt", "chat " + gameplayUI.RuntimeStateDiagnostic() + "\n");
                gameplayUI.ClosePanels();
                gm.SetUIOpen(true);
                yield return WaitForUIRender();

                // Capture pause last so CaptureBlur cannot leave a render
                // target or an old canvas frame in the preceding UI captures.
                gm.Pause();
                yield return WaitForUIRender();
                yield return CaptureUIFrame("screenshot_pause.png");
                uiCapturesOk &= _lastUICaptureOk;
                File.AppendAllText("ui_capture_state.txt", "pause " + gameplayUI.RuntimeStateDiagnostic() + "\n");
                gm.Resume();
                gm.SetUIOpen(true);
                yield return WaitForUIRender();
            }
            if (!uiCapturesOk)
            {
                File.WriteAllText("screenshot_status.txt", "FAIL survival UI screenshots");
                Application.Quit(1);
                yield break;
            }
            // Gameplay UI and avatar are intentionally excluded from world
            // acceptance captures; they are tested separately above.
            if (gameplayUI != null && gameplayUI.CanvasRoot != null) gameplayUI.CanvasRoot.gameObject.SetActive(false);
            var avatar = gm.Player.GetComponent<PlayerAvatar>();
            if (avatar != null) avatar.SetDiagnosticHidden(true);
            var nickname = gm.Player.GetComponent<PlayerNickname>();
            if (nickname != null) nickname.SetDiagnosticHidden(true);
            // The menu may already have streamed a background world around the
            // origin. Clear it before moving the CI camera to the scenic coast.
            chunks.ResetWorld();
            chunks.ViewDistance = 7;
            Vector3 spawn = chunks.FindSpawnPosition(ViewX, ViewZ);
            float viewX = spawn.x;
            float viewZ = spawn.z;
            gm.Player.Paused = true;
            gm.Player.transform.position = spawn;

            int centerCX = ChunkManager.WorldXToChunk(viewX);
            int centerCZ = ChunkManager.WorldZToChunk(viewZ);
            float wait = 0f;
            bool ready = false;
            while (wait < 100f)
            {
                yield return new WaitForSeconds(0.5f);
                wait += 0.5f;
                if (AreMeshed(chunks, centerCX, centerCZ, 3))
                {
                    ready = true;
                    if (wait >= 6f) break;
                }
            }
            // Let the remaining nearby chunks finish while streaming is still
            // active; the overview should not be a tiny isolated patch.
            if (ready) yield return new WaitForSeconds(4f);

            if (Screen.width <= 0 || Screen.height <= 0)
            {
                Screen.SetResolution(1280, 720, true);
                yield return new WaitForEndOfFrame();
            }

            // Freeze streaming and animation only after the world has had time
            // to settle. Every subsequent frame then shows the same geometry.
            chunks.WriteRenderAudit();
            chunks.enabled = false;
            Time.timeScale = 0f;
            var cam = gm.Player.ActiveCamera != null ? gm.Player.ActiveCamera : gm.Player.PlayerCamera;
            if (cam == null)
            {
                File.WriteAllText("screenshot_status.txt", "FAIL active camera is missing");
                Application.Quit(1);
                yield break;
            }
            cam.enabled = true;
            if (gm.MenuCamera != null) gm.MenuCamera.enabled = false;
            var ui = Object.FindAnyObjectByType<UIManager>();
            if (ui != null && ui.CanvasRoot != null) ui.CanvasRoot.gameObject.SetActive(false);

            int centerSurface = chunks.GetSurfaceHeight(Mathf.FloorToInt(viewX), Mathf.FloorToInt(viewZ));
            float eyeY = centerSurface > 0 ? centerSurface + 1.62f : spawn.y + 1.62f;
            eyeY = Mathf.Max(eyeY, Constants.SeaLevel + 2.2f);

            // 1. Gameplay-height view: the image a player actually sees.
            cam.transform.position = new Vector3(viewX, eyeY, viewZ);
            cam.transform.LookAt(new Vector3(viewX + 32f, Constants.SeaLevel + 8f, viewZ - 24f));
            Vector3 mainCameraPosition = cam.transform.position;
            int mainCameraBlock = chunks.GetBlock(
                Mathf.FloorToInt(mainCameraPosition.x),
                Mathf.FloorToInt(mainCameraPosition.y),
                Mathf.FloorToInt(mainCameraPosition.z));
            // Warm up shader/pipeline compilation before sampling. The median
            // is more useful than the first eight frames after a camera move.
            for (int frame = 0; frame < 8; frame++) yield return new WaitForEndOfFrame();
            float[] frameSamples = new float[16];
            float frameSampleTotal = 0f;
            for (int frame = 0; frame < frameSamples.Length; frame++)
            {
                float frameWatchStart = Time.realtimeSinceStartup;
                yield return new WaitForEndOfFrame();
                float sample = (Time.realtimeSinceStartup - frameWatchStart) * 1000f;
                frameSamples[frame] = sample;
                frameSampleTotal += sample;
            }
            float frameMillisecondsAverage = frameSampleTotal / frameSamples.Length;
            System.Array.Sort(frameSamples);
            float frameMilliseconds = (frameSamples[7] + frameSamples[8]) * 0.5f;
            chunks.WritePerformanceAudit(frameMilliseconds, frameMillisecondsAverage);
            bool mainCapture = CaptureFrame("screenshot.png", chunks, cam);

            // Temporary visual isolation captures. These are diagnostic evidence,
            // not replacements for the three acceptance screenshots.
            var sun = Object.FindAnyObjectByType<Light>();
            LightShadows oldSunShadows = sun != null ? sun.shadows : LightShadows.None;
            if (sun != null) sun.shadows = LightShadows.None;
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            CaptureFrame("screenshot_noshadow.png", chunks, cam);
            if (sun != null) sun.shadows = oldSunShadows;

            // Lighting diagnostics use the same full scene and camera. They
            // distinguish a missing shadow map from a lighting/color-grade
            // problem without changing the acceptance screenshot.
            var opaqueForLight = chunks.OpaqueMaterial;
            var leafForLight = chunks.LeafMaterial;
            float oldOpaqueLightMode = opaqueForLight != null && opaqueForLight.HasProperty("_DiagnosticMode")
                ? opaqueForLight.GetFloat("_DiagnosticMode") : 0f;
            float oldLeafLightMode = leafForLight != null && leafForLight.HasProperty("_DiagnosticMode")
                ? leafForLight.GetFloat("_DiagnosticMode") : 0f;

            // Isolate terrain albedo before lighting and before the biome tint.
            // Leaves are constant-colored so they cannot hide the ground with
            // their own texture or lighting in this diagnostic frame.
            if (opaqueForLight != null) opaqueForLight.SetFloat("_DiagnosticMode", 1f);
            if (leafForLight != null) leafForLight.SetFloat("_DiagnosticMode", 7f);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            CaptureFrame("diagnostic_terrain_albedo.png", chunks, cam);
            if (opaqueForLight != null) opaqueForLight.SetFloat("_DiagnosticMode", oldOpaqueLightMode);
            if (leafForLight != null) leafForLight.SetFloat("_DiagnosticMode", oldLeafLightMode);
            yield return new WaitForEndOfFrame();

            if (opaqueForLight != null) opaqueForLight.SetFloat("_DiagnosticMode", 4f);
            if (leafForLight != null) leafForLight.SetFloat("_DiagnosticMode", 4f);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            CaptureFrame("diagnostic_light_shadow.png", chunks, cam);
            if (opaqueForLight != null) opaqueForLight.SetFloat("_DiagnosticMode", 6f);
            if (leafForLight != null) leafForLight.SetFloat("_DiagnosticMode", 6f);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            CaptureFrame("diagnostic_light_ndotl.png", chunks, cam);

            // Normal and AO captures make the tangent-frame and texture-AO
            // checks visible in the same camera/settings as the light tests.
            if (opaqueForLight != null) opaqueForLight.SetFloat("_DiagnosticMode", 3f);
            if (leafForLight != null) leafForLight.SetFloat("_DiagnosticMode", 3f);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            CaptureFrame("diagnostic_light_normal.png", chunks, cam);
            if (opaqueForLight != null) opaqueForLight.SetFloat("_DiagnosticMode", 10f);
            if (leafForLight != null) leafForLight.SetFloat("_DiagnosticMode", 10f);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            CaptureFrame("diagnostic_light_ao.png", chunks, cam);
            if (opaqueForLight != null) opaqueForLight.SetFloat("_DiagnosticMode", oldOpaqueLightMode);
            if (leafForLight != null) leafForLight.SetFloat("_DiagnosticMode", oldLeafLightMode);
            yield return new WaitForEndOfFrame();

            var leafRenderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            var leafStates = new bool[leafRenderers.Length];
            for (int i = 0; i < leafRenderers.Length; i++)
            {
                leafStates[i] = leafRenderers[i].enabled;
                if (leafRenderers[i].name == "Leaves") leafRenderers[i].enabled = false;
            }
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            CaptureFrame("screenshot_noleaves.png", chunks, cam);
            for (int i = 0; i < leafRenderers.Length; i++) leafRenderers[i].enabled = leafStates[i];
            yield return new WaitForEndOfFrame();

            if (chunks.LeafMaterial != null)
            {
                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 24f);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                CaptureFrame("screenshot_treeleaves.png", chunks, cam);
                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 25f);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                CaptureFrame("screenshot_grounddetails.png", chunks, cam);
                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 0f);
                yield return new WaitForEndOfFrame();
            }

            // Isolate the remaining leaf-path failure modes in one capture run.
            // Mode 7 is a constant color, while moving the cutout range away
            // from the detail slices shows every leaf quad without alpha clip.
            if (chunks.LeafMaterial != null)
            {
                chunks.LeafMaterial.SetFloat("_WindStrength", 0f);
                chunks.LeafMaterial.SetFloat("_CutoutMinSlice", 1000f);
                chunks.LeafMaterial.SetFloat("_CutoutMaxSlice", 1001f);
                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 7f);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                CaptureFrame("diagnostic_leaf_constant_noclip.png", chunks, cam);

                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 1f);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                CaptureFrame("diagnostic_leaf_albedo_noclip.png", chunks, cam);

                chunks.LeafMaterial.SetFloat("_CutoutMinSlice", 38f);
                chunks.LeafMaterial.SetFloat("_CutoutMaxSlice", (float)BlockType.Bush);
                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 7f);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                CaptureFrame("diagnostic_leaf_constant_cutout.png", chunks, cam);

                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 26f);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                CaptureFrame("diagnostic_tree_constant.png", chunks, cam);

                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 29f);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                CaptureFrame("diagnostic_tree_slice.png", chunks, cam);

                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 0f);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                CaptureFrame("diagnostic_leaf_nowind.png", chunks, cam);

                var leafShadowStates = new ShadowCastingMode[leafRenderers.Length];
                for (int i = 0; i < leafRenderers.Length; i++)
                {
                    if (leafRenderers[i].name != "Leaves") continue;
                    leafShadowStates[i] = leafRenderers[i].shadowCastingMode;
                    leafRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
                }
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                CaptureFrame("diagnostic_leaf_nocasters.png", chunks, cam);
                for (int i = 0; i < leafRenderers.Length; i++)
                    if (leafRenderers[i].name == "Leaves") leafRenderers[i].shadowCastingMode = leafShadowStates[i];
                chunks.LeafMaterial.SetFloat("_WindStrength", 0.35f);
                yield return new WaitForEndOfFrame();
            }
            DumpLeafTextureSlices(chunks.LeafMaterial);

            // Compare the same tree-only frame with and without terrain. This
            // is Unity evidence for geometry/depth interaction, not an offline
            // projection or a substitute for the acceptance screenshots.
            if (chunks.LeafMaterial != null)
                yield return StartCoroutine(CaptureTerrainIsolation(chunks, cam));

            // A close-up of a known oak on the deterministic CI map makes the
            // crown and trunk transition inspectable without replacing the
            // full-scene acceptance capture.
            bool oakCloseup = false;
            Vector3 oldClosePosition = cam.transform.position;
            Quaternion oldCloseRotation = cam.transform.rotation;
            int expectedOakX = Mathf.FloorToInt(viewX) + 6;
            int expectedOakZ = Mathf.FloorToInt(viewZ) + 6;
            int oakX = expectedOakX;
            int oakZ = expectedOakZ;
            int oakBase = -1;
            int oakTop = -1;
            // The deterministic CI map has an oak at (106,-96) for this view.
            // Search a small neighbourhood as a safeguard, and find the actual
            // trunk instead of using GetSurfaceHeight, which also counts the
            // crown and would aim the diagnostic camera at the sky.
            for (int radius = 0; radius <= 4 && oakBase < 0; radius++)
                for (int ox = -radius; ox <= radius && oakBase < 0; ox++)
                    for (int oz = -radius; oz <= radius && oakBase < 0; oz++)
                    {
                        if (radius > 0 && System.Math.Abs(ox) != radius && System.Math.Abs(oz) != radius) continue;
                        int candidateX = expectedOakX + ox;
                        int candidateZ = expectedOakZ + oz;
                        for (int y = Constants.SeaLevel + 2; y <= 110; y++)
                        {
                            if (chunks.GetBlock(candidateX, y, candidateZ) != (byte)BlockType.OakWood ||
                                chunks.GetBlock(candidateX, y - 1, candidateZ) == (byte)BlockType.OakWood) continue;
                            int top = y;
                            while (top < 140 && chunks.GetBlock(candidateX, top + 1, candidateZ) == (byte)BlockType.OakWood)
                                top++;
                            int trunkHeight = top - y + 1;
                            if (trunkHeight < 6 || trunkHeight > 8) continue;
                            bool hasOakLeaves = false;
                            for (int dy = -1; dy <= 3 && !hasOakLeaves; dy++)
                                for (int dx = -1; dx <= 1 && !hasOakLeaves; dx++)
                                    for (int dz = -1; dz <= 1; dz++)
                                    {
                                        byte b = chunks.GetBlock(candidateX + dx, top + dy, candidateZ + dz);
                                        if (b == (byte)BlockType.OakLeaves || b == (byte)BlockType.AutumnLeaves)
                                        {
                                            hasOakLeaves = true;
                                            break;
                                        }
                                    }
                            if (!hasOakLeaves) continue;
                            oakX = candidateX;
                            oakZ = candidateZ;
                            oakBase = y;
                            oakTop = top;
                            break;
                        }
                    }
            if (oakBase > 0)
            {
                Vector3 oakTarget = new Vector3(oakX + 0.5f, oakTop + 1f, oakZ + 0.5f);
                float closeX = viewX - 5f;
                float closeZ = viewZ + 17f;
                float closeSurface = chunks.GetSurfaceHeight(
                    Mathf.FloorToInt(closeX), Mathf.FloorToInt(closeZ));
                float closeY = Mathf.Max(oakTop - 1f, closeSurface + 3f);
                cam.transform.position = new Vector3(closeX, closeY, closeZ);
                cam.transform.LookAt(oakTarget);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                oakCloseup = CaptureFrame("diagnostic_oak_closeup.png", chunks, cam);
            }
            cam.transform.position = oldClosePosition;
            cam.transform.rotation = oldCloseRotation;
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();

            // 2. High overview: used to judge continents, biomes and clearings.
            cam.transform.position = new Vector3(viewX, Mathf.Max(190f, eyeY + 130f), viewZ + 72f);
            cam.transform.LookAt(new Vector3(viewX, Constants.SeaLevel, viewZ - 32f));
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            bool overviewCapture = CaptureFrame("screenshot_overview.png", chunks, cam);

            // 3. Water close-up: catches the old one-block level error and
            // transparent side-wall artifacts that an overview can hide.
            bool waterCapture = false;
            Vector3 waterPoint;
            if (FindWaterPoint(chunks, viewX, viewZ, out waterPoint))
            {
                cam.transform.position = waterPoint + new Vector3(0f, 12f, 18f);
                cam.transform.LookAt(waterPoint);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                waterCapture = CaptureFrame("screenshot_water.png", chunks, cam);
            }

            int waterSamples = 0;
            for (int dx = -48; dx <= 48; dx += 4)
                for (int dz = -48; dz <= 48; dz += 4)
                    if (chunks.GetBlock(Mathf.FloorToInt(viewX) + dx, Constants.SeaLevel - 1,
                        Mathf.FloorToInt(viewZ) + dz) == (byte)BlockType.Water) waterSamples++;

            string leafShader = chunks.LeafMaterial != null && chunks.LeafMaterial.shader != null
                ? chunks.LeafMaterial.shader.name : "null";
            string diag = "ready=" + ready + "; view=" + viewX + "," + viewZ +
                "; centerSurface=" + centerSurface + "; waterSamples=" + waterSamples +
                "; chunkCount=" + chunks.ChunkCount + "; updateFrames=" + chunks.UpdateFrameCount +
                "; main=" + mainCapture + "; overview=" + overviewCapture + "; water=" + waterCapture +
                "; oakCloseup=" + oakCloseup + "; oakFound=" + (oakBase > 0) +
                "; oak=" + oakX + "," + oakZ + "; oakBase=" + oakBase + "; oakTop=" + oakTop +
                "; camPos=" + mainCameraPosition + "; camBlock=" + mainCameraBlock +
                "; leafShader=" + leafShader +
                "; res=" + Screen.width + "x" + Screen.height;
            File.WriteAllText("screenshot_status.txt", (mainCapture ? "OK " : "FAIL ") + diag);
            Application.Quit(mainCapture && overviewCapture ? 0 : 1);
        }

        static void DumpLeafTextureSlices(Material leafMaterial)
        {
            if (leafMaterial == null) return;
            var array = leafMaterial.GetTexture("_AlbedoArray") as Texture2DArray;
            if (array == null)
            {
                File.WriteAllText("texture_audit.txt", "FAIL missing albedo Texture2DArray");
                return;
            }
            File.WriteAllText("texture_audit.txt", "");
            foreach (int slice in new[] { 9, 38, 39, 40, 41, 43 })
            {
                var pixels = array.GetPixels32(slice, 0);
                int transparent = 0;
                foreach (var p in pixels) if (p.a < 128) transparent++;
                File.AppendAllText("texture_audit.txt",
                    $"slice={slice},size={array.width}x{array.height},pixels={pixels.Length},transparent={transparent}\n");
                File.WriteAllBytes($"diagnostic_slice{slice}.png",
                    PngEncoder.EncodePNG(array.width, array.height, pixels));
            }
        }

        static bool AreMeshed(ChunkManager chunks, int cx, int cz, int radius)
        {
            for (int dx = -radius; dx <= radius; dx++)
                for (int dz = -radius; dz <= radius; dz++)
                {
                    var c = chunks.GetChunk(cx + dx, cz + dz);
                    if (c == null || !c.Meshed) return false;
                }
            return true;
        }

        static bool FindWaterPoint(ChunkManager chunks, float centerX, float centerZ, out Vector3 point)
        {
            for (int radius = 8; radius <= 64; radius += 8)
            {
                for (int i = 0; i < 16; i++)
                {
                    float angle = i * Mathf.PI * 2f / 16f;
                    int x = Mathf.FloorToInt(centerX + Mathf.Cos(angle) * radius);
                    int z = Mathf.FloorToInt(centerZ + Mathf.Sin(angle) * radius);
                    if (chunks.GetBlock(x, Constants.SeaLevel - 1, z) == (byte)BlockType.Water)
                    {
                        point = new Vector3(x + 0.5f, Constants.SeaLevel, z + 0.5f);
                        return true;
                    }
                }
            }
            point = Vector3.zero;
            return false;
        }

        IEnumerator CaptureTerrainIsolation(ChunkManager chunks, Camera cam)
        {
            if (chunks == null || chunks.LeafMaterial == null || cam == null) yield break;

            // Keep the leaf set unchanged and disable unrelated categories so
            // the only variable between these two frames is opaque terrain.
            var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            var rendererStates = new bool[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                rendererStates[i] = renderers[i].enabled;
                if (renderers[i].name == "Leaves")
                    renderers[i].enabled = rendererStates[i];
                else if (renderers[i].name == "Opaque")
                    renderers[i].enabled = true;
                else
                    renderers[i].enabled = false;
            }

            var leaf = chunks.LeafMaterial;
            float oldWind = leaf.GetFloat("_WindStrength");
            float oldMode = leaf.GetFloat("_DiagnosticMode");
            float oldMinSlice = leaf.GetFloat("_CutoutMinSlice");
            float oldMaxSlice = leaf.GetFloat("_CutoutMaxSlice");
            leaf.SetFloat("_WindStrength", 0f);
            leaf.SetFloat("_DiagnosticMode", 26f);
            leaf.SetFloat("_CutoutMinSlice", (float)BlockType.GrassTuft);
            leaf.SetFloat("_CutoutMaxSlice", (float)BlockType.Bush);

            var sun = Object.FindAnyObjectByType<Light>();
            LightShadows oldSunShadows = sun != null ? sun.shadows : LightShadows.None;
            if (sun != null) sun.shadows = LightShadows.None;

            Vector3 oldCameraPosition = cam.transform.position;
            Quaternion oldCameraRotation = cam.transform.rotation;

            for (int pass = 0; pass < 2; pass++)
            {
                bool terrainEnabled = pass == 0;
                for (int i = 0; i < renderers.Length; i++)
                    if (renderers[i].name == "Opaque") renderers[i].enabled = terrainEnabled;

                // Do not move the camera or change the leaf set between passes.
                // Three end-of-frame waits let URP finish the state change.
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                CaptureFrame(terrainEnabled
                    ? "diagnostic_tree_with_terrain.png"
                    : "diagnostic_tree_without_terrain.png", chunks, cam);
            }

            // Restore every state changed by this diagnostic before the
            // acceptance overview and water captures continue.
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = rendererStates[i];
            leaf.SetFloat("_WindStrength", oldWind);
            leaf.SetFloat("_DiagnosticMode", oldMode);
            leaf.SetFloat("_CutoutMinSlice", oldMinSlice);
            leaf.SetFloat("_CutoutMaxSlice", oldMaxSlice);
            if (sun != null) sun.shadows = oldSunShadows;
            cam.transform.position = oldCameraPosition;
            cam.transform.rotation = oldCameraRotation;
            yield return new WaitForEndOfFrame();
        }

        static void AppendCaptureState(string path, ChunkManager chunks, Camera cam)
        {
            if (chunks == null || chunks.LeafMaterial == null) return;
            var leaf = chunks.LeafMaterial;
            var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            int leafRenderers = 0;
            int leafEnabled = 0;
            int leafVertices = 0;
            int opaqueRenderers = 0;
            int opaqueEnabled = 0;
            int liquidRenderers = 0;
            int liquidEnabled = 0;
            foreach (var renderer in renderers)
            {
                bool isLeaf = renderer.name == "Leaves";
                bool isOpaque = renderer.name == "Opaque";
                bool isLiquid = renderer.name == "Liquid";
                if (isLeaf)
                {
                    leafRenderers++;
                    if (renderer.enabled)
                    {
                        leafEnabled++;
                        var filter = renderer.GetComponent<MeshFilter>();
                        if (filter != null && filter.sharedMesh != null)
                            leafVertices += filter.sharedMesh.vertexCount;
                    }
                }
                else if (isOpaque)
                {
                    opaqueRenderers++;
                    if (renderer.enabled) opaqueEnabled++;
                }
                else if (isLiquid)
                {
                    liquidRenderers++;
                    if (renderer.enabled) liquidEnabled++;
                }
            }
            string mode = leaf.HasProperty("_DiagnosticMode") ? leaf.GetFloat("_DiagnosticMode").ToString("0.###") : "missing";
            string minSlice = leaf.HasProperty("_CutoutMinSlice") ? leaf.GetFloat("_CutoutMinSlice").ToString("0.###") : "missing";
            string maxSlice = leaf.HasProperty("_CutoutMaxSlice") ? leaf.GetFloat("_CutoutMaxSlice").ToString("0.###") : "missing";
            string wind = leaf.HasProperty("_WindStrength") ? leaf.GetFloat("_WindStrength").ToString("0.###") : "missing";
            int leafId = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(leaf);
            int opaqueId = chunks.OpaqueMaterial != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(chunks.OpaqueMaterial) : 0;
            int waterId = chunks.WaterMaterial != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(chunks.WaterMaterial) : 0;
            string cameraPosition = cam != null ? cam.transform.position.ToString() : "missing";
            string cameraRotation = cam != null ? cam.transform.rotation.eulerAngles.ToString() : "missing";
            string line = System.FormattableString.Invariant(
                $"CAPTURE|{path}|mode={mode}|min={minSlice}|max={maxSlice}|wind={wind}|leafId={leafId}|opaqueId={opaqueId}|waterId={waterId}|leafRenderers={leafRenderers}|leafEnabled={leafEnabled}|leafVertices={leafVertices}|opaqueRenderers={opaqueRenderers}|opaqueEnabled={opaqueEnabled}|liquidRenderers={liquidRenderers}|liquidEnabled={liquidEnabled}|cam={cameraPosition}|camRot={cameraRotation}|timeScale={Time.timeScale}") + "\n";
            File.AppendAllText("render_audit.txt", line);
        }

        IEnumerator CaptureInventoryArmor(GameplayUIManager gameplayUI)
        {
            _inventoryEquipmentOk = true;
            if (gameplayUI == null || gameplayUI.Inventory == null || gameplayUI.CanvasRoot == null)
            {
                _inventoryEquipmentOk = false;
                File.AppendAllText("ui_capture_state.txt", "voxelEquipment FAIL missing inventory or canvas\n");
                yield break;
            }
            var inventory = gameplayUI.Inventory;
            var preview = gameplayUI.CanvasRoot.GetComponentInChildren<InventoryVoxelPreview>(true);
            if (preview == null || !preview.IsBuilt)
            {
                _inventoryEquipmentOk = false;
                File.AppendAllText("ui_capture_state.txt", "voxelEquipment FAIL preview is missing\n");
                yield break;
            }

            var originalSlots = inventory.GetSlotsSnapshot();
            var originalEquipment = inventory.GetEquipmentSnapshot();
            var emptyEquipment = new ItemStack[Inventory.EquipmentCount];
            for (int i = 0; i < emptyEquipment.Length; i++) emptyEquipment[i] = new ItemStack();
            ItemId[] armorIds =
            {
                ItemId.WovenCap, ItemId.WovenTunic, ItemId.WovenPants, ItemId.WovenBoots
            };
            string details = "";

            string baseGeometry = preview.GeometryAudit();
            File.WriteAllText("voxel_geometry_audit.txt", baseGeometry + "\n");
            if (!baseGeometry.StartsWith("geometry=OK")) _inventoryEquipmentOk = false;
            details += "baseGeometry=" + baseGeometry + " ";
            // Inspect the actual base clothing from every side before the
            // equipment test changes the outer materials.
            yield return CaptureInventoryGeometryViews(preview, "base_");

            // Exercise the real equipment API independently for every body
            // part. A mesh revision must change on both equip and unequip;
            // checking only the final picture would miss a missing subscription.
            for (int i = 0; i < armorIds.Length; i++)
            {
                inventory.Restore(originalSlots, emptyEquipment);
                inventory.SetSlot(0, new ItemStack(armorIds[i], 1));
                int before = preview.MeshRevision;
                bool equipped = inventory.Equip(0, i);
                int equippedRevision = preview.MeshRevision;
                bool equipVisual = equipped && preview.ArmorPieceCount == 1 && equippedRevision > before;
                bool unequipped = inventory.Unequip(i);
                bool removeVisual = unequipped && preview.ArmorPieceCount == 0 &&
                    preview.MeshRevision > equippedRevision;
                bool slotOk = equipVisual && removeVisual;
                details += "slot" + i + "=" + (slotOk ? "OK" : "FAIL") +
                    "(equip=" + equipped + ",unequip=" + unequipped +
                    ",armor=" + preview.ArmorPieceCount + ",revision=" + preview.MeshRevision + ") ";
                if (!slotOk) _inventoryEquipmentOk = false;
            }

            inventory.Restore(originalSlots, emptyEquipment);
            for (int i = 0; i < armorIds.Length; i++)
            {
                inventory.SetSlot(i, new ItemStack(armorIds[i], 1));
                if (!inventory.Equip(i, i)) _inventoryEquipmentOk = false;
            }
            if (preview.ArmorPieceCount != 4) _inventoryEquipmentOk = false;
            string armorGeometry = preview.GeometryAudit();
            File.AppendAllText("voxel_geometry_audit.txt", armorGeometry + "\n");
            if (!armorGeometry.StartsWith("geometry=OK")) _inventoryEquipmentOk = false;
            string armorAudit = preview.RenderAudit("voxel_preview_armor.png");
            details += "armorGeometry=" + armorGeometry + " all=" + armorAudit;
            File.AppendAllText("ui_capture_state.txt", "voxelEquipment " + details + "\n");

            yield return WaitForUIRender();
            yield return CaptureUIFrame("screenshot_survival_inventory_armor.png");
            _inventoryEquipmentOk &= _lastUICaptureOk;
            // The armored outer volumes need the same all-side inspection as
            // the base model, including the back and both silhouettes.
            yield return CaptureInventoryGeometryViews(preview, "armor_");

            // Send actual UI pointer events through the preview handlers. This
            // verifies the same mouse path used by the player, not a camera
            // reposition hidden inside the test.
            float oldYaw = preview.OrbitYaw;
            float oldPitch = preview.OrbitPitch;
            var pointer = new PointerEventData(EventSystem.current);
            pointer.button = PointerEventData.InputButton.Left;
            pointer.position = new Vector2(100f, 100f);
            preview.OnPointerDown(pointer);
            pointer.position = new Vector2(180f, 120f);
            preview.OnDrag(pointer);
            preview.OnPointerUp(pointer);
            bool rotationOk = Mathf.Abs(preview.OrbitYaw - oldYaw) > 0.1f &&
                Mathf.Abs(preview.OrbitPitch - oldPitch) > 0.01f;
            if (!rotationOk) _inventoryEquipmentOk = false;
            string rotatedAudit = preview.RenderAudit("voxel_preview_rotated.png");
            File.AppendAllText("ui_capture_state.txt", "voxelRotation=" + (rotationOk ? "OK" : "FAIL") +
                " orbit=" + preview.OrbitYaw.ToString("0.00") + "," + preview.OrbitPitch.ToString("0.00") +
                " " + rotatedAudit + "\n");
            yield return WaitForUIRender();
            yield return CaptureUIFrame("screenshot_survival_inventory_rotated.png");
            _inventoryEquipmentOk &= _lastUICaptureOk;

            // CI must not leak its equipment test into later panel captures.
            inventory.Restore(originalSlots, originalEquipment);
        }

        IEnumerator CaptureInventoryGeometryViews(InventoryVoxelPreview preview, string prefix)
        {
            float oldYaw = preview.OrbitYaw;
            float oldPitch = preview.OrbitPitch;
            var views = new[]
            {
                new { Name = "front", Yaw = 0f, Pitch = 0.12f },
                new { Name = "back", Yaw = Mathf.PI, Pitch = 0.12f },
                new { Name = "left", Yaw = -Mathf.PI * 0.5f, Pitch = 0.12f },
                new { Name = "right", Yaw = Mathf.PI * 0.5f, Pitch = 0.12f },
                new { Name = "perspective", Yaw = 0.65f, Pitch = 0.28f }
            };
            for (int i = 0; i < views.Length; i++)
            {
                preview.SetOrbitForCapture(views[i].Yaw, views[i].Pitch);
                preview.RenderNow();
                yield return WaitForUIRender();
                string audit = preview.RenderAudit("voxel_preview_" + prefix + views[i].Name + ".png");
                File.AppendAllText("ui_capture_state.txt",
                    "voxelView " + prefix + views[i].Name + "=" + audit + "\n");
                preview.RenderNow();
                yield return CaptureUIFrame(
                    "screenshot_survival_inventory_" + prefix + views[i].Name + ".png");
                _inventoryEquipmentOk &= _lastUICaptureOk;
            }
            preview.SetOrbitForCapture(oldYaw, oldPitch);
            preview.RenderNow();
        }

        IEnumerator WaitForUIRender()
        {
            // Standalone players can present the previous canvas frame when
            // ReadPixels runs immediately after SetActive. Let several frames
            // present before capturing a panel transition.
            Canvas.ForceUpdateCanvases();
            yield return new WaitForSecondsRealtime(0.25f);
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            yield return new WaitForSecondsRealtime(0.15f);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
        }

        IEnumerator CaptureUIFrame(string path)
        {
            // Manual ReadPixels can retain a previous overlay canvas in the
            // standalone back buffer. Unity's screenshot path captures the
            // presented frame, including the current ScreenSpaceOverlay UI.
            string fullPath = Path.GetFullPath(path);
            if (File.Exists(fullPath)) File.Delete(fullPath);
            _lastUICaptureOk = false;
            // The CI camera can be enabled outside the normal camera stack.
            // Render it explicitly so the color buffer is cleared and the
            // current world is drawn before the overlay canvas is presented.
            if (_uiCaptureCamera != null && _uiCaptureCamera.gameObject.activeInHierarchy)
                _uiCaptureCamera.Render();
            Canvas.ForceUpdateCanvases();
            ScreenCapture.CaptureScreenshot(fullPath);
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((!File.Exists(fullPath) || new FileInfo(fullPath).Length == 0) &&
                Time.realtimeSinceStartup < deadline)
                yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            _lastUICaptureOk = File.Exists(fullPath) && new FileInfo(fullPath).Length > 0;
            if (!_lastUICaptureOk)
                File.AppendAllText("diagnostic_error.txt", path + ": ScreenCapture did not produce a PNG\n");
        }

        static bool CaptureFrame(string path, ChunkManager chunks = null, Camera cam = null)
        {
            if (chunks != null) AppendCaptureState(path, chunks, cam);
            try
            {
                int width = Screen.width;
                int height = Screen.height;
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                byte[] png = PngEncoder.EncodePNG(width, height, tex.GetPixels32());
                File.WriteAllBytes(path, png);
                Object.Destroy(tex);
                return true;
            }
            catch (System.Exception e)
            {
                File.AppendAllText("diagnostic_error.txt", path + ": " + e + "\n");
                return false;
            }
        }

        void Start()
        {
            StartCoroutine(ScreenshotRoutine());
        }
    }

    // Minimal, self-contained PNG encoder.
    // Avoids UnityEngine.ImageConversionModule / ScreenCaptureModule (not
    // referenced in this project) by writing a valid PNG directly using
    // System.IO.Compression.DeflateStream + manual CRC32 / Adler32 / zlib framing.
    static class PngEncoder
    {
        static readonly uint[] CrcTable = BuildCrcTable();

        static uint[] BuildCrcTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                }
                table[n] = c;
            }
            return table;
        }

        static uint Crc32(byte[] data)
        {
            uint c = 0xFFFFFFFFu;
            for (int i = 0; i < data.Length; i++)
            {
                c = CrcTable[(c ^ data[i]) & 0xFF] ^ (c >> 8);
            }
            return c ^ 0xFFFFFFFFu;
        }

        static uint Adler32(byte[] data)
        {
            uint a = 1, b = 0;
            foreach (byte bt in data)
            {
                a = (a + bt) % 65521;
                b = (b + a) % 65521;
            }
            return (b << 16) | a;
        }

        static void WriteBE32(Stream s, uint v)
        {
            s.WriteByte((byte)(v >> 24));
            s.WriteByte((byte)(v >> 16));
            s.WriteByte((byte)(v >> 8));
            s.WriteByte((byte)v);
        }

        static byte[] ZlibCompress(byte[] data)
        {
            using var ms = new MemoryStream();
            // zlib header (CMF=0x78, FLG=0x01 -> default compression, no dict)
            ms.WriteByte(0x78);
            ms.WriteByte(0x01);
            // leaveOpen:true so disposing the DeflateStream does not close ms
            // (we still need to write the Adler32 trailer below).
            using (var deflate = new DeflateStream(ms, CompressionMode.Compress, leaveOpen: true))
            {
                deflate.Write(data, 0, data.Length);
            }
            uint adler = Adler32(data);
            ms.WriteByte((byte)(adler >> 24));
            ms.WriteByte((byte)(adler >> 16));
            ms.WriteByte((byte)(adler >> 8));
            ms.WriteByte((byte)adler);
            return ms.ToArray();
        }

        static void WriteChunk(Stream s, string type, byte[] data)
        {
            byte[] typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
            WriteBE32(s, (uint)data.Length);
            s.Write(typeBytes, 0, 4);
            s.Write(data, 0, data.Length);
            // CRC over type + data
            var crcInput = new byte[4 + data.Length];
            System.Buffer.BlockCopy(typeBytes, 0, crcInput, 0, 4);
            System.Buffer.BlockCopy(data, 0, crcInput, 4, data.Length);
            WriteBE32(s, Crc32(crcInput));
        }

        public static byte[] EncodePNG(int width, int height, Color32[] pixels)
        {
            // pixels is a Color32[] with one element per pixel (GetPixels32()).
            // Byte stride for the raw scanline buffer is width*4 (RGBA per pixel).
            int byteStride = width * 4;
            // Build raw scanlines: each row prefixed with filter byte 0 (None).
            // ReadPixels/GetPixels32 returns rows bottom-up; PNG expects top-down,
            // so flip the row order.
            var raw = new byte[(byteStride + 1) * height];
            for (int y = 0; y < height; y++)
            {
                int srcRow = height - 1 - y;
                int srcOff = srcRow * width;          // Color32 index into pixels[]
                int dstOff = y * (byteStride + 1);
                raw[dstOff] = 0;
                // Copy RGBA bytes directly (color type 6 = RGBA, 8-bit).
                // pixels[] is one Color32 per pixel (R,G,B,A), matching PNG order.
                for (int x = 0; x < width; x++)
                {
                    int p = srcOff + x;
                    int d = dstOff + 1 + x * 4;
                    raw[d] = (byte)pixels[p].r;
                    raw[d + 1] = (byte)pixels[p].g;
                    raw[d + 2] = (byte)pixels[p].b;
                    raw[d + 3] = (byte)pixels[p].a;
                }
            }

            byte[] compressed = ZlibCompress(raw);

            using var ms = new MemoryStream();
            // PNG signature
            ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

            // IHDR
            var ihdr = new byte[13];
            WriteBE322(ihdr, 0, (uint)width);
            WriteBE322(ihdr, 4, (uint)height);
            ihdr[8] = 8;   // bit depth
            ihdr[9] = 6;   // color type: RGBA
            ihdr[10] = 0;  // compression
            ihdr[11] = 0;  // filter
            ihdr[12] = 0;  // interlace
            WriteChunk(ms, "IHDR", ihdr);

            // IDAT
            WriteChunk(ms, "IDAT", compressed);

            // IEND
            WriteChunk(ms, "IEND", new byte[0]);

            return ms.ToArray();
        }

        static void WriteBE322(byte[] buf, int offset, uint v)
        {
            buf[offset] = (byte)(v >> 24);
            buf[offset + 1] = (byte)(v >> 16);
            buf[offset + 2] = (byte)(v >> 8);
            buf[offset + 3] = (byte)v;
        }
    }
}
