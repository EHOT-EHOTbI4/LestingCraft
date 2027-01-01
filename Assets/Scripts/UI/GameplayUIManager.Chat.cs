using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LestingCraft
{
    public partial class GameplayUIManager
    {
        RectTransform _chatPanel, _nicknamePanel, _chatContent;
        TMP_InputField _chatInput, _nicknameInput;
        TMP_Text _nicknameError;
        ScrollRect _chatScroll;

        void BuildChatPanel()
        {
            _chatRoot = _ui.FullRoot(CanvasRoot, "LocalChatPanel").gameObject;
            _chatPanel = _ui.Panel(_chatRoot.transform, "ChatWindow", new Vector2(0.5f, 0f), new Vector2(0f, 180f), new Vector2(760f, 320f), new Color(0.045f, 0.060f, 0.09f, 0.94f)).rectTransform;
            _ui.Text(_chatPanel, "ЛОКАЛЬНЫЙ ЧАТ  ·  ОФЛАЙН", new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(600f, 28f), 16, UIFactory.AccentColor);
            _ui.Button(_chatPanel, "X", new Vector2(1f, 1f), new Vector2(-25f, -25f), new Vector2(36f, 36f), new Color(0.35f, 0.20f, 0.24f), ClosePanels);
            _ui.Scroll(_chatPanel, "ChatHistory", Vector2.one * 0.5f, new Vector2(0f, 35f), new Vector2(710f, 190f), out _chatContent);
            _chatScroll = _chatContent.parent.parent.GetComponent<ScrollRect>();
            _chatInput = _ui.Input(_chatPanel, "", new Vector2(0.5f, 0f), new Vector2(-75f, 45f), new Vector2(520f, 42f), ChatSystem.MaxMessageLength, "Сообщение локальному чату");
            _chatInput.onSubmit.AddListener(OnChatSubmit);
            _ui.Button(_chatPanel, "Отправить", new Vector2(0.5f, 0f), new Vector2(275f, 45f), new Vector2(150f, 42f), new Color(0.20f, 0.42f, 0.30f), SendChat);
            _ui.Text(_chatPanel, "Сообщения видны только вам и системе. Сетевой multiplayer пока не подключён.",
                new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(700f, 20f), 12, UIFactory.MutedColor);
            _chatRoot.SetActive(false);
        }

        void OnChatSubmit(string value) => SendChat();

        public void SendChat()
        {
            if (Game == null || Game.Chat == null || _chatInput == null) return;
            string nickname = Player != null && Player.GetComponent<PlayerProfile>() != null
                ? Player.GetComponent<PlayerProfile>().Nickname : "Player";
            if (!Game.Chat.TrySendLocal(_chatInput.text, nickname))
            {
                OnStatus("Сообщение пусто или длиннее 240 символов");
                return;
            }
            _chatInput.text = "";
            RefreshChatHistory();
            var audio = FindAnyObjectByType<GameAudio>();
            if (audio != null) audio.PlayUI("move");
        }

        public void RefreshChatHistory()
        {
            if (_chatContent == null || Game == null || Game.Chat == null) return;
            for (int i = _chatContent.childCount - 1; i >= 0; i--) Destroy(_chatContent.GetChild(i).gameObject);
            var history = Game.Chat.History;
            for (int i = 0; i < history.Count; i++)
            {
                var message = history[i];
                string value = "[" + message.Timestamp.ToString("HH:mm") + "] " + message.Sender + ": " + message.Text;
                var text = _ui.Text(_chatContent, value, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(680f, 42f), 14,
                    message.Kind == ChatMessageKind.System ? UIFactory.AccentColor : UIFactory.TextColor, TextAlignmentOptions.Left);
                text.overflowMode = TextOverflowModes.Overflow;
                text.enableWordWrapping = true;
                var layout = text.gameObject.AddComponent<LayoutElement>();
                layout.preferredHeight = Mathf.Max(42f, 18f * Mathf.CeilToInt(value.Length / 82f));
            }
            Canvas.ForceUpdateCanvases();
            if (_chatScroll != null) _chatScroll.verticalNormalizedPosition = 0f;
        }

        void BuildNicknamePanel()
        {
            _nicknameRoot = _ui.FullRoot(CanvasRoot, "NicknamePanel").gameObject;
            var dim = _ui.Image(_nicknameRoot.transform, "Dim", _ui.WhiteSprite, Vector2.one * 0.5f, Vector2.zero, new Vector2(10f, 10f), new Color(0f, 0f, 0f, 0.55f));
            var dimRect = (RectTransform)dim.transform;
            dimRect.anchorMin = Vector2.zero; dimRect.anchorMax = Vector2.one; dimRect.offsetMin = Vector2.zero; dimRect.offsetMax = Vector2.zero;
            dim.raycastTarget = true;
            _nicknamePanel = _ui.Panel(_nicknameRoot.transform, "NicknameWindow", Vector2.one * 0.5f, Vector2.zero, new Vector2(480f, 270f)).rectTransform;
            _ui.Text(_nicknamePanel, "ИГРОВОЙ НИКНЕЙМ", new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(400f, 38f), 23, UIFactory.TextColor);
            _nicknameInput = _ui.Input(_nicknamePanel, "Player", Vector2.one * 0.5f, new Vector2(0f, 45f), new Vector2(360f, 46f), PlayerProfile.MaxNicknameLength, "Буквы, цифры, _");
            _nicknameInput.onSubmit.AddListener(_ => SaveNickname());
            _nicknameError = _ui.Text(_nicknamePanel, "", Vector2.one * 0.5f, new Vector2(0f, -5f), new Vector2(400f, 28f), 14, new Color(0.95f, 0.45f, 0.40f));
            _ui.Button(_nicknamePanel, "Сохранить", Vector2.one * 0.5f, new Vector2(-95f, -85f), new Vector2(180f, 44f), new Color(0.20f, 0.42f, 0.30f), SaveNickname);
            _ui.Button(_nicknamePanel, "Отмена", Vector2.one * 0.5f, new Vector2(95f, -85f), new Vector2(180f, 44f), new Color(0.30f, 0.32f, 0.38f), ClosePanels);
            _nicknameRoot.SetActive(false);
        }

        void SaveNickname()
        {
            if (Player == null || _nicknameInput == null) return;
            var profile = Player.GetComponent<PlayerProfile>();
            if (profile == null) return;
            if (!profile.SetNickname(_nicknameInput.text))
            {
                PlayerProfile.TryValidateNickname(_nicknameInput.text, out _, out string error);
                _nicknameError.text = error;
                return;
            }
            _nicknameError.text = "";
            Game.Chat?.AddSystem("Никнейм изменён: " + profile.Nickname);
            Game.SaveGame();
            ClosePanels();
        }

        void BuildDeathPanel()
        {
            _deathRoot = _ui.FullRoot(CanvasRoot, "DeathPanel").gameObject;
            var dim = _ui.Image(_deathRoot.transform, "Dim", _ui.WhiteSprite, Vector2.one * 0.5f, Vector2.zero, new Vector2(10f, 10f), new Color(0.16f, 0.015f, 0.025f, 0.82f));
            var dimRect = (RectTransform)dim.transform;
            dimRect.anchorMin = Vector2.zero; dimRect.anchorMax = Vector2.one; dimRect.offsetMin = Vector2.zero; dimRect.offsetMax = Vector2.zero;
            dim.raycastTarget = true;
            var panel = _ui.Panel(_deathRoot.transform, "DeathWindow", Vector2.one * 0.5f, Vector2.zero, new Vector2(500f, 310f), new Color(0.10f, 0.055f, 0.075f, 0.98f));
            _ui.Text(panel.transform, "ВЫ ПОГИБЛИ", Vector2.one * 0.5f, new Vector2(0f, 90f), new Vector2(420f, 48f), 32, new Color(0.95f, 0.35f, 0.35f));
            _ui.Text(panel.transform, "Мир остаётся загруженным. Можно возродиться или вернуться в меню.",
                Vector2.one * 0.5f, new Vector2(0f, 30f), new Vector2(420f, 50f), 16, UIFactory.MutedColor);
            _ui.Button(panel.transform, "ВОЗРОДИТЬСЯ", Vector2.one * 0.5f, new Vector2(0f, -55f), new Vector2(260f, 50f), new Color(0.25f, 0.48f, 0.32f), RespawnPlayer);
            _ui.Button(panel.transform, "В ГЛАВНОЕ МЕНЮ", Vector2.one * 0.5f, new Vector2(0f, -120f), new Vector2(260f, 42f), new Color(0.30f, 0.25f, 0.32f), () => Game.QuitToMenu());
            _deathRoot.SetActive(false);
        }
    }
}
