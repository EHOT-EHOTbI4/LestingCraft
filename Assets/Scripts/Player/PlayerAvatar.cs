using UnityEngine;
using UnityEngine.Rendering;

namespace LestingCraft
{
    // Runtime voxel avatar. Every visible part is a real mesh; no capsule or
    // invisible camera substitute is used for the third-person player.
    public class PlayerAvatar : MonoBehaviour
    {
        public PlayerController Player;
        public BlockInteraction Interaction;
        public PlayerSurvival Survival;
        public Camera PlayerCamera;

        GameObject _modelRoot;
        GameObject _firstPersonRoot;
        Transform _torso, _head, _leftArm, _rightArm, _leftLeg, _rightLeg;
        Transform _fpLeft, _fpRight, _fpLeftHand, _fpRightHand, _heldItem;
        Material _heldMaterial;
        ItemId _lastItem = ItemId.None;
        float _phase;
        float _hurtTimer;
        float _landTimer;
        bool _diagnosticHidden;

        void Start()
        {
            if (Player == null) Player = GetComponent<PlayerController>();
            if (Interaction == null) Interaction = GetComponent<BlockInteraction>();
            if (Survival == null) Survival = GetComponent<PlayerSurvival>();
            if (PlayerCamera == null && Player != null) PlayerCamera = Player.PlayerCamera;
            if (Survival != null) Survival.Stats.Damaged += OnDamaged;
            if (Player != null) Player.Landed += OnLanded;
            BuildAvatar();
        }

        void OnDestroy()
        {
            if (Survival != null) Survival.Stats.Damaged -= OnDamaged;
            if (Player != null) Player.Landed -= OnLanded;
        }

        void BuildAvatar()
        {
            if (Player == null || Player.transform == null) return;
            _modelRoot = new GameObject("VoxelAvatar");
            _modelRoot.transform.SetParent(Player.transform, false);
            _modelRoot.transform.localPosition = Vector3.zero;

            Color cloth = new Color(0.20f, 0.48f, 0.42f);
            Color clothDark = new Color(0.13f, 0.30f, 0.29f);
            Color skin = new Color(0.78f, 0.58f, 0.40f);
            Color hair = new Color(0.20f, 0.12f, 0.08f);
            Color pants = new Color(0.20f, 0.25f, 0.38f);
            Color boots = new Color(0.12f, 0.10f, 0.09f);

            _torso = CreatePart("Torso", _modelRoot.transform, new Vector3(0f, 1.15f, 0f), Vector3.zero,
                new Vector3(0.55f, 0.55f, 0.28f), cloth);
            _head = CreatePart("Head", _modelRoot.transform, new Vector3(0f, 1.62f, 0f), Vector3.zero,
                new Vector3(0.42f, 0.42f, 0.42f), skin);
            CreateCube("Hair", _head, new Vector3(0f, 0.15f, -0.02f), new Vector3(0.44f, 0.13f, 0.44f), hair);
            CreateCube("EyeL", _head, new Vector3(-0.10f, 0.03f, 0.215f), new Vector3(0.055f, 0.07f, 0.018f), Color.black);
            CreateCube("EyeR", _head, new Vector3(0.10f, 0.03f, 0.215f), new Vector3(0.055f, 0.07f, 0.018f), Color.black);

            _leftArm = CreatePart("LeftArm", _modelRoot.transform, new Vector3(-0.36f, 1.40f, 0f), new Vector3(0f, -0.28f, 0f),
                new Vector3(0.18f, 0.56f, 0.18f), cloth);
            _rightArm = CreatePart("RightArm", _modelRoot.transform, new Vector3(0.36f, 1.40f, 0f), new Vector3(0f, -0.28f, 0f),
                new Vector3(0.18f, 0.56f, 0.18f), cloth);
            CreatePart("LeftHand", _leftArm, Vector3.zero, new Vector3(0f, -0.62f, 0f), new Vector3(0.20f, 0.18f, 0.20f), skin);
            CreatePart("RightHand", _rightArm, Vector3.zero, new Vector3(0f, -0.62f, 0f), new Vector3(0.20f, 0.18f, 0.20f), skin);

            _leftLeg = CreatePart("LeftLeg", _modelRoot.transform, new Vector3(-0.16f, 0.75f, 0f), new Vector3(0f, -0.35f, 0f),
                new Vector3(0.22f, 0.70f, 0.24f), pants);
            _rightLeg = CreatePart("RightLeg", _modelRoot.transform, new Vector3(0.16f, 0.75f, 0f), new Vector3(0f, -0.35f, 0f),
                new Vector3(0.22f, 0.70f, 0.24f), pants);
            CreateCube("LeftBoot", _leftLeg, new Vector3(0f, -0.72f, 0.06f), new Vector3(0.24f, 0.12f, 0.32f), boots);
            CreateCube("RightBoot", _rightLeg, new Vector3(0f, -0.72f, 0.06f), new Vector3(0.24f, 0.12f, 0.32f), boots);
            CreateCube("Belt", _torso, new Vector3(0f, -0.25f, 0f), new Vector3(0.57f, 0.09f, 0.30f), clothDark);

            if (PlayerCamera != null)
            {
                _firstPersonRoot = new GameObject("FirstPersonHands");
                _firstPersonRoot.transform.SetParent(PlayerCamera.transform, false);
                _firstPersonRoot.transform.localPosition = Vector3.zero;
                _fpLeft = CreateCube("FirstPersonLeftArm", _firstPersonRoot.transform, new Vector3(-0.32f, -0.28f, 0.55f),
                    new Vector3(0.14f, 0.14f, 0.48f), cloth).transform;
                _fpRight = CreateCube("FirstPersonRightArm", _firstPersonRoot.transform, new Vector3(0.32f, -0.28f, 0.55f),
                    new Vector3(0.14f, 0.14f, 0.48f), cloth).transform;
                _fpLeftHand = CreateCube("FirstPersonLeftHand", _firstPersonRoot.transform, new Vector3(-0.32f, -0.28f, 0.80f),
                    new Vector3(0.16f, 0.16f, 0.18f), skin).transform;
                _fpRightHand = CreateCube("FirstPersonRightHand", _firstPersonRoot.transform, new Vector3(0.32f, -0.28f, 0.80f),
                    new Vector3(0.16f, 0.16f, 0.18f), skin).transform;
                var held = CreateCube("HeldItem", _firstPersonRoot.transform, new Vector3(0.32f, -0.16f, 0.88f),
                    new Vector3(0.20f, 0.20f, 0.20f), Color.white);
                _heldItem = held.transform;
                _heldMaterial = held.GetComponent<MeshRenderer>().sharedMaterial;
                _heldItem.gameObject.SetActive(false);
            }
            _modelRoot.SetActive(false);
            if (_firstPersonRoot != null) _firstPersonRoot.SetActive(!_diagnosticHidden);
        }

