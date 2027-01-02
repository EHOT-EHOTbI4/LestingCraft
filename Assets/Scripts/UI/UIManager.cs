using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using TMPro;

namespace LestingCraft
{
    // Builds and manages the main menu, pause menu and HUD in code. All screens
    // are CanvasGroups under one root Canvas; nested ScreenSpaceOverlay canvases
    // are deliberately avoided because they do not compose reliably in players.
    public partial class UIManager : MonoBehaviour
    {
        [Header("References")]
        public RectTransform CanvasRoot;
        public ChunkManager Chunks;
        public PlayerController Player;

        GameObject _mainMenuRoot, _pauseRoot, _hudRoot;
        CanvasGroup _mainMenuGroup, _pauseGroup, _hudGroup;

        TMP_Text _titleText, _subtitleText, _seedLabel, _seedHint;
        TMP_InputField _seedInput;
        Button _playButton, _quitButton, _continueButton;

        TMP_Text _pauseTitle;
        Button _resumeButton, _restartButton, _quitMenuButton;
        RawImage _blurBackground;

        Transform _hotbarRoot;
        GameObject[] _slots;
        TMP_Text[] _slotLabels;
        TMP_Text _selectedBlockLabel;
        int _selectedSlot;

        Image _healthBar, _staminaBar;
        TMP_Text _debugText;
        bool _debugVisible;

        float _health = 20f;
        float _fpsTimer, _fps;
        int _fpsFrames;

        readonly List<TMP_Text> _allTexts = new List<TMP_Text>();
        readonly List<Texture2D> _ownedTextures = new List<Texture2D>();
        readonly List<Sprite> _ownedSprites = new List<Sprite>();
        TMP_FontAsset _font;
        BlockInteraction _interaction;
        readonly Dictionary<CanvasGroup, Coroutine> _fades = new Dictionary<CanvasGroup, Coroutine>();

        Sprite _roundedWhite, _roundedDark, _aiButtonSprite;
        Texture2D _blurTexture;

        public bool MenuVisible => _mainMenuGroup != null && _mainMenuGroup.alpha > 0.5f;
        public bool PauseVisible => _pauseGroup != null && _pauseGroup.alpha > 0.5f;

        void Awake()
        {
            if (CanvasRoot == null)
            {
                Debug.LogError("[LestingCraft] UIManager.CanvasRoot was not assigned before Awake.");
                enabled = false;
                return;
            }
            _interaction = Player != null ? Player.GetComponent<BlockInteraction>() : null;
            BuildSprites();
            BuildMainMenu();
            BuildPauseMenu();
            BuildSettingsMenu();
            BuildHUD();
            EnsureFont();
        }

        void OnDestroy()
        {
            foreach (var sprite in _ownedSprites)
                if (sprite != null) Destroy(sprite);
            _ownedSprites.Clear();
            foreach (var texture in _ownedTextures)
                if (texture != null) Destroy(texture);
            _ownedTextures.Clear();
            if (_blurTexture != null) Destroy(_blurTexture);
        }

        void EnsureFont()
        {
            if (_font != null) return;
            _font = UIFactory.LoadDefaultFont();
            if (_font != null)
            {
                // Keep the editor-baked atlas mode. Switching a static asset
                // to Dynamic here would make the player need its source Font.
                foreach (var tm in _allTexts)
                    if (tm != null) tm.font = _font;
                if (_seedInput != null && _seedInput.textComponent != null)
                    _seedInput.textComponent.font = _font;
            }
            else
            {
                Debug.LogWarning("[LestingCraft] TMP default font is unavailable; using TMP fallback.");
            }
        }

        // ---------- sprites ----------
        void BuildSprites()
        {
            _roundedWhite = MakeRoundedSprite(128, 6, Color.white);
            _roundedDark = MakeRoundedSprite(128, 6, new Color(0.12f, 0.14f, 0.20f, 0.75f));
            _aiButtonSprite = LoadAIButtonSprite() ?? _roundedWhite;
        }

