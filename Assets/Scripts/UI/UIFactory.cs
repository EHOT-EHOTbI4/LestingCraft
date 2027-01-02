using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Unity.Scripting.LifecycleManagement;
using TMPro;

namespace LestingCraft
{
    // Shared runtime UI construction helpers. All visuals are generated locally;
    // no external font, texture or UI prefab is required by the survival stage.
    [NoAutoStaticsCleanup]
    public sealed class UIFactory
    {
        public readonly List<Texture2D> OwnedTextures = new List<Texture2D>();
        public readonly List<Sprite> OwnedSprites = new List<Sprite>();
        Sprite _panelSprite, _slotSprite, _whiteSprite, _buttonSprite;
        TMP_FontAsset _font;

        public static readonly Color PanelColor = new Color(0.035f, 0.055f, 0.085f, 0.78f);
        public static readonly Color SlotColor = new Color(0.14f, 0.18f, 0.25f, 0.88f);
        public static readonly Color AccentColor = new Color(0.36f, 0.72f, 0.48f, 1f);
        public static readonly Color TextColor = new Color(0.91f, 0.94f, 0.98f, 1f);
        public static readonly Color MutedColor = new Color(0.60f, 0.67f, 0.76f, 1f);
        public Sprite WhiteSprite => _whiteSprite;
        public bool HasFont => IsFontUsable(_font);

        public UIFactory()
        {
            _panelSprite = MakeRounded(128, 6, Color.white);
            _slotSprite = MakeRounded(64, 6, Color.white);
            _whiteSprite = MakeRounded(32, 2, Color.white);
            _buttonSprite = LoadButtonSprite() ?? _slotSprite;
            _font = LoadDefaultFont();
        }

        Sprite LoadButtonSprite()
        {
            var texture = Resources.Load<Texture2D>("UI/Buttons/button_background");
            if (texture == null) return null;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f);
            OwnedSprites.Add(sprite);
            return sprite;
        }

        public static string FontDiagnostic { get; private set; } = "";

        public static TMP_FontAsset LoadDefaultFont()
        {
            FontDiagnostic = "";
            // The editor bootstrap bakes this asset into Resources. Runtime
            // must only load it: creating a dynamic TMP font in a player needs
            // FontEngine and a source Font that are not reliably available.
            try
            {
                var projectAsset = Resources.Load<TMP_FontAsset>("Fonts/DejaVuSansSDF");
                FontDiagnostic += "projectAsset=" + (projectAsset != null) + ";";
                if (IsFontUsable(projectAsset))
                {
                    FontDiagnostic += "projectUsable=True;";
                    return projectAsset;
                }
                FontDiagnostic += "projectStatus=" + FontStatus(projectAsset) + ";";
            }
            catch (System.Exception e)
            {
                FontDiagnostic += "projectError=" + e.GetType().Name + ":" + e.Message + ";";
            }
            // TMP Settings and the source TTF are deliberately not runtime
            // fallbacks: a missing baked asset is a build error, not a reason
            // to initialize FontEngine in the player.
            return null;
        }

        public static bool IsFontUsable(TMP_FontAsset font)
        {
            if (font == null) return false;
            try
            {
                if (font.material == null || font.atlasTextures == null ||
                    font.atlasTextures.Length == 0 || font.atlasTextures[0] == null) return false;
                if (font.atlasTextures[0].width <= 1 || font.atlasTextures[0].height <= 1) return false;
                // These characters occur in the HUD and in Russian local chat.
                return font.HasCharacter('A') && font.HasCharacter('Я') && font.HasCharacter('ё') &&
                    font.HasCharacter('→') && font.HasCharacter('✓') && font.HasCharacter('—') && font.HasCharacter('×');
            }
            catch (System.Exception) { return false; }
        }

        static string FontStatus(TMP_FontAsset font)
        {
            if (font == null) return "null";
            try
            {
                int glyphs = font.characterTable != null ? font.characterTable.Count : -1;
                int width = font.atlasTextures != null && font.atlasTextures.Length > 0 && font.atlasTextures[0] != null
                    ? font.atlasTextures[0].width : -1;
                return "mode=" + font.atlasPopulationMode + ",glyphs=" + glyphs + ",atlas=" + width +
                    ",material=" + (font.material != null);
            }
            catch (System.Exception e) { return e.GetType().Name + ":" + e.Message; }
        }

        public RectTransform FullRoot(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            return rect;
        }

