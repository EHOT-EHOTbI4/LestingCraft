using UnityEngine;
using UnityEngine.Rendering;

namespace LestingCraft
{
    public class PlayerNickname : MonoBehaviour
    {
        public PlayerProfile Profile;
        public PlayerController Player;
        public Camera PlayerCamera;

        TextMesh _label;
        MeshRenderer _renderer;
        bool _diagnosticHidden;

        void Start()
        {
            if (Profile == null) Profile = GetComponent<PlayerProfile>();
            if (Player == null) Player = GetComponent<PlayerController>();
            if (PlayerCamera == null && Player != null) PlayerCamera = Player.PlayerCamera;
            if (Profile == null || Player == null) return;
            var go = new GameObject("PlayerNickname");
            go.transform.SetParent(Player.transform, false);
            _label = go.AddComponent<TextMesh>();
            _label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            _label.anchor = TextAnchor.MiddleCenter;
            _label.alignment = TextAlignment.Center;
            _label.fontSize = 42;
            _label.characterSize = 0.004f;
            _label.color = Color.white;
            _label.wordWrap = false;
            _renderer = go.GetComponent<MeshRenderer>();
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            Profile.NicknameChanged += OnNicknameChanged;
            OnNicknameChanged(Profile.Nickname);
            if (_diagnosticHidden && _renderer != null) _renderer.enabled = false;
        }

        void OnDestroy()
        {
            if (Profile != null) Profile.NicknameChanged -= OnNicknameChanged;
        }

        void OnNicknameChanged(string nickname) { if (_label != null) _label.text = nickname; }

        public void SetDiagnosticHidden(bool hidden)
        {
            _diagnosticHidden = hidden;
            if (_renderer != null) _renderer.enabled = false;
        }

        void Update()
        {
            if (_diagnosticHidden || _label == null || Player == null || PlayerCamera == null) return;
            Vector3 position = Player.transform.position + Vector3.up * 2.12f;
            transform.position = position;
            float distance = Vector3.Distance(position, PlayerCamera.transform.position);
            bool visible = distance > 0.8f && distance < 28f && !(Player.Dead);
            if (_renderer != null) _renderer.enabled = visible;
            if (!visible || distance < 0.001f) return;
            Vector3 direction = PlayerCamera.transform.position - position;
            if (direction.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }
    }
}