        public void SetDiagnosticHidden(bool hidden)
        {
            _diagnosticHidden = hidden;
            if (_modelRoot != null) _modelRoot.SetActive(false);
            if (_firstPersonRoot != null) _firstPersonRoot.SetActive(false);
        }

        void Update()
        {
            if (Player == null || _modelRoot == null) return;
            if (_diagnosticHidden)
            {
                _modelRoot.SetActive(false);
                if (_firstPersonRoot != null) _firstPersonRoot.SetActive(false);
                return;
            }
            float dt = Time.deltaTime;
            bool dead = Survival != null && Survival.Stats.IsDead;
            _modelRoot.SetActive(Player.ThirdPerson);
            if (_firstPersonRoot != null) _firstPersonRoot.SetActive(!Player.ThirdPerson && !dead);
            float prone = Player.IsCrawling ? 1f : 0f;
            float crouched = Player.IsCrouching ? 1f : 0f;
            _modelRoot.transform.localPosition = dead ? new Vector3(0f, 0.22f, 0f) :
                prone > 0f ? new Vector3(0f, 0.25f, 0f) : new Vector3(0f, crouched * 0.12f, 0f);
            _modelRoot.transform.localRotation = dead
                ? Quaternion.Euler(0f, Player.Yaw, -90f)
                : prone > 0f ? Quaternion.Euler(75f, Player.Yaw, 0f) : Quaternion.Euler(0f, Player.Yaw, 0f);
            _modelRoot.transform.localScale = new Vector3(1f, 1f - crouched * 0.22f, 1f);

            float speed = Player.IsCrawling ? 4f : Player.IsSprinting ? 13f : 8f;
            if (Player.IsMoving && !Player.FlyMode) _phase += dt * speed;
            else _phase += dt * 2f;
            float swing = Player.IsMoving && !Player.FlyMode ? Mathf.Sin(_phase) * (Player.IsSprinting ? 0.85f : 0.55f) : 0f;
            float leftLeg = swing, rightLeg = -swing;
            float leftArm = -swing * 0.70f, rightArm = swing * 0.70f;
            float torsoZ = 0f;

            if (!Player.IsGrounded && !Player.FlyMode)
            {
                leftLeg = 0.35f; rightLeg = -0.25f;
                leftArm = -0.85f; rightArm = -0.85f;
            }
            if (Player.IsMining)
            {
                rightArm = -1.15f + Mathf.Sin(Time.realtimeSinceStartup * 18f) * 0.65f;
                rightLeg *= 0.25f; leftLeg *= 0.25f;
            }
            if (Player.IsPlacing)
            {
                rightArm = -1.30f + Mathf.Sin(Time.realtimeSinceStartup * 15f) * 0.25f;
            }
            if (Player.IsUsingItem)
            {
                rightArm = -0.85f + Mathf.Sin(Time.realtimeSinceStartup * 12f) * 0.20f;
            }
            if (_hurtTimer > 0f)
            {
                _hurtTimer -= dt;
                torsoZ = Mathf.Sin(_hurtTimer * 45f) * 0.18f;
            }
            if (_landTimer > 0f)
            {
                _landTimer -= dt;
                float crouch = Mathf.Sin(Mathf.Clamp01(_landTimer / 0.28f) * Mathf.PI);
                leftLeg += crouch * 0.35f;
                rightLeg -= crouch * 0.35f;
                leftArm -= crouch * 0.25f;
                rightArm -= crouch * 0.25f;
            }

            SetPivot(_leftLeg, leftLeg, 0f, 0f, dt);
            SetPivot(_rightLeg, rightLeg, 0f, 0f, dt);
            SetPivot(_leftArm, leftArm, 0f, 0f, dt);
            SetPivot(_rightArm, rightArm, 0f, torsoZ, dt);
            SetPivot(_torso, 0f, 0f, torsoZ, dt);
            if (_head != null) _head.localPosition = new Vector3(0f, 1.62f + Mathf.Sin(_phase * 2f) * 0.008f, 0f);

            UpdateFirstPerson(dt, swing);
            UpdateHeldItem();
        }