        public RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            Place(rect, anchor, position, size);
            return rect;
        }

        public static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor; rect.anchorMax = anchor; rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size; rect.anchoredPosition = position;
        }

        public Image Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color? color = null)
        {
            var rect = Rect(parent, name, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _panelSprite;
            image.color = color ?? PanelColor;
            image.raycastTarget = true;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.28f);
            shadow.effectDistance = new Vector2(4f, 4f);
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.55f, 0.72f, 0.80f, 0.14f);
            outline.effectDistance = new Vector2(1.5f, 1.5f);
            outline.useGraphicAlpha = true;
            return image;
        }

        public Image Slot(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = Rect(parent, name, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _slotSprite;
            image.color = SlotColor;
            image.raycastTarget = true;
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.45f, 0.60f, 0.70f, 0.20f);
            outline.effectDistance = new Vector2(1.5f, 1.5f);
            outline.useGraphicAlpha = true;
            return image;
        }

        public Image Image(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var rect = Rect(parent, name, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.color = color; image.raycastTarget = false;
            return image;
        }

        public TMP_Text Text(Transform parent, string value, Vector2 anchor, Vector2 position, Vector2 size,
            int fontSize = 18, Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rect = Rect(parent, "Text", anchor, position, size);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            if (_font != null) text.font = _font;
            text.fontSize = fontSize;
            text.color = color ?? TextColor;
            text.alignment = align;
            text.raycastTarget = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.richText = false;
            return text;
        }

        public Button Button(Transform parent, string label, Vector2 anchor, Vector2 position, Vector2 size,
            Color color, UnityAction action)
        {
            color = new Color(color.r, color.g, color.b, Mathf.Min(color.a, 0.82f));
            var rect = Rect(parent, "Button_" + label, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _buttonSprite; image.color = color; image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            // Keep the explicit fill instead of relying on a second color tint.
            button.transition = Selectable.Transition.None;
            button.colors = new ColorBlock
            {
                normalColor = color,
                highlightedColor = new Color(Mathf.Min(1f, color.r * 1.25f), Mathf.Min(1f, color.g * 1.25f), Mathf.Min(1f, color.b * 1.25f), color.a),
                pressedColor = new Color(color.r * 0.72f, color.g * 0.72f, color.b * 0.72f, color.a),
                disabledColor = new Color(0.25f, 0.28f, 0.33f, 0.75f)
            };
            if (action != null) button.onClick.AddListener(action);
            var text = Text(rect.transform, label, Vector2.one * 0.5f, Vector2.zero, size - new Vector2(12f, 4f), 17, TextColor);
            ((RectTransform)text.transform).anchorMin = Vector2.zero;
            ((RectTransform)text.transform).anchorMax = Vector2.one;
            ((RectTransform)text.transform).offsetMin = Vector2.zero;
            ((RectTransform)text.transform).offsetMax = Vector2.zero;
            return button;
        }

        public TMP_InputField Input(Transform parent, string value, Vector2 anchor, Vector2 position, Vector2 size,
            int characterLimit = 64, string placeholder = "")
        {
            var rect = Rect(parent, "Input", anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = _slotSprite; image.color = new Color(0.06f, 0.09f, 0.14f, 0.78f); image.raycastTarget = true;
            var input = rect.gameObject.AddComponent<TMP_InputField>();
            var textRect = Rect(rect.transform, "InputText", Vector2.one * 0.5f, Vector2.zero, size - new Vector2(20f, 8f));
            var text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            if (_font != null) text.font = _font;
            text.fontSize = 18; text.color = TextColor; text.alignment = TextAlignmentOptions.Left;
            text.raycastTarget = false; text.richText = false;
            input.textComponent = text;
            input.characterLimit = characterLimit;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.text = value ?? "";
            if (!string.IsNullOrEmpty(placeholder))
            {
                var placeRect = Rect(rect.transform, "Placeholder", Vector2.one * 0.5f, Vector2.zero, size - new Vector2(20f, 8f));
                var place = placeRect.gameObject.AddComponent<TextMeshProUGUI>();
                if (_font != null) place.font = _font;
                place.text = placeholder; place.fontSize = 17; place.color = MutedColor;
                place.alignment = TextAlignmentOptions.Left; place.raycastTarget = false;
                input.placeholder = place;
            }
            return input;
        }

        public ScrollRect Scroll(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, out RectTransform content)
        {
            var root = Rect(parent, name, anchor, position, size);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            var viewport = Rect(root.transform, "Viewport", Vector2.one * 0.5f, Vector2.zero, size);
            ((RectTransform)viewport.transform).anchorMin = Vector2.zero;
            ((RectTransform)viewport.transform).anchorMax = Vector2.one;
            ((RectTransform)viewport.transform).offsetMin = Vector2.zero;
            ((RectTransform)viewport.transform).offsetMax = Vector2.zero;
            var mask = viewport.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            var viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0.04f, 0.05f, 0.08f, 0.22f);
            viewportImage.raycastTarget = true;
            content = Rect(viewport.transform, "Content", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size.x - 12f, 10f));
            content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f); content.offsetMin = new Vector2(6f, 0f); content.offsetMax = new Vector2(-6f, 0f);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f; layout.padding = new RectOffset(4, 4, 4, 4);
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = false; scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;
            return scroll;
        }

        Sprite MakeRounded(int size, int radius, Color color)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x - center) - (size * 0.5f - radius);
                    float qy = Mathf.Abs(y - center) - (size * 0.5f - radius);
                    float distance = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    float alpha = distance <= radius ? color.a : 0f;
                    texture.SetPixel(x, y, new Color(color.r, color.g, color.b, alpha));
                }
            texture.Apply();
            OwnedTextures.Add(texture);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            OwnedSprites.Add(sprite);
            return sprite;
        }

        public void Dispose()
        {
            for (int i = 0; i < OwnedSprites.Count; i++) if (OwnedSprites[i] != null) Object.Destroy(OwnedSprites[i]);
            for (int i = 0; i < OwnedTextures.Count; i++) if (OwnedTextures[i] != null) Object.Destroy(OwnedTextures[i]);
            OwnedSprites.Clear(); OwnedTextures.Clear();
        }
    }
}
