using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LestingCraft
{
    public partial class UIManager
    {
        GameObject _settingsRoot;
        CanvasGroup _settingsGroup;
        bool _settingsReturnToPause;

        // GameManager uses this to keep Escape from also resuming the game
        // while the settings screen is open.
        public bool SettingsVisible => _settingsGroup != null && _settingsGroup.interactable;

        void BuildSettingsMenu()
        {
            _settingsRoot = BuildRoot("SettingsRoot");
            _settingsGroup = BuildGroup(_settingsRoot.transform);
            _settingsGroup.alpha = 0f;
            SetGroupInteraction(_settingsGroup, false);

            var dimGo = new GameObject("SettingsDim", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(_settingsGroup.transform, false);
            var dimRect = (RectTransform)dimGo.transform;
            dimRect.anchorMin = Vector2.zero; dimRect.anchorMax = Vector2.one;
            dimRect.offsetMin = Vector2.zero; dimRect.offsetMax = Vector2.zero;
            var dim = dimGo.GetComponent<Image>();
            // No sprite: a full-screen dimmer must not have rounded corners.
            dim.sprite = null;
            dim.color = new Color(0.005f, 0.012f, 0.025f, 0.46f);
            dim.raycastTarget = true;

            var panel = MakePanel(_settingsGroup.transform, Vector2.one * 0.5f, new Vector2(760f, 560f));
            panel.GetComponent<Image>().color = new Color(0.025f, 0.045f, 0.070f, 0.90f);
            MakeText(panel.transform, "НАСТРОЙКИ", new Vector2(0.5f, 0.91f), Vector2.zero,
                34, Color.white, TextAlignment.Center);
            MakeText(panel.transform, "УПРАВЛЕНИЕ", new Vector2(0.5f, 0.82f), Vector2.zero,
                16, UIFactory.AccentColor, TextAlignment.Center);

            var controls = MakeText(panel.transform,
                "WASD — движение\n" +
                "Shift — бег\n" +
                "Space — прыжок\n" +
                "F — ходьба / полёт\n" +
                "V — вид от первого / третьего лица\n" +
                "E — инвентарь\n" +
                "C — крафт\n" +
                "T — локальный чат\n" +
                "N — никнейм\n" +
                "F5 / F9 — сохранить / загрузить\n" +
                "F3 — отладочная информация\n" +
                "Esc — назад / пауза",
                new Vector2(0.5f, 0.76f), new Vector2(-305f, -10f),
                18, UIFactory.TextColor, TextAlignment.Left);
            var controlsRect = (RectTransform)controls.transform;
            controlsRect.sizeDelta = new Vector2(650f, 330f);
            controlsRect.anchoredPosition = new Vector2(-305f, -10f);
            controls.overflowMode = TextOverflowModes.Overflow;

            var backButton = MakeButton(panel.transform, "НАЗАД", new Vector2(0.5f, 0.08f), new Vector2(230f, 46f),
                new Color(0.20f, 0.42f, 0.32f, 0.90f));
            backButton.onClick.AddListener(HideSettings);
        }

        public void ShowSettings(bool fromPause)
        {
            if (_settingsGroup == null) return;
            _settingsReturnToPause = fromPause;
            StopFade(_mainMenuGroup); StopFade(_pauseGroup); StopFade(_hudGroup);
            SetGroupInteraction(_mainMenuGroup, false);
            SetGroupInteraction(_pauseGroup, false);
            SetGroupInteraction(_hudGroup, false);
            if (_mainMenuGroup != null) _mainMenuGroup.alpha = 0f;
            if (_pauseGroup != null) _pauseGroup.alpha = 0f;
            if (_hudGroup != null) _hudGroup.alpha = 0f;
            _settingsGroup.alpha = 0f;
            SetGroupInteraction(_settingsGroup, true);
            LeanFade(_settingsGroup, 1f, 0.20f);
        }

        public void HideSettings()
        {
            if (_settingsGroup == null) return;
            bool returnToPause = _settingsReturnToPause;
            if (GameManager.Instance != null) GameManager.Instance.SuppressPauseForFrame();
            StopFade(_settingsGroup);
            SetGroupInteraction(_settingsGroup, false);
            LeanFade(_settingsGroup, 0f, 0.15f);
            StopFade(_mainMenuGroup); StopFade(_pauseGroup); StopFade(_hudGroup);
            if (_mainMenuGroup != null) _mainMenuGroup.alpha = 0f;
            if (_pauseGroup != null) _pauseGroup.alpha = 0f;
            if (_hudGroup != null) _hudGroup.alpha = 0f;
            if (returnToPause)
            {
                SetGroupInteraction(_mainMenuGroup, false);
                SetGroupInteraction(_pauseGroup, true);
                SetGroupInteraction(_hudGroup, false);
                LeanFade(_pauseGroup, 1f, 0.20f);
            }
            else
            {
                SetGroupInteraction(_mainMenuGroup, true);
                SetGroupInteraction(_pauseGroup, false);
                SetGroupInteraction(_hudGroup, false);
                LeanFade(_mainMenuGroup, 1f, 0.20f);
            }
            _settingsReturnToPause = false;
        }

        void ResetSettings()
        {
            if (_settingsGroup == null) return;
            StopFade(_settingsGroup);
            _settingsGroup.alpha = 0f;
            SetGroupInteraction(_settingsGroup, false);
            _settingsReturnToPause = false;
        }

        bool HandleSettingsInput()
        {
            if (!SettingsVisible) return false;
            if (Input.GetKeyDown(KeyCode.Escape)) HideSettings();
            return true;
        }

        void StopFade(CanvasGroup group)
        {
            if (group == null) return;
            if (_fades.TryGetValue(group, out var previous) && previous != null)
            {
                StopCoroutine(previous);
                _fades.Remove(group);
            }
        }
    }
}