        Sprite LoadAIButtonSprite()
        {
            var texture = Resources.Load<Texture2D>("UI/Buttons/button_background");
            if (texture == null) return null;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f);
            _ownedSprites.Add(sprite);
            return sprite;
        }

        Sprite MakeRoundedSprite(int size, int radius, Color color)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x - center) - (size * 0.5f - radius);
                    float qy = Mathf.Abs(y - center) - (size * 0.5f - radius);
                    float dist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) +
                                            Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    float a = dist <= radius ? 1f : 0f;
                    tex.SetPixel(x, y, new Color(color.r, color.g, color.b, a * color.a));
                }
            }
            tex.Apply();
            _ownedTextures.Add(tex);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        // ---------- layout helpers ----------
        GameObject BuildRoot(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(CanvasRoot, false);
            var root = (RectTransform)go.transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.pivot = Vector2.zero;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            return go;
        }

        static CanvasGroup BuildGroup(Transform parent, string name = "Group")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return go.GetComponent<CanvasGroup>();
        }

        // ---------- main menu ----------
        void BuildMainMenu()
        {
            _mainMenuRoot = BuildRoot("MainMenuRoot");
            _mainMenuGroup = BuildGroup(_mainMenuRoot.transform);
            _mainMenuGroup.alpha = 1f;

            // AI-generated artwork is a Resources asset so it is included in
            // standalone players without adding a scene dependency.
            var backgroundGo = new GameObject("AI_MainMenuBackground", typeof(RectTransform), typeof(RawImage));
            backgroundGo.transform.SetParent(_mainMenuGroup.transform, false);
            var backgroundRect = (RectTransform)backgroundGo.transform;
            backgroundRect.anchorMin = Vector2.zero; backgroundRect.anchorMax = Vector2.one;
            backgroundRect.offsetMin = Vector2.zero; backgroundRect.offsetMax = Vector2.zero;
            var background = backgroundGo.GetComponent<RawImage>();
            background.texture = Resources.Load<Texture2D>("UI/MainMenuBackground");
            background.color = background.texture != null ? Color.white : new Color(0.04f, 0.07f, 0.11f, 1f);
            background.raycastTarget = false;

            var shadeGo = new GameObject("MenuShade", typeof(RectTransform), typeof(Image));
            shadeGo.transform.SetParent(_mainMenuGroup.transform, false);
            var shadeRect = (RectTransform)shadeGo.transform;
            shadeRect.anchorMin = Vector2.zero; shadeRect.anchorMax = Vector2.one;
            shadeRect.offsetMin = Vector2.zero; shadeRect.offsetMax = Vector2.zero;
            var shade = shadeGo.GetComponent<Image>();
            shade.sprite = null;
            shade.color = new Color(0.008f, 0.018f, 0.035f, 0.20f);
            shade.raycastTarget = false;

            var panel = MakePanel(_mainMenuGroup.transform, new Vector2(0f, 0.5f), new Vector2(500f, 620f));
            panel.anchoredPosition = new Vector2(290f, 0f);
            panel.GetComponent<Image>().color = new Color(0.018f, 0.035f, 0.055f, 0.82f);
            _titleText = MakeText(panel.transform, "LESTINGCRAFT", new Vector2(0.5f, 0.90f), Vector2.zero,
                40, Color.white, TextAlignment.Center);
            _subtitleText = MakeText(panel.transform, "NEW ERA", new Vector2(0.5f, 0.80f), Vector2.zero,
                22, UIFactory.AccentColor, TextAlignment.Center);
            _seedLabel = MakeText(panel.transform, "С Id мира", new Vector2(0.5f, 0.68f), Vector2.zero,
                16, UIFactory.MutedColor, TextAlignment.Center);

            _seedInput = MakeInputField(panel.transform, new Vector2(0.5f, 0.57f), new Vector2(340f, 48f));
            _seedInput.text = GameManager.Instance != null ? GameManager.Instance.DefaultSeed.ToString() : "20240711";
            _seedHint = MakeText(panel.transform, "", new Vector2(0.5f, 0.48f), Vector2.zero,
                14, UIFactory.MutedColor, TextAlignment.Center);
            _seedHint.gameObject.SetActive(false);

            _playButton = MakeButton(panel.transform, "ИГРАТЬ", new Vector2(0.5f, 0.40f), new Vector2(340f, 50f),
                new Color(0.20f, 0.48f, 0.32f, 0.92f));
            _playButton.onClick.AddListener(StartGameFromInput);
            _continueButton = MakeButton(panel.transform, "ПРОДОЛЖИТЬ", new Vector2(0.5f, 0.29f), new Vector2(340f, 44f),
                new Color(0.20f, 0.36f, 0.42f, 0.90f));
            _continueButton.onClick.AddListener(() => { if (GameManager.Instance != null) GameManager.Instance.ContinueGame(); });
            _continueButton.gameObject.SetActive(GameManager.Instance != null && GameManager.Instance.HasSavedGame());
            var settingsButton = MakeButton(panel.transform, "НАСТРОЙКИ", new Vector2(0.5f, 0.18f), new Vector2(340f, 44f),
                new Color(0.24f, 0.30f, 0.40f, 0.90f));
            settingsButton.onClick.AddListener(() => ShowSettings(false));
            _quitButton = MakeButton(panel.transform, "ВЫХОД", new Vector2(0.5f, 0.07f), new Vector2(340f, 38f),
                new Color(0.34f, 0.25f, 0.30f, 0.88f));
            _quitButton.onClick.AddListener(() => Application.Quit());
        }

        void StartGameFromInput()
        {
            if (GameManager.Instance == null) return;
            int seed = int.TryParse(_seedInput != null ? _seedInput.text : null, out var parsed)
                ? parsed : GameManager.Instance.DefaultSeed;
            GameManager.Instance.StartGame(seed);
        }

        // ---------- pause menu ----------
        void BuildPauseMenu()
        {
            _pauseRoot = BuildRoot("PauseRoot");
            _pauseGroup = BuildGroup(_pauseRoot.transform);
            _pauseGroup.alpha = 0f;
            SetGroupInteraction(_pauseGroup, false);

            var blurGo = new GameObject("Blur", typeof(RectTransform), typeof(RawImage));
            blurGo.transform.SetParent(_pauseGroup.transform, false);
            var bgr = (RectTransform)blurGo.transform;
            bgr.anchorMin = Vector2.zero; bgr.anchorMax = Vector2.one;
            bgr.offsetMin = Vector2.zero; bgr.offsetMax = Vector2.zero;
            _blurBackground = blurGo.GetComponent<RawImage>();
            _blurBackground.raycastTarget = false;
            _blurBackground.color = new Color(0.05f, 0.07f, 0.12f, 0.72f);

            var panel = MakePanel(_pauseGroup.transform, new Vector2(0.5f, 0.5f), new Vector2(460f, 560f));
            panel.GetComponent<Image>().color = new Color(0.018f, 0.035f, 0.055f, 0.86f);
            _pauseTitle = MakeText(panel.transform, "ПАУЗА", new Vector2(0.5f, 0.91f), Vector2.zero,
                36, Color.white, TextAlignment.Center);
            MakeText(panel.transform, "ИГРА ПРИОСТАНОВЛЕНА", new Vector2(0.5f, 0.83f), Vector2.zero,
                14, UIFactory.MutedColor, TextAlignment.Center);
            _resumeButton = MakeButton(panel.transform, "ПРОДОЛЖИТЬ", new Vector2(0.5f, 0.70f), new Vector2(320f, 48f),
                new Color(0.20f, 0.48f, 0.32f, 0.92f));
            _resumeButton.onClick.AddListener(() => { if (GameManager.Instance != null) GameManager.Instance.Resume(); });
            var settingsButton = MakeButton(panel.transform, "НАСТРОЙКИ", new Vector2(0.5f, 0.58f), new Vector2(320f, 44f),
                new Color(0.24f, 0.30f, 0.40f, 0.90f));
            settingsButton.onClick.AddListener(() => ShowSettings(true));
            var saveButton = MakeButton(panel.transform, "СОХРАНИТЬ", new Vector2(0.5f, 0.46f), new Vector2(320f, 44f),
                new Color(0.20f, 0.36f, 0.42f, 0.90f));
            saveButton.onClick.AddListener(() => { if (GameManager.Instance != null) GameManager.Instance.SaveGame(); });
            _restartButton = MakeButton(panel.transform, "НОВЫЙ МИР", new Vector2(0.5f, 0.34f), new Vector2(320f, 44f),
                new Color(0.35f, 0.45f, 0.60f, 0.90f));
            _restartButton.onClick.AddListener(() => { if (GameManager.Instance != null) GameManager.Instance.RestartWorld(); });
            _quitMenuButton = MakeButton(panel.transform, "В ГЛАВНОЕ МЕНЮ", new Vector2(0.5f, 0.22f), new Vector2(320f, 44f),
                new Color(0.34f, 0.25f, 0.30f, 0.90f));
            _quitMenuButton.onClick.AddListener(() => { if (GameManager.Instance != null) GameManager.Instance.QuitToMenu(); });
            var loadButton = MakeButton(panel.transform, "ЗАГРУЗИТЬ", new Vector2(0.5f, 0.10f), new Vector2(320f, 38f),
                new Color(0.32f, 0.28f, 0.42f, 0.90f));
            loadButton.onClick.AddListener(() => { if (GameManager.Instance != null) GameManager.Instance.LoadGame(); });
        }

        void CaptureBlur()
        {
            if (_blurBackground == null) return;
            var cam = Camera.main != null ? Camera.main : (Player != null ? Player.ActiveCamera : null);
            if (cam == null || Screen.width <= 0 || Screen.height <= 0) return;

            int w = Mathf.Max(64, Screen.width / 8);
            int h = Mathf.Max(36, Screen.height / 8);
            var rt = RenderTexture.GetTemporary(w, h, 16, RenderTextureFormat.ARGB32);
            var previousTarget = cam.targetTexture;
            var previousActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                if (_blurTexture != null) Destroy(_blurTexture);
                _blurTexture = new Texture2D(w, h, TextureFormat.RGBA32, false);
                _blurTexture.filterMode = FilterMode.Bilinear;
                _blurTexture.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                _blurTexture.Apply();
                _blurBackground.texture = _blurTexture;
                _blurBackground.color = new Color(0.5f, 0.55f, 0.65f, 0.85f);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[LestingCraft] Pause blur unavailable: " + e.Message);
                _blurBackground.texture = null;
                _blurBackground.color = new Color(0.05f, 0.07f, 0.12f, 0.82f);
            }
            finally
            {
                cam.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        // ---------- HUD ----------
        void BuildHUD()
        {
            _hudRoot = BuildRoot("HUDRoot");
            _hudGroup = BuildGroup(_hudRoot.transform);
            _hudGroup.alpha = 0f;
            SetGroupInteraction(_hudGroup, false);

            var hbGo = new GameObject("Hotbar", typeof(RectTransform));
            hbGo.transform.SetParent(_hudGroup.transform, false);
            _hotbarRoot = hbGo.transform;
            var hbr = (RectTransform)_hotbarRoot;
            hbr.anchorMin = new Vector2(0.5f, 0f);
            hbr.anchorMax = new Vector2(0.5f, 0f);
            hbr.pivot = new Vector2(0.5f, 0.5f);
            hbr.sizeDelta = new Vector2(540, 70);
            hbr.anchoredPosition = Vector2.zero;

            _slots = new GameObject[9];
            _slotLabels = new TMP_Text[9];
            const int slotSize = 56;
            const float spacing = 10f;
            float total = 9 * slotSize + 8 * spacing;
            for (int i = 0; i < 9; i++)
            {
                var slotGo = new GameObject($"Slot{i + 1}", typeof(RectTransform), typeof(Image));
                slotGo.transform.SetParent(_hotbarRoot, false);
                var r = (RectTransform)slotGo.transform;
                r.anchorMin = new Vector2(0.5f, 0.5f);
                r.anchorMax = new Vector2(0.5f, 0.5f);
                r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(slotSize, slotSize);
                r.anchoredPosition = new Vector2(-total / 2f + slotSize / 2f + i * (slotSize + spacing), 0f);
                var img = slotGo.GetComponent<Image>();
                img.sprite = _roundedDark;
                img.color = new Color(0.15f, 0.18f, 0.26f, 0.6f);
                img.raycastTarget = false;
                _slots[i] = slotGo;
                _slotLabels[i] = MakeText(slotGo.transform, (i + 1).ToString(), new Vector2(0.5f, 0.5f),
                    Vector2.zero, 18, Color.white, TextAlignment.Center);
            }

            _selectedBlockLabel = MakeText(_hudGroup.transform, "Grass", new Vector2(0.5f, 0f),
                new Vector2(0, 88), 16, new Color(0.9f, 0.92f, 0.98f), TextAlignment.Center);

            var stats = new GameObject("Stats", typeof(RectTransform));
            stats.transform.SetParent(_hudGroup.transform, false);
            var sr = (RectTransform)stats.transform;
            sr.anchorMin = new Vector2(1, 0); sr.anchorMax = new Vector2(1, 0);
            sr.pivot = new Vector2(1, 0.5f); sr.sizeDelta = new Vector2(260, 70);
            sr.anchoredPosition = new Vector2(-20, 92);
            _healthBar = MakeBar(stats.transform, "Health", 44, new Color(0.22f, 0.72f, 0.28f, 0.9f));
            _staminaBar = MakeBar(stats.transform, "Stamina", 12, new Color(0.25f, 0.55f, 0.85f, 0.9f));

            _debugText = MakeText(_hudGroup.transform, "", new Vector2(0, 1), new Vector2(14, -14),
                13, new Color(0.85f, 0.9f, 0.95f, 0.92f), TextAlignment.Left);
            _debugText.gameObject.SetActive(false);
            _debugVisible = false;
            HighlightSlot(0);
            // Survival HUD replaces these legacy placeholders. Keep the debug
            // overlay in this root, but hide the old hotbar and fake stat bars.
            if (_hotbarRoot != null) _hotbarRoot.gameObject.SetActive(false);
            if (_selectedBlockLabel != null) _selectedBlockLabel.gameObject.SetActive(false);
            // Hide the complete legacy stats block, including stamina. Hiding
            // only Health leaves a blue bar visible behind survival HUD icons.
            stats.SetActive(false);
        }

        Image MakeBar(Transform parent, string label, float y, Color color)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = new Vector2(0, 0.5f); r.anchorMax = new Vector2(0, 0.5f);
            r.pivot = new Vector2(0, 0.5f); r.sizeDelta = new Vector2(240, 18);
            r.anchoredPosition = new Vector2(0, y);
            var background = go.GetComponent<Image>();
            background.sprite = _roundedDark;
            background.color = new Color(0.1f, 0.12f, 0.18f, 0.7f);
            background.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(go.transform, false);
            var fr = (RectTransform)fillGo.transform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one;
            fr.offsetMin = new Vector2(5, 3); fr.offsetMax = new Vector2(-5, -3);
            var fill = fillGo.GetComponent<Image>();
            fill.sprite = _roundedWhite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.color = color;
            fill.raycastTarget = false;
            return fill;
        }

        // ---------- shared UI builders ----------
        RectTransform MakePanel(Transform parent, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = anchor; r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = _roundedWhite;
            img.color = new Color(0.025f, 0.045f, 0.070f, 0.82f);
            img.raycastTarget = false;
            var shadow = go.GetComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.45f);
            shadow.effectDistance = new Vector2(8f, 8f);
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.45f, 0.68f, 0.72f, 0.22f);
            outline.effectDistance = new Vector2(1.5f, 1.5f);
            outline.useGraphicAlpha = true;
            return r;
        }

        TMP_Text MakeText(Transform parent, string text, Vector2 anchor, Vector2 offset, int size, Color color, TextAlignment align)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = anchor; r.anchorMax = anchor;
            r.pivot = align == TextAlignment.Left ? new Vector2(0, 1) : new Vector2(0.5f, 0.5f);
            // TMP needs enough vertical room for large titles; a fixed 40 px
            // rect made 34–40 px headings render as empty ellipsis boxes.
            r.sizeDelta = new Vector2(400, Mathf.Max(40f, size * 1.5f));
            r.anchoredPosition = offset;
            var tm = go.GetComponent<TMP_Text>();
            tm.text = text;
            tm.fontSize = size;
            tm.color = color;
            tm.alignment = align == TextAlignment.Left ? TextAlignmentOptions.Left
                : align == TextAlignment.Right ? TextAlignmentOptions.Right
                : TextAlignmentOptions.Center;
            tm.raycastTarget = false;
            tm.enableAutoSizing = false;
            tm.overflowMode = TextOverflowModes.Ellipsis;
            tm.margin = new Vector4(2, 2, 2, 2);
            _allTexts.Add(tm);
            return tm;
        }

        TMP_InputField MakeInputField(Transform parent, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject("SeedField", typeof(RectTransform), typeof(TMP_InputField), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = anchor; r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = _roundedDark;
            img.color = new Color(0.08f, 0.1f, 0.16f, 0.8f);

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(go.transform, false);
            var tr = (RectTransform)textGo.transform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(10, 4); tr.offsetMax = new Vector2(-10, -4);
            var text = textGo.GetComponent<TextMeshProUGUI>();
            text.color = Color.white;
            text.fontSize = 22;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            _allTexts.Add(text);

            var input = go.GetComponent<TMP_InputField>();
            input.textComponent = text;
            input.text = "";
            input.characterLimit = 12;
            return input;
        }

        Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 size, Color color)
        {
            // Image and TextMeshProUGUI are separate Graphics. Keeping the
            // label on a child avoids adding two Graphic components to one
            // GameObject and gives the button a reliable hit target.
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = anchor; r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = _aiButtonSprite;
            img.color = color;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            // Use the explicit translucent fill. ColorTint can multiply the
            // fill twice in some standalone/UI rasterizer combinations.
            btn.transition = Selectable.Transition.None;
            btn.colors = new ColorBlock
            {
                normalColor = color,
                highlightedColor = new Color(Mathf.Min(1f, color.r * 1.2f), Mathf.Min(1f, color.g * 1.2f), Mathf.Min(1f, color.b * 1.2f), 1f),
                pressedColor = new Color(color.r * 0.7f, color.g * 0.7f, color.b * 0.7f, 1f),
                disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.5f)
            };

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(go.transform, false);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            var tm = labelGo.GetComponent<TextMeshProUGUI>();
            tm.text = label;
            tm.fontSize = 20;
            tm.color = Color.white;
            tm.alignment = TextAlignmentOptions.Center;
            tm.raycastTarget = false;
            tm.margin = new Vector4(4, 4, 4, 4);
            _allTexts.Add(tm);
            return btn;
        }

        void HighlightSlot(int i)
        {
            if (_slots == null || i < 0 || i >= _slots.Length) return;
            _selectedSlot = i;
            for (int k = 0; k < _slots.Length; k++)
            {
                var img = _slots[k].GetComponent<Image>();
                img.color = k == i
                    ? new Color(0.55f, 0.62f, 0.85f, 0.95f)
                    : new Color(0.15f, 0.18f, 0.26f, 0.6f);
            }
            if (_interaction != null) _interaction.SelectSlot(i);
            if (_selectedBlockLabel != null && _interaction != null)
                _selectedBlockLabel.text = BlockDatabase.Get(_interaction.SelectedBlock).name;
        }

        // ---------- state ----------
        static void SetGroupInteraction(CanvasGroup group, bool visible)
        {
            if (group == null) return;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }

        public void ShowMainMenu()
        {
            ResetSettings();
            if (_continueButton != null)
                _continueButton.gameObject.SetActive(GameManager.Instance != null && GameManager.Instance.HasSavedGame());
            SetGroupInteraction(_mainMenuGroup, true);
            SetGroupInteraction(_pauseGroup, false);
            SetGroupInteraction(_hudGroup, false);
            _pauseGroup.alpha = 0f;
            _hudGroup.alpha = 0f;
            _debugText.gameObject.SetActive(false);
            _debugVisible = false;
            _mainMenuGroup.alpha = 0f;
            LeanFade(_mainMenuGroup, 1f, 0.35f);
        }

        public void ShowPauseMenu()
        {
            ResetSettings();
            CaptureBlur();
            SetGroupInteraction(_mainMenuGroup, false);
            SetGroupInteraction(_pauseGroup, true);
            SetGroupInteraction(_hudGroup, false);
            _mainMenuGroup.alpha = 0f;
            _hudGroup.alpha = 0f;
            _pauseGroup.alpha = 0f;
            LeanFade(_pauseGroup, 1f, 0.25f);
        }

        public void HidePauseMenu()
        {
            SetGroupInteraction(_pauseGroup, false);
            LeanFade(_pauseGroup, 0f, 0.2f);
            SetGroupInteraction(_hudGroup, true);
            LeanFade(_hudGroup, 1f, 0.2f);
        }

        public void HideAll()
        {
            ResetSettings();
            SetGroupInteraction(_mainMenuGroup, false);
            SetGroupInteraction(_pauseGroup, false);
            SetGroupInteraction(_hudGroup, true);
            LeanFade(_mainMenuGroup, 0f, 0.25f);
            LeanFade(_pauseGroup, 0f, 0.2f);
            LeanFade(_hudGroup, 1f, 0.25f);
        }

        void LeanFade(CanvasGroup group, float target, float time)
        {
            if (group == null) return;
            // StopCoroutine needs the original Coroutine handle. Creating a
            // new IEnumerator here does not reliably cancel the previous fade,
            // leaving two fades fighting over the same CanvasGroup alpha.
            if (_fades.TryGetValue(group, out var previous) && previous != null)
                StopCoroutine(previous);
            _fades[group] = StartCoroutine(Fade(group, target, time));
        }

        IEnumerator Fade(CanvasGroup group, float target, float time)
        {
            float start = group.alpha;
            if (time <= 0f) { group.alpha = target; yield break; }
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
            if (HandleSettingsInput()) return;
            if (Player == null || Chunks == null) return;
            if (GameManager.Instance != null && (GameManager.Instance.State != GameManager.GameState.Playing || GameManager.Instance.UIOpen)) return;
            UpdateHotbarInput();
            UpdateStats();
            UpdateDebug();
        }

        void UpdateHotbarInput()
        {
            for (int i = 0; i < 9; i++)
            {
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) HighlightSlot(i);
            }
        }

        void UpdateStats()
        {
            // Legacy bars are hidden by the survival HUD. Never simulate a
            // second health/hunger model here; read the real player component.
            var survival = Player.GetComponent<PlayerSurvival>();
            if (survival == null) return;
            _health = survival.Stats.Health;
            if (_healthBar != null) _healthBar.fillAmount = _health / SurvivalStats.MaxHealth;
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
            _fpsFrames++;
            if (_fpsTimer >= 0.5f)
            {
                _fps = _fpsFrames / _fpsTimer;
                _fpsTimer = 0f;
                _fpsFrames = 0;
            }

            var pos = Player.transform.position;
            int cx = ChunkManager.WorldXToChunk(pos.x), cz = ChunkManager.WorldZToChunk(pos.z);
            int blockX = Mathf.FloorToInt(pos.x), blockY = Mathf.FloorToInt(pos.y + 1), blockZ = Mathf.FloorToInt(pos.z);
            byte top = Chunks.GetBlock(blockX, blockY, blockZ);
            string blockName = top == 0 ? "Air" : BlockDatabase.Get(top).name;
            _debugText.text =
                $"FPS: {_fps:F0}\n" +
                $"Pos: {pos.x:F1} {pos.y:F1} {pos.z:F1}\n" +
                $"Chunk: {cx},{cz} | loaded: {Chunks.ChunkCount}\n" +
                $"Mode: {(Player.FlyMode ? "FLY" : "WALK")}\n" +
                $"Block: {blockName}\n" +
                $"Seed: {GameManager.Instance.ActiveSeed}";
        }
    }
}