        void UpdateFirstPerson(float dt, float swing)
        {
            if (_firstPersonRoot == null || Player.ThirdPerson) return;
            float bob = Player.IsMoving ? Mathf.Sin(_phase) * 0.025f : 0f;
            if (_fpLeft != null)
            {
                float leftAction = swing * 0.25f;
                var leftRotation = Quaternion.Euler(leftAction, 0f, 0f);
                var leftPosition = new Vector3(-0.32f, -0.28f + bob, 0.55f);
                _fpLeft.localPosition = leftPosition;
                _fpLeft.localRotation = leftRotation;
                if (_fpLeftHand != null)
                {
                    _fpLeftHand.localPosition = leftPosition + leftRotation * new Vector3(0f, 0f, 0.25f);
                    _fpLeftHand.localRotation = leftRotation;
                }
            }
            if (_fpRight != null)
            {
                float action = Player.IsMining || Player.IsPlacing || Player.IsUsingItem
                    ? -0.75f + Mathf.Sin(Time.realtimeSinceStartup * 16f) * 0.45f : -swing * 0.25f;
                var rightRotation = Quaternion.Euler(action, 0f, 0f);
                var rightPosition = new Vector3(0.32f, -0.28f - bob, 0.55f);
                _fpRight.localPosition = rightPosition;
                _fpRight.localRotation = rightRotation;
                if (_fpRightHand != null)
                {
                    _fpRightHand.localPosition = rightPosition + rightRotation * new Vector3(0f, 0f, 0.25f);
                    _fpRightHand.localRotation = rightRotation;
                    if (_heldItem != null)
                    {
                        _heldItem.localPosition = _fpRightHand.localPosition + rightRotation * new Vector3(0f, 0.10f, 0.10f);
                        _heldItem.localRotation = rightRotation;
                    }
                }
            }
        }

        void UpdateHeldItem()
        {
            if (_heldItem == null || Interaction == null) return;
            var stack = Interaction.SelectedItem;
            ItemId id = stack != null && !stack.IsEmpty ? stack.Id : ItemId.None;
            if (id == _lastItem) return;
            _lastItem = id;
            _heldItem.gameObject.SetActive(id != ItemId.None);
            if (_heldMaterial != null && id != ItemId.None)
            {
                Color color = ItemDatabase.Get(id).color;
                if (_heldMaterial.HasProperty("_Color")) _heldMaterial.SetColor("_Color", color);
                if (_heldMaterial.HasProperty("_BaseColor")) _heldMaterial.SetColor("_BaseColor", color);
            }
        }

        void OnLanded(float impactSpeed)
        {
            _landTimer = impactSpeed > 12f ? 0.28f : 0.16f;
        }

        void OnDamaged(DamageSource source, float amount)
        {
            _hurtTimer = 0.35f;
            var audio = FindAnyObjectByType<GameAudio>();
            if (audio != null) audio.Play("hurt", 0.65f);
        }

        static void SetPivot(Transform pivot, float x, float y, float z, float dt)
        {
            if (pivot == null) return;
            float t = 1f - Mathf.Exp(-12f * dt);
            pivot.localRotation = Quaternion.Slerp(pivot.localRotation, Quaternion.Euler(x, y, z), t);
        }

        static Transform CreatePart(string name, Transform parent, Vector3 pivotPosition, Vector3 cubePosition,
            Vector3 scale, Color color)
        {
            var pivot = new GameObject(name + "Pivot");
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = pivotPosition;
            CreateCube(name, pivot.transform, cubePosition, scale, color);
            return pivot.transform;
        }

        static GameObject CreateCube(string name, Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = position;
            cube.transform.localScale = scale;
            var collider = cube.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.Destroy(collider);
            var renderer = cube.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            renderer.sharedMaterial = MakeMaterial(color);
            return cube;
        }

        static Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Diffuse");
            if (shader == null) return null;
            var material = new Material(shader) { name = "LC_AvatarMaterial" };
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            return material;
        }
    }
}
