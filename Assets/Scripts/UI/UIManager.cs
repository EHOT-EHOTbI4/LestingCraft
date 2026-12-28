using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace LestingCraft
{
    // Builds and manages all UI in code (glassmorphism Main Menu, Pause Menu, HUD).
    public class UIManager : MonoBehaviour
    {
        [Header("References")]
        public RectTransform CanvasRoot;
        public ChunkManager Chunks;
        public PlayerController Player;

        Canvas _mainMenuCanvas, _pauseCanvas, _hudCanvas;
        CanvasGroup _mainMenuGroup, _pauseGroup, _hudGroup;

        // main menu
        TMP_Text _titleText, _subtitleText, _seedLabel, _seedHint;
        InputField _seedInput;
        Button _playButton, _quitButton;

        // pause menu
        TMP_Text _pauseTitle;
        Button _resumeButton, _restartButton, _quitMenuButton;
        RawImage _blurBackground;

        // HUD
        Transform _hotbarRoot;
        GameObject[] _slots;
        Image[] _slotFill;
        TMP_Text[] _slotLabels;
        int _selectedSlot;

        Image _healthBar, _staminaBar;
        TMP_Text _debugText;
        bool _debugVisible;

        float _health = 20f, _stamina = 100f;
        float _fpsTimer, _fps;

        List<TMP_Text> _allTexts = new List<TMP_Text>();

        public bool MenuVisible => _mainMenuGroup != null && _mainMenuGroup.alpha > 0.5f;
        public bool PauseVisible => _pauseGroup != null && _pauseGroup.alpha > 0.5f;

        Sprite _roundedWhite, _roundedDark;
        Texture2D _blurTexture;

        void Awake()
        {
            BuildSprites();
            BuildMainMenu();
            BuildPauseMenu();
            BuildHUD();
            EnsureFont();
        }

        // TMP font assets are not created automatically by the ugui package;
        // create one at startup so all TMP_Text / TMP_InputField components work.
        static TMP_FontAsset _font;

        void EnsureFont()
        {
            if (_font != null) return;

            // Try the project's TMP settings font first (works if TMP Essentials exist).
            _font = TMP_Settings.defaultFontAsset;
            if (_font == null)
            {
                // Fallback: build a font asset from the built-in Arial typeface.
                var font = new Font("Arial", 90, FontStyle.Regular, FontUsage.Dynamic);
                _font = TMP_FontAsset.CreateFontAsset(font);
                _font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                if (_font == null)
                {
                    Debug.LogError("LestingCraft: failed to create TMP font asset.");
                }
            }

            if (_font != null)
            {
                foreach (var tm in _allTexts) tm.font = _font;
                if (_seedInput != null && _font != null) _seedInput.textComponent.font = _font;
            }
        }

        // ---------- sprites ----------
        void BuildSprites()
        {
            _roundedWhite = MakeRoundedSprite(128, 24, Color.white);
            _roundedDark = MakeRoundedSprite(128, 24, new Color(0.12f, 0.14f, 0.20f, 0.75f));
        }

        static Sprite MakeRoundedSprite(int size, int radius, Color color)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // rounded-rect alpha
                    float dx = Mathf.Min(x, size - 1 - x);
                    float dy = Mathf.Min(y, size - 1 - y);
                    float dist = Mathf.Sqrt(Mathf.Max(radius - dx, 0) * Mathf.Max(radius - dx, 0) +
                                            Mathf.Max(radius - dy, 0) * Mathf.Max(radius - dy, 0));
                    float a = dist < radius ? 1f : 0f;
                    tex.SetPixel(x, y, new Color(color.r, color.g, color.b, a * color.a));
                }
            }
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            Destroy(tex);
            return s;
        }

        Canvas BuildCanvas(string name, Vector2 anchor, Vector2 size, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(CanvasRoot, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);

            var root = go.transform as RectTransform;
            root.anchor = anchor;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.pivot = pivot;
            root.sizeDelta = size;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            return canvas;
        }

        // ---------- main menu ----------
        void BuildMainMenu()
        {
            _mainMenuCanvas = BuildCanvas("MainMenuCanvas", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0.5f, 0.5f));
            _mainMenuGroup = new GameObject("Group", typeof(CanvasGroup)).AddComponent<CanvasGroup>();
            _mainMenuGroup.transform.SetParent(_mainMenuCanvas.transform, false);
            var gr = _mainMenuGroup.GetComponent<RectTransform>();
            gr.anchor = Vector2.zero; gr.anchorMin = Vector2.zero; gr.anchorMax = Vector2.one;
            gr.pivot = Vector2.zero; gr.sizeDelta = Vector2.zero;

            // glass panel
            var panel = MakePanel(_mainMenuGroup.transform, new Vector2(0.5f, 0.5f), new Vector2(560, 420));

            _titleText = MakeText(panel.transform, "LESTINGCRAFT", new Vector2(0.5f, 0.88f), new Vector2(0, 0),
                46, Color.white, TextAlignment.Center);
            _subtitleText = MakeText(panel.transform, "New Era", new Vector2(0.5f, 0.77f), new Vector2(0, 0),
                24, new Color(0.85f, 0.72f, 0.35f), TextAlignment.Center);

            _seedLabel = MakeText(panel.transform, "World Seed", new Vector2(0.5f, 0.62f), new Vector2(0, 0),
                18, new Color(0.75f, 0.78f, 0.85f), TextAlignment.Center);

            _seedInput = MakeInputField(panel.transform, new Vector2(0.5f, 0.5f), new Vector2(340, 48));
            _seedInput.text = GameManager.Instance != null ? GameManager.Instance.DefaultSeed.ToString() : "20240711";
            _seedHint = MakeText(panel.transform, "press Play to descend into the world",
                new Vector2(0.5f, 0.34f), new Vector2(0, 0), 14, new Color(0.6f, 0.65f, 0.75f), TextAlignment.Center);

            _playButton = MakeButton(panel.transform, "PLAY", new Vector2(0.5f, 0.2f), new Vector2(280, 56),
                new Color(0.30f, 0.55f, 0.35f, 0.85f));
            _playButton.onClick.AddListener(StartGameFromInput);

            _quitButton = MakeButton(panel.transform, "QUIT", new Vector2(0.5f, 0.08f), new Vector2(280, 44),
                new Color(0.4f, 0.42f, 0.5f, 0.7f));
            _quitButton.onClick.AddListener(() => Application.Quit());

            _mainMenuGroup.alpha = 1f;
        }

        void StartGameFromInput()
        {
            int seed = int.TryParse(_seedInput.text, out var s) ? s : GameManager.Instance.DefaultSeed;
            if (GameManager.Instance != null) GameManager.Instance.StartGame(seed);
        }

        // ---------- pause menu ----------
        void BuildPauseMenu()
        {
            _pauseCanvas = BuildCanvas("PauseCanvas", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0.5f, 0.5f));
            _pauseGroup = new GameObject("Group", typeof(CanvasGroup)).AddComponent<CanvasGroup>();
            _pauseGroup.transform.SetParent(_pauseCanvas.transform, false);
            var gr = _pauseGroup.GetComponent<RectTransform>();
            gr.anchor = Vector2.zero; gr.anchorMin = Vector2.zero; gr.anchorMax = Vector2.one;
            gr.pivot = Vector2.zero; gr.sizeDelta = Vector2.zero;
            _pauseGroup.alpha = 0f;

            var blurGo = new GameObject("Blur", typeof(RawImage)).AddComponent<RawImage>();
            blurGo.transform.SetParent(_pauseGroup.transform, false);
            var bgr = blurGo.GetComponent<RectTransform>();
            bgr.anchor = Vector2.zero; bgr.anchorMin = Vector2.zero; bgr.anchorMax = Vector2.one;
            bgr.pivot = Vector2.zero; bgr.sizeDelta = Vector2.zero;
            blurGo.GetComponent<RawImage>().raycastTarget = false;
            _blurBackground = blurGo.GetComponent<RawImage>();

            var panel = MakePanel(_pauseGroup.transform, new Vector2(0.5f, 0.5f), new Vector2(420, 340));
            _pauseTitle = MakeText(panel.transform, "PAUSED", new Vector2(0.5f, 0.85f), new Vector2(0, 0),
                38, Color.white, TextAlignment.Center);

            _resumeButton = MakeButton(panel.transform, "RESUME", new Vector2(0.5f, 0.64f), new Vector2(280, 50),
                new Color(0.30f, 0.55f, 0.35f, 0.85f));
            _resumeButton.onClick.AddListener(() => GameManager.Instance?.Resume());

            _restartButton = MakeButton(panel.transform, "RESTART WORLD", new Vector2(0.5f, 0.48f), new Vector2(280, 50),
                new Color(0.35f, 0.45f, 0.6f, 0.85f));
            _restartButton.onClick.AddListener(() => GameManager.Instance?.RestartWorld());

            _quitMenuButton = MakeButton(panel.transform, "MAIN MENU", new Vector2(0.5f, 0.32f), new Vector2(280, 50),
                new Color(0.4f, 0.42f, 0.5f, 0.7f));
            _quitMenuButton.onClick.AddListener(() => GameManager.Instance?.QuitToMenu());
        }

        void CaptureBlur()
        {
            if (_blurTexture != null) Destroy(_blurTexture);
            // downsample the current frame for a soft blur effect
            int w = Screen.width / 8, h = Screen.height / 8;
            w = Mathf.Max(64, w); h = Mathf.Max(36, h);
            var rt = RenderTexture.GetTemporary(w, h, 16, RenderTextureFormat.ARGB32);
            var cam = Camera.main;
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            RenderTexture.ReleaseTemporary(rt);
            _blurTexture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            _blurTexture.filterMode = FilterMode.Bilinear;
            _blurTexture.CreateFromRenderTexture(rt);
            _blurBackground.texture = _blurTexture;
            _blurBackground.color = new Color(0.5f, 0.55f, 0.65f, 0.85f);
        }

        // ---------- HUD ----------
        void BuildHUD()
        {
            _hudCanvas = BuildCanvas("HUDCanvas", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0.5f, 0.5f));
            _hudGroup = new GameObject("Group", typeof(CanvasGroup)).AddComponent<CanvasGroup>();
            _hudGroup.transform.SetParent(_hudCanvas.transform, false);
            var gr = _hudGroup.GetComponent<RectTransform>();
            gr.anchor = Vector2.zero; gr.anchorMin = Vector2.zero; gr.anchorMax = Vector2.one;
            gr.pivot = Vector2.zero; gr.sizeDelta = Vector2.zero;
            _hudGroup.alpha = 0f;

            // hotbar (bottom center)
            var hbGo = new GameObject("Hotbar", typeof(RectTransform), typeof(CanvasGroup));
            var hbRoot = hbGo.transform;
            hbRoot.SetParent(_hudGroup.transform, false);
            hbGo.GetComponent<CanvasGroup>().raycastTarget = false;
            hbGo.GetComponent<CanvasGroup>().ignoreParentGroups = true;
            var hbr = hbGo.GetComponent<RectTransform>();
            hbr.anchor = new Vector2(0.5f, 0); hbr.anchorMin = new Vector2(0.5f, 0);
            hbr.anchorMax = new Vector2(0.5f, 0); hbr.pivot = new Vector2(0.5f, 0.5f);
            hbr.sizeDelta = new Vector2(540, 70);
            _hotbarRoot = hbRoot;

            _slots = new GameObject[9];
            _slotFill = new Image[9];
            _slotLabels = new TMP_Text[9];
            int slotSize = 56;
            float spacing = 10f;
            float total = 9 * slotSize + 8 * spacing;
            for (int i = 0; i < 9; i++)
            {
                var slotGo = new GameObject($"Slot{i}", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                slotGo.transform.SetParent(hbRoot, false);
                var r = slotGo.GetComponent<RectTransform>();
                r.anchor = Vector2.zero; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
                r.pivot = Vector2.center;
                r.sizeDelta = new Vector2(slotSize, slotSize);
                r.anchoredPosition = new Vector2(-total / 2f + slotSize / 2f + i * (slotSize + spacing), -2f);
                var img = slotGo.GetComponent<Image>();
                img.sprite = _roundedDark;
                img.type = Image.Type.Simple;
                img.color = new Color(0.15f, 0.18f, 0.26f, 0.6f);
                img.raycastTarget = false;
                _slots[i] = slotGo;

                var label = MakeText(slotGo.transform, (i + 1).ToString(), Vector2.center,
                    Vector2.zero, 22, Color.white, TextAlignment.Center);
                _slotLabels[i] = label;
            }
            _selectedSlot = 0;
            HighlightSlot(0);

            // health & stamina bars (bottom right)
            var bars = new GameObject("Stats").transform;
            bars.SetParent(_hudGroup.transform, false);
            var br = bars.AddComponent<RectTransform>();
            br.anchor = new Vector2(1, 0); br.anchorMin = new Vector2(1, 0);
            br.anchorMax = new Vector2(1, 0); br.pivot = new Vector2(1, 0.5f);
            br.sizeDelta = new Vector2(260, 46);
            br.anchoredPosition = new Vector2(-20, 84);

            _healthBar = MakeBar(bars, "Health", new Vector2(0, 1), 0.78f, new Color(0.22f, 0.72f, 0.28f, 0.9f));
            _staminaBar = MakeBar(bars, "Stamina", new Vector2(0, 0), 0.24f, new Color(0.25f, 0.55f, 0.85f, 0.9f));

            // debug overlay (top left)
            _debugText = MakeText(_hudGroup.transform, "", new Vector2(0, 1), new Vector2(-8, -12),
                13, new Color(0.85f, 0.9f, 0.95f, 0.92f), TextAlignment.Left);
            _debugText.gameObject.SetActive(false);
            _debugVisible = false;
        }

        Image MakeBar(Transform parent, string label, Vector2 anchor, float heightFrac, Color color)
        {
            var go = new GameObject("Bar", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchor = anchor; r.anchorMin = anchor; r.anchorMax = anchor;
            r.pivot = new Vector2(0, 0.5f);
            r.sizeDelta = new Vector2(240, 18 * heightFrac + 18);
            var img = go.GetComponent<Image>();
            img.sprite = _roundedDark;
            img.type = Image.Type.Simple;
            img.color = new Color(0.1f, 0.12f, 0.18f, 0.7f);
            img.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(go.transform, false);
            var fr = fillGo.GetComponent<RectTransform>();
            fr.anchor = new Vector2(0, 0); fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.zero;
            fr.pivot = new Vector2(0, 0.5f);
            fr.sizeDelta = new Vector2(226, 14);
            fr.anchoredPosition = new Vector2(7, 2);
            var fill = fillGo.GetComponent<Image>();
            fill.sprite = _roundedWhite;
            fill.type = Image.Type.Simple;
            fill.color = color;
            fill.raycastTarget = false;
            fill.preserveAspect = false;
            return fill;
        }

        // ---------- shared UI builders ----------
        RectTransform MakePanel(Transform parent, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchor = anchor; r.anchorMin = anchor; r.anchorMax = anchor;
            r.pivot = Vector2.center;
            r.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = _roundedWhite;
            img.type = Image.Type.Simple;
            img.color = new Color(0.92f, 0.94f, 0.98f, 0.16f);
            img.raycastTarget = false;
            go.GetComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.45f);
            go.GetComponent<Shadow>().distance = 8f;
            go.GetComponent<Shadow>().useEffect = true;
            return r;
        }

        TMP_Text MakeText(Transform parent, string text, Vector2 anchor, Vector2 offset, int size, Color color, TextAlignment align)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(TMP_Text));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchor = anchor; r.anchorMin = anchor; r.anchorMax = anchor;
            r.pivot = Vector2.center;
            r.sizeDelta = new Vector2(400, 40);
            r.anchoredPosition = offset;
            var tm = go.GetComponent<TMP_Text>();
            tm.text = text;
            tm.fontSize = size;
            tm.fontColor = color;
            tm.alignment = align;
            tm.raycastTarget = false;
            tm.enableAutoSizing = false;
            _allTexts.Add(tm);
            tm.overflowMode = TextOverflowModes.Ellipsis;
            tm.margin = new RectOffset(2, 2, 2, 2);
            _allTexts.Add(tm);
            return tm;
        }

        InputField MakeInputField(Transform parent, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject("SeedField", typeof(RectTransform), typeof(TMP_InputField), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchor = anchor; r.anchorMin = anchor; r.anchorMax = anchor;
            r.pivot = Vector2.center;
            r.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = _roundedDark;
            img.type = Image.Type.Simple;
            img.color = new Color(0.08f, 0.1f, 0.16f, 0.8f);
            img.raycastTarget = false;

            var input = go.GetComponent<TMP_InputField>();
            input.text = "";
            input.characterLimit = 12;
            input.textComponent.fontColor = Color.white;
            input.textComponent.fontSize = 22;
            input.textComponent.alignment = TextAlignment.Center;
            input.textComponent.raycastTarget = false;
            input.textComponent.margin = new RectOffset(8, 8, 4, 4);
            return input;
        }

        Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 size, Color color)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(TMP_Text));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchor = anchor; r.anchorMin = anchor; r.anchorMax = anchor;
            r.pivot = Vector2.center;
            r.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = _roundedWhite;
            img.type = Image.Type.Simple;
            img.color = color;
            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.Colors;
            btn.colors = new ColorBlock
            {
                normalColor = color,
                highlightedColor = new Color(color.r * 1.2f, color.g * 1.2f, color.b * 1.2f, 1f),
                pressedColor = new Color(color.r * 0.7f, color.g * 0.7f, color.b * 0.7f, 1f),
                disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.5f)
            };
            var tm = go.GetComponent<TMP_Text>();
            tm.text = label;
            tm.fontSize = 20;
            tm.fontColor = Color.white;
            tm.alignment = TextAlignment.Center;
            tm.raycastTarget = false;
            tm.margin = new RectOffset(4, 4, 4, 4);
            _allTexts.Add(tm);
            return btn;
        }

        void HighlightSlot(int i)
        {
            _selectedSlot = i;
            for (int k = 0; k < 9; k++)
            {
                var img = _slots[k].GetComponent<Image>();
                bool active = k == i;
                img.color = active
                    ? new Color(0.55f, 0.62f, 0.85f, 0.95f)
                    : new Color(0.15f, 0.18f, 0.26f, 0.6f);
            }
        }

        // ---------- state ----------
        public void ShowMainMenu()
        {
            _mainMenuGroup.alpha = 0f;
            _pauseGroup.alpha = 0f;
            _hudGroup.alpha = 0f;
            _debugText.gameObject.SetActive(false);
            LeanFade(_mainMenuGroup, 1f, 0.35f);
        }

        public void ShowPauseMenu()
        {
            CaptureBlur();
            _pauseGroup.alpha = 0f;
            LeanFade(_pauseGroup, 1f, 0.25f);
        }

        public void HidePauseMenu() => LeanFade(_pauseGroup, 0f, 0.2f);

        public void HideAll()
        {
            LeanFade(_mainMenuGroup, 0f, 0.25f);
            LeanFade(_pauseGroup, 0f, 0.2f);
            LeanFade(_hudGroup, 1f, 0.25f);
        }

        void LeanFade(CanvasGroup group, float target, float time)
        {
            StopCoroutine(Fade(group, target, time));
            StartCoroutine(Fade(group, target, time));
        }

        IEnumerator<float> Fade(CanvasGroup group, float target, float time)
        {
            float start = group.alpha;
            float t = 0f;
            while (t < time)
            {
                group.alpha = Mathf.Lerp(start, target, t / time);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            group.alpha = target;
        }

        // ---------- per-frame HUD ----------
        void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing)
                return;

            UpdateHotbarInput();
            UpdateStats();
            UpdateDebug();
        }

        void UpdateHotbarInput()
        {
            for (int i = 0; i < 9; i++)
            {
                if (Input.GetKeyDown((KeyCode)(i + (int)KeyCode.Alpha1)))
                    HighlightSlot(i);
            }
        }

        void UpdateStats()
        {
            float staminaRegen = Player.FlyMode ? 12f : 9f;
            float staminaDrain = Player.FlyMode ? 0f : 14f;
            float sprinting = (!Player.FlyMode && Input.GetKey(KeyCode.LeftShift) && Input.GetKey(KeyCode.W)) ? 1f : 0f;
            _stamina = Mathf.Clamp(_stamina + (staminaRegen - staminaDrain * sprinting) * Time.deltaTime, 0f, 100f);
            _health = Mathf.Clamp(_health + 0.35f * Time.deltaTime, 0f, 20f);

            _healthBar.fillAmount = _health / 20f;
            _staminaBar.fillAmount = _stamina / 100f;
        }

        void UpdateDebug()
        {
            if (Input.GetKeyDown(KeyCode.F3))
            {
                _debugVisible = !_debugVisible;
                _debugText.gameObject.SetActive(_debugVisible);
            }
            if (!_debugVisible || GameManager.Instance == null) return;

            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 0.5f)
            {
                _fps = 1f / Time.unscaledDeltaTime;
                _fpsTimer = 0f;
            }

            var pos = Player.transform.position;
            int cx = Chunks.WorldXToChunk(pos.x), cz = Chunks.WorldZToChunk(pos.z);
            var chunk = Chunks.GetChunk(cx, cz);
            string biome = "—";
            if (chunk != null)
            {
                byte top = chunk.GetBlock(
                    (int)(pos.x - cx * Constants.ChunkWidth),
                    (int)Mathf.Floor(pos.y + 1),
                    (int)(pos.z - cz * Constants.ChunkDepth));
                if (top != 0) biome = BlockDatabase.Get(top).name;
            }
            _debugText.text =
                $"FPS: {_fps:F0}\n" +
                $"Pos: {pos.x:F1} {pos.y:F1} {pos.z:F1}\n" +
                $"Chunk: {cx},{cz} | loaded: {Chunks.ChunkCount}\n" +
                $"Mode: {(Player.FlyMode ? "FLY" : "WALK")}\n" +
                $"Top block: {biome}\n" +
                $"Seed: {GameManager.Instance.ActiveSeed}\n" +
                $"F: toggle walk/fly | F3: debug | Esc: pause";
        }
    }
}
