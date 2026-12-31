using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using System.Collections;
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
            cam.enabled = false; // GameManager enables exactly one camera by state

            var player = playerGo.AddComponent<PlayerController>();
            player.PlayerCamera = cam;

            // block interaction
            var interact = playerGo.AddComponent<BlockInteraction>();
            interact.PlayerCamera = cam;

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
            uiRoot.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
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
            light.shadowStrength = 0.45f;
            light.shadowResolution = LightShadowResolution.High;
            // Positive depth bias and a texel-scaled normal bias prevent the
            // voxel surfaces from shadowing themselves. Negative/near-zero
            // values produce severe acne on large greedy-meshed faces.
            light.shadowBias = 0.05f;
            light.shadowNormalBias = 0.5f;
            light.intensity = 1.25f;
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
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.profile = profile;

            // Post-processing overrides (URP 17.7: Add<T>() creates the override)
            var bloom = profile.Add<Bloom>();
            var tonemapping = profile.Add<Tonemapping>();
            var colorAdjustments = profile.Add<ColorAdjustments>();
            var vignette = profile.Add<Vignette>();
            var chromaticAberration = profile.Add<ChromaticAberration>();

            if (bloom != null)
            {
                bloom.active = true;
                bloom.threshold.value = 1.0f;
                bloom.intensity.value = 0.12f;
                bloom.scatter.value = 0.7f;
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
                colorAdjustments.saturation.value = 1.15f;
                colorAdjustments.contrast.value = 0.4f;
            }
            if (vignette != null)
            {
                vignette.active = true;
                vignette.intensity.value = 0.10f;
            }
            if (chromaticAberration != null)
            {
                chromaticAberration.active = true;
                chromaticAberration.intensity.value = 0.015f;
            }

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
            cam.GetUniversalAdditionalCameraData().volumeLayerMask = ~0;
            menuCam.GetUniversalAdditionalCameraData().volumeLayerMask = ~0;

            // Activate UI only after CanvasRoot, Chunks and Player are wired.
            uiRoot.SetActive(true);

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
            RenderSettings.ambientLight = new Color(0.45f, 0.55f, 0.68f);
            RenderSettings.ambientIntensity = 0.45f;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.68f, 0.78f, 0.88f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.0025f;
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

            // The normal game spawn is unchanged. For the visual artifact only,
            // stream around a candidate shoreline so water, sky and open terrain
            // can be checked in the captured frame.
            const float ciViewX = 400f;
            const float ciViewZ = 32f;

            // Auto-start the game (skip menu).
            if (gm != null)
            {
                gm.StartGame(gm.DefaultSeed);
                if (gm.Player != null)
                {
                    gm.Player.Paused = true;
                    gm.Player.transform.position = new Vector3(ciViewX, 68f, ciViewZ);
                }
            }

            // Wait for the world around the CI shoreline to be fully meshed (meshes
            // built + render objects created), not just generated. ChunkCount>0
            // is too weak — generation and meshing are separate steps.
            int centerCX = ChunkManager.WorldXToChunk(ciViewX);
            int centerCZ = ChunkManager.WorldZToChunk(ciViewZ);
            float wait = 0f;
            const float timeout = 40f;
            while (wait < timeout)
            {
                yield return new WaitForSeconds(0.5f);
                wait += 0.5f;
                if (chunks == null) continue;
                bool centerMeshed = chunks.IsLoaded(centerCX, centerCZ) &&
                                     chunks.GetChunk(centerCX, centerCZ) != null &&
                                     chunks.GetChunk(centerCX, centerCZ).Meshed;
                // require the center chunk plus a ring of neighbours meshed so the
                // overview shot has terrain in view, not just one patch.
                bool ringMeshed = true;
                for (int dx = -1; dx <= 1 && ringMeshed; dx++)
                    for (int dz = -1; dz <= 1 && ringMeshed; dz++)
                    {
                        var c = chunks.GetChunk(centerCX + dx, centerCZ + dz);
                        if (c == null || !c.Meshed) ringMeshed = false;
                    }
                if (centerMeshed && ringMeshed)
                {
                    // a little extra time for rendering to settle
                    if (wait > 5f) break;
                }
            }

            // Frame the candidate shoreline, not a camera heuristic at the forest
            // spawn. Pause first so PlayerController cannot overwrite the view.
            float sx = Constants.ChunkWidth * 2f;
            float sz = Constants.ChunkDepth * 2f;
            if (gm != null && gm.Player != null)
            {
                gm.Player.Paused = true;
                var cam = gm.Player.ActiveCamera != null ? gm.Player.ActiveCamera : gm.Player.PlayerCamera;
                if (cam != null)
                {
                    int cameraX = (int)ciViewX;
                    int cameraZ = (int)ciViewZ;
                    int cameraSurfaceY = chunks != null ? chunks.GetSurfaceHeight(cameraX, cameraZ) : 67;
                    float feetY = cameraSurfaceY > 0 ? cameraSurfaceY : 67f;
                    Vector3 shotPos = new Vector3(cameraX, feetY, cameraZ);
                    gm.Player.transform.position = shotPos;
                    // GetSurfaceHeight deliberately ignores liquid. Keep the
                    // eye above the top water voxel as well as above the bank.
                    float eyeY = Mathf.Max(feetY + 1.62f, Constants.SeaLevel + 2.2f);
                    cam.transform.position = new Vector3(cameraX, eyeY, cameraZ);
                    cam.transform.LookAt(new Vector3(ciViewX + 32f, Constants.SeaLevel + 1.0f, ciViewZ));
                }
            }

            // Extra settle time for rendering to catch up to the new camera.
            yield return new WaitForSeconds(2.5f);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();

            // Ensure the frame we want is fully presented before reading pixels.
            yield return new WaitForEndOfFrame();

            // Freeze chunk streaming and time while diagnostic frames are compared.
            if (chunks != null) chunks.enabled = false;
            if (chunks != null) chunks.WriteRenderAudit();
            float oldTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            if (chunks != null && chunks.LeafMaterial != null) chunks.LeafMaterial.SetFloat("_WindStrength", 0f);

            // Temporary multi-mode diagnostic captures for visual isolation.
            yield return StartCoroutine(CaptureDiagnostics(chunks));
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();

            // ---- diagnostics: figure out what the camera is actually seeing ----
            string diag = "";
            try
            {
                var cam2 = (gm != null && gm.Player != null) ? gm.Player.ActiveCamera : null;
                diag += "camPos=" + (cam2 != null ? cam2.transform.position.ToString() : "null") + "; ";
                diag += "camFwd=" + (cam2 != null ? cam2.transform.forward.ToString() : "null") + "; ";
                diag += "ciView=shoreline(" + ciViewX + "," + ciViewZ + "); ";
                if (chunks != null)
                {
                    diag += "shoreWater=" + chunks.GetBlock((int)ciViewX + 16, Constants.SeaLevel, (int)ciViewZ) + "; ";
                    int shoreSamples = 0;
                    for (int dx = 0; dx <= 32; dx++)
                        for (int dz = -8; dz <= 8; dz++)
                            if (chunks.GetBlock((int)ciViewX + dx, Constants.SeaLevel, (int)ciViewZ + dz) == (byte)BlockType.Water)
                                shoreSamples++;
                    diag += "shoreWaterCount=" + shoreSamples + "; ";
                    diag += "cameraSurface=" + chunks.GetSurfaceHeight((int)ciViewX, (int)ciViewZ) + "; ";
                }
                if (cam2 != null && chunks != null)
                {
                    Vector3 cp = cam2.transform.position;
                    diag += "camBlock=" + chunks.GetBlock(Mathf.FloorToInt(cp.x), Mathf.FloorToInt(cp.y), Mathf.FloorToInt(cp.z)) + "; ";
                }
                diag += "gameState=" + (gm != null ? gm.State.ToString() : "null") + "; ";
                diag += "playerCamEnabled=" + (cam2 != null ? cam2.enabled.ToString() : "null") + "; ";
                diag += "menuCamEnabled=" + (gm != null && gm.MenuCamera != null ? gm.MenuCamera.enabled.ToString() : "null") + "; ";
                diag += "menuCamActive=" + (gm != null && gm.MenuCamera != null ? gm.MenuCamera.gameObject.activeSelf.ToString() : "null") + "; ";
                // scan the column at the spawn for the surface (first solid block from top)
                int surfY = -1; byte surfBlock = 0;
                for (int y = 200; y >= 0; y--)
                {
                    byte b = chunks != null ? chunks.GetBlock((int)sx, y, (int)sz) : (byte)BlockType.Air;
                    if (b != (byte)BlockType.Air) { surfY = y; surfBlock = b; break; }
                }
                diag += "spawnSurfY=" + surfY + " block=" + surfBlock + "; ";
                diag += "chunkCount=" + (chunks != null ? chunks.ChunkCount : -1) + "; ";
                diag += "updateFrames=" + (chunks != null ? chunks.UpdateFrameCount : -1) + "; ";
                diag += "chunkGoActive=" + (chunks != null ? chunks.gameObject.activeSelf : false) + "; ";
                diag += "playerPos=" + (gm != null && gm.Player != null ? gm.Player.transform.position.ToString() : "null") + "; ";
                diag += "res=" + Screen.width + "x" + Screen.height + "; ";
            }
            catch (System.Exception e)
            {
                diag += "diagError=" + e.Message + "; ";
            }

            // Capture screenshot to the current working directory (the workflow
            // runs the exe from build/StandaloneWindows64, so the PNG lands there).
            // Uses Texture2D.ReadPixels + a self-contained PNG encoder (built on
            // System.IO.Compression) instead of ScreenCapture / ImageConversion,
            // whose module assemblies are not referenced in this project.
            // A status file is written so the CI workflow can surface any
            // capture error (Debug.Log doesn't reach stdout in a standalone build).
            string path = "screenshot.png";
            string statusPath = "screenshot_status.txt";

            // Ensure a valid screen resolution before reading pixels. On a
            // CI runner the window may report 0x0 if it failed to initialize.
            // (yield outside the try block below, per CS1626.)
            if (Screen.width <= 0 || Screen.height <= 0)
            {
                Screen.SetResolution(1280, 720, true);
                yield return new WaitForEndOfFrame();
            }

            bool captureSucceeded = false;
            try
            {
                int width = Screen.width;
                int height = Screen.height;
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                byte[] png = PngEncoder.EncodePNG(width, height, tex.GetPixels32());
                File.WriteAllBytes(path, png);
                File.WriteAllText(statusPath, "OK " + width + "x" + height + " " + png.Length + " bytes | " + diag);
                captureSucceeded = true;
                Debug.Log("LestingCraft: screenshot captured -> " + path + " (" + width + "x" + height + ", " + png.Length + " bytes)");
            }
            catch (System.Exception e)
            {
                File.WriteAllText(statusPath, "FAIL " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace + "\n| " + diag);
                Debug.LogError("LestingCraft: screenshot failed -> " + e.Message);
            }

            // Separate high-view diagnostic: keep the world frozen, but move
            // the camera above the local canopy to test foreground foliage
            // occlusion. This is a separate view, not an A/B against the shot.
            var diagnosticCamera = gm != null && gm.Player != null ? gm.Player.ActiveCamera : null;
            if (diagnosticCamera != null && chunks != null && chunks.OpaqueMaterial != null && chunks.LeafMaterial != null)
            {
                Vector3 savedPosition = diagnosticCamera.transform.position;
                Quaternion savedRotation = diagnosticCamera.transform.rotation;
                // Use the same loaded shoreline as the main capture. The old
                // spawn coordinates (32,32) are outside the CI streaming area
                // around (400,32), so these diagnostic frames contained only
                // the sky/horizon color.
                diagnosticCamera.transform.position = new Vector3(ciViewX, 220f, ciViewZ + 26f);
                diagnosticCamera.transform.LookAt(new Vector3(ciViewX, 52f, ciViewZ - 16f));
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();

                // Isolate coverage from lighting, shadows and post-processing.
                // This is a diagnostic only; the normal captures below retain
                // the original scene settings.
                var highVolume = Object.FindAnyObjectByType<Volume>();
                var highLight = Object.FindAnyObjectByType<Light>();
                var highAdditional = diagnosticCamera.GetUniversalAdditionalCameraData();
                var highUI = Object.FindAnyObjectByType<UIManager>();
                var highCanvas = highUI != null ? highUI.CanvasRoot : null;
                bool highVolumeEnabled = highVolume != null && highVolume.enabled;
                bool highPostProcessing = highAdditional.renderPostProcessing;
                int highVolumeMask = highAdditional.volumeLayerMask;
                LightShadows highShadows = highLight != null ? highLight.shadows : LightShadows.None;
                bool highCanvasActive = highCanvas != null && highCanvas.gameObject.activeSelf;
                if (highVolume != null) highVolume.enabled = false;
                if (highLight != null) highLight.shadows = LightShadows.None;
                highAdditional.renderPostProcessing = false;
                highAdditional.volumeLayerMask = 0;
                if (highCanvas != null) highCanvas.gameObject.SetActive(false);
                chunks.OpaqueMaterial.SetFloat("_DiagnosticMode", 7);
                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 7);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                try { CaptureDiagnosticFrame("diagnostic_high_constant.png"); }
                catch (System.Exception e) { File.AppendAllText("diagnostic_error.txt", "high constant: " + e + "\n"); }

                if (highVolume != null) highVolume.enabled = highVolumeEnabled;
                if (highLight != null) highLight.shadows = highShadows;
                highAdditional.renderPostProcessing = highPostProcessing;
                highAdditional.volumeLayerMask = highVolumeMask;
                if (highCanvas != null) highCanvas.gameObject.SetActive(highCanvasActive);
                chunks.OpaqueMaterial.SetFloat("_DiagnosticMode", 0);
                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 0);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();

                var highRenderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
                var highStates = new bool[highRenderers.Length];
                for (int i = 0; i < highRenderers.Length; i++) highStates[i] = highRenderers[i].enabled;
                chunks.OpaqueMaterial.SetFloat("_DiagnosticMode", 3);
                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 3);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                try { CaptureDiagnosticFrame("diagnostic_high_combined_normal.png"); }
                catch (System.Exception e) { File.AppendAllText("diagnostic_error.txt", "high combined normal: " + e + "\n"); }

                for (int i = 0; i < highRenderers.Length; i++) highRenderers[i].enabled = highStates[i] && highRenderers[i].name == "Opaque";
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                try { CaptureDiagnosticFrame("diagnostic_high_opaque_normal.png"); }
                catch (System.Exception e) { File.AppendAllText("diagnostic_error.txt", "high opaque normal: " + e + "\n"); }

                for (int i = 0; i < highRenderers.Length; i++) highRenderers[i].enabled = highStates[i] && highRenderers[i].name == "Leaves";
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                try { CaptureDiagnosticFrame("diagnostic_high_leaf_normal.png"); }
                catch (System.Exception e) { File.AppendAllText("diagnostic_error.txt", "high leaf normal: " + e + "\n"); }

                for (int i = 0; i < highRenderers.Length; i++) highRenderers[i].enabled = highStates[i];
                chunks.OpaqueMaterial.SetFloat("_DiagnosticMode", 0);
                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 0);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                try { CaptureDiagnosticFrame("diagnostic_high.png"); }
                catch (System.Exception e) { File.AppendAllText("diagnostic_error.txt", "high view: " + e + "\n"); }

                // A matched no-shadow capture distinguishes shadow acne from
                // geometry/normal problems in the dense canopy diagnostic.
                if (highLight != null) highLight.shadows = LightShadows.None;
                chunks.OpaqueMaterial.SetFloat("_DiagnosticMode", 0);
                chunks.LeafMaterial.SetFloat("_DiagnosticMode", 0);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                try { CaptureDiagnosticFrame("diagnostic_high_no_shadow.png"); }
                catch (System.Exception e) { File.AppendAllText("diagnostic_error.txt", "high no-shadow view: " + e + "\n"); }
                if (highLight != null) highLight.shadows = highShadows;
                diagnosticCamera.transform.position = savedPosition;
                diagnosticCamera.transform.rotation = savedRotation;
                yield return new WaitForEndOfFrame();
            }

            // Give Unity a frame before quitting.
            yield return new WaitForEndOfFrame();

            Time.timeScale = oldTimeScale;
            if (chunks != null) chunks.enabled = true;
            if (chunks != null && chunks.LeafMaterial != null) chunks.LeafMaterial.SetFloat("_WindStrength", 0.35f);
            Application.Quit(captureSucceeded ? 0 : 1);
        }

        IEnumerator CaptureDiagnostics(ChunkManager chunks)
        {
            if (chunks == null || chunks.OpaqueMaterial == null || chunks.LeafMaterial == null)
                yield break;

            for (int mode = 1; mode <= 7; mode++)
            {
                chunks.OpaqueMaterial.SetFloat("_DiagnosticMode", mode);
                chunks.LeafMaterial.SetFloat("_DiagnosticMode", mode);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                try
                {
                    CaptureDiagnosticFrame($"diagnostic_{mode}.png");
                }
                catch (System.Exception e)
                {
                    File.WriteAllText("diagnostic_error.txt", $"mode {mode}: {e}");
                }
            }

            // Temporary isolation captures. Streaming is paused by the caller,
            // so every mode sees the same chunk meshes.
            var volume = Object.FindAnyObjectByType<Volume>();
            bool oldVolumeEnabled = volume != null && volume.enabled;
            if (volume != null) volume.enabled = false;
            var player = Object.FindAnyObjectByType<PlayerController>();
            var camera = player != null ? player.ActiveCamera : Camera.main;
            var additional = camera != null ? camera.GetUniversalAdditionalCameraData() : null;
            bool oldPostProcessing = additional != null && additional.renderPostProcessing;
            int oldVolumeMask = additional != null ? additional.volumeLayerMask : 0;
            if (additional != null)
            {
                additional.renderPostProcessing = false;
                additional.volumeLayerMask = 0;
            }
            var ui = Object.FindAnyObjectByType<UIManager>();
            var canvas = ui != null ? ui.CanvasRoot : null;
            bool oldCanvasActive = canvas != null && canvas.gameObject.activeSelf;
            if (canvas != null) canvas.gameObject.SetActive(false);

            for (int mode = 10; mode <= 12; mode++)
            {
                chunks.OpaqueMaterial.SetFloat("_DiagnosticMode", mode);
                chunks.LeafMaterial.SetFloat("_DiagnosticMode", mode);
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                yield return new WaitForEndOfFrame();
                try
                {
                    CaptureDiagnosticFrame($"diagnostic_{mode}.png");
                }
                catch (System.Exception e)
                {
                    File.WriteAllText("diagnostic_error.txt", $"mode {mode}: {e}");
                }
            }

            // Isolate opaque and leaf renderers without changing their meshes.
            var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            var states = new bool[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) states[i] = renderers[i].enabled;
            chunks.OpaqueMaterial.SetFloat("_DiagnosticMode", 3);
            chunks.LeafMaterial.SetFloat("_DiagnosticMode", 3);
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = states[i] && renderers[i].name == "Opaque";
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            try { CaptureDiagnosticFrame("diagnostic_14.png"); }
            catch (System.Exception e) { File.WriteAllText("diagnostic_error.txt", $"opaque isolation: {e}"); }
            chunks.OpaqueMaterial.SetFloat("_DiagnosticMode", 1);
            chunks.LeafMaterial.SetFloat("_DiagnosticMode", 1);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            try { CaptureDiagnosticFrame("diagnostic_15.png"); }
            catch (System.Exception e) { File.WriteAllText("diagnostic_error.txt", $"opaque albedo: {e}"); }

            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = states[i] && renderers[i].name == "Leaves";
            chunks.OpaqueMaterial.SetFloat("_DiagnosticMode", 3);
            chunks.LeafMaterial.SetFloat("_DiagnosticMode", 3);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            try { CaptureDiagnosticFrame("diagnostic_16.png"); }
            catch (System.Exception e) { File.WriteAllText("diagnostic_error.txt", $"leaf isolation: {e}"); }
            chunks.OpaqueMaterial.SetFloat("_DiagnosticMode", 1);
            chunks.LeafMaterial.SetFloat("_DiagnosticMode", 1);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            try { CaptureDiagnosticFrame("diagnostic_17.png"); }
            catch (System.Exception e) { File.WriteAllText("diagnostic_error.txt", $"leaf albedo: {e}"); }

            // Same leaf-only camera and renderer state, with clipping bypassed.
            // These temporary modes distinguish alpha-cutout artifacts from
            // overlapping geometry or incorrect interpolated normals.
            chunks.LeafMaterial.SetFloat("_DiagnosticMode", 20);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            try { CaptureDiagnosticFrame("diagnostic_20_leaf_normal_noclip.png"); }
            catch (System.Exception e) { File.WriteAllText("diagnostic_error.txt", $"leaf normal no clip: {e}"); }
            chunks.LeafMaterial.SetFloat("_DiagnosticMode", 21);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            try { CaptureDiagnosticFrame("diagnostic_21_leaf_constant_noclip.png"); }
            catch (System.Exception e) { File.WriteAllText("diagnostic_error.txt", $"leaf constant no clip: {e}"); }
            chunks.LeafMaterial.SetFloat("_DiagnosticMode", 22);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            try { CaptureDiagnosticFrame("diagnostic_22_leaf_albedo_noclip.png"); }
            catch (System.Exception e) { File.WriteAllText("diagnostic_error.txt", $"leaf albedo no clip: {e}"); }
            chunks.LeafMaterial.SetFloat("_DiagnosticMode", 23);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            try { CaptureDiagnosticFrame("diagnostic_23_internal_faces.png"); }
            catch (System.Exception e) { File.WriteAllText("diagnostic_error.txt", $"leaf internal faces: {e}"); }

            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = states[i];
            chunks.OpaqueMaterial.SetFloat("_DiagnosticMode", 0);
            chunks.LeafMaterial.SetFloat("_DiagnosticMode", 0);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            try { CaptureDiagnosticFrame("diagnostic_18.png"); }
            catch (System.Exception e) { File.WriteAllText("diagnostic_error.txt", $"lit isolation: {e}"); }

            if (canvas != null) canvas.gameObject.SetActive(oldCanvasActive);
            if (additional != null)
            {
                additional.renderPostProcessing = oldPostProcessing;
                additional.volumeLayerMask = oldVolumeMask;
            }
            if (volume != null) volume.enabled = oldVolumeEnabled;
        }

        static void CaptureDiagnosticFrame(string path)
        {
            int width = Screen.width;
            int height = Screen.height;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, PngEncoder.EncodePNG(width, height, tex.GetPixels32()));
            Object.Destroy(tex);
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
