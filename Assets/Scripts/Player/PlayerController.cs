using System;
using UnityEngine;
using Unity.Mathematics;
using static Unity.Mathematics.math;

namespace LestingCraft
{
    // First-person controller with two modes toggled by F:
    //   Walk   : voxel-collision movement, gravity, jump, sprint, camera bob
    //   Fly    : free camera movement, mouse-wheel speed control
    //
    // The transform on this component is the player's FEET position. The camera
    // is a child at EyeHeight. Keeping those spaces separate avoids the old
    // feet/eye collision mismatch and the duplicate camera created by
    // RequireComponent.
    public class PlayerController : MonoBehaviour
    {
        [Header("References")]
        public Camera PlayerCamera;

        [Header("Walk")]
        public float WalkSpeed = 5.5f;
        public float SprintSpeed = 9f;
        public float JumpForce = 8.5f;
        public float Gravity = 26f;
        public float EyeHeight = 1.62f;
        public float PlayerRadius = 0.35f;
        public float PlayerHeight = 1.8f;
        public float CrouchHeight = 1.15f;
        public float CrawlHeight = 0.65f;
        public float CrouchEyeHeight = 1.02f;
        public float CrawlEyeHeight = 0.52f;
        public float CrouchSpeed = 2.8f;
        public float CrawlSpeed = 1.55f;
        public float MouseSensitivity = 0.0024f;
        public float ThirdPersonDistance = 4f;

        [Header("Fly")]
        public float FlySpeed = 14f;
        public float FlySpeedMin = 4f;
        public float FlySpeedMax = 60f;

        [Header("Camera bob")]
        public float BobAmplitude = 0.05f;
        public float BobFrequency = 8f;

        public bool FlyMode { get; private set; }
        public bool Paused { get; set; }
        public bool Dead { get; set; }
        public bool ThirdPerson { get; private set; }
        public bool IsGrounded => _grounded;
        public float VerticalVelocity => _velocity.y;
        public bool IsMoving { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsCrawling { get; private set; }
        public float CurrentHeight => FlyMode ? PlayerHeight : IsCrawling ? CrawlHeight : IsCrouching ? CrouchHeight : PlayerHeight;
        public float CurrentEyeHeight => FlyMode ? EyeHeight : IsCrawling ? CrawlEyeHeight : IsCrouching ? CrouchEyeHeight : EyeHeight;
        public bool IsMining { get; set; }
        public bool IsPlacing { get; private set; }
        public bool IsUsingItem { get; private set; }
        public float Yaw => _yaw;
        public event Action<float> Landed;
        public float CurrentFlySpeed => FlyMode ? _flySpeed : FlySpeed;
        public Camera ActiveCamera => _cam;

        private Camera _cam;
        private ChunkManager _world;

        private float _yaw, _pitch;
        private Vector3 _velocity;
        private bool _grounded;
        private float _bobPhase;
        private float _flySpeed = 14f;
        private float _placeTimer;
        private float _useTimer;
        private float _stepTimer;
        private float _cameraHeight;

        void Awake()
        {
            _cam = PlayerCamera != null ? PlayerCamera : GetComponentInChildren<Camera>();
            if (_cam == null)
            {
                Debug.LogError("[LestingCraft] PlayerController requires a child camera.");
                enabled = false;
                return;
            }
            _world = UnityEngine.Object.FindAnyObjectByType<ChunkManager>();
            _flySpeed = FlySpeed;
            _yaw = _cam.transform.localEulerAngles.y;
            _pitch = _cam.transform.localEulerAngles.x;
            if (_pitch > 180f) _pitch -= 360f;
            _cameraHeight = EyeHeight;
            Paused = true;
        }

        void Update()
        {
            if (_placeTimer > 0f)
            {
                _placeTimer -= Time.deltaTime;
                if (_placeTimer <= 0f) IsPlacing = false;
            }
            if (_useTimer > 0f)
            {
                _useTimer -= Time.deltaTime;
                if (_useTimer <= 0f) IsUsingItem = false;
            }
            if (Paused || _cam == null) return;
            if (Dead)
            {
                if (ThirdPerson) UpdateCamera();
                return;
            }
            if (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing) return;

            if (Input.GetKeyDown(KeyCode.F))
                ToggleMode();
            // V is the survival crawl control. The camera toggle moved to F3
            // so a low passage never unexpectedly changes the camera mode.
            if (Input.GetKeyDown(KeyCode.F3))
                ToggleCameraMode();
            if (!FlyMode && Input.GetKeyDown(KeyCode.V))
                ToggleCrawl();

            // Mouse look is local to the player, so it works in both modes and
            // cannot be overwritten by a menu camera or a parent transform.
            float dx = Input.GetAxis("Mouse X") * MouseSensitivity;
            float dy = Input.GetAxis("Mouse Y") * MouseSensitivity;
            _yaw += dx * 57.29578f;
            _pitch -= dy * 57.29578f;
            _pitch = Mathf.Clamp(_pitch, -89f, 89f);

            if (FlyMode)
                HandleFly();
            else
                HandleWalk();
            UpdateCamera();
        }

        public void TriggerPlace() { IsPlacing = true; _placeTimer = 0.22f; }
        public void TriggerUse() { IsUsingItem = true; _useTimer = 0.35f; }
        public void ToggleCameraMode() => ThirdPerson = !ThirdPerson;
        public void SetThirdPerson(bool value) => ThirdPerson = value;
        public void SetYaw(float yaw) => _yaw = yaw;

        public void ToggleCrawl() => SetCrawling(!IsCrawling);

        public void SetCrawling(bool value)
        {
            if (FlyMode) value = false;
            if (value)
            {
                IsCrawling = true;
                IsCrouching = false;
                IsSprinting = false;
                return;
            }
            // A player under a one-block ceiling must remain prone. This check
            // uses the actual voxel AABB, not just an input animation flag.
            if (CanOccupyHeight(PlayerHeight)) IsCrawling = false;
        }

        public bool CanStand() => CanOccupyHeight(PlayerHeight);

        void UpdateCamera()
        {
            if (!ThirdPerson)
            {
                _cam.transform.localRotation = Quaternion.Euler(_pitch, _yaw, 0);
                return;
            }
            Vector3 target = transform.position + Vector3.up * (CurrentEyeHeight + 0.35f);
            float yaw = _yaw * Mathf.Deg2Rad;
            float pitch = _pitch * Mathf.Deg2Rad;
            Vector3 view = new Vector3(
                Mathf.Sin(yaw) * Mathf.Cos(pitch),
                -Mathf.Sin(pitch),
                Mathf.Cos(yaw) * Mathf.Cos(pitch)).normalized;
            Vector3 desired = target - view * ThirdPersonDistance;
            desired = ResolveCameraCollision(target, desired);
            _cam.transform.position = desired;
            Vector3 look = target - desired;
            if (look.sqrMagnitude > 0.001f) _cam.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        }

        Vector3 ResolveCameraCollision(Vector3 target, Vector3 desired)
        {
            if (_world == null) return desired;
            Vector3 safe = target;
            for (int i = 1; i <= 20; i++)
            {
                Vector3 sample = Vector3.Lerp(target, desired, i / 20f);
                int x = Mathf.FloorToInt(sample.x);
                int y = Mathf.FloorToInt(sample.y);
                int z = Mathf.FloorToInt(sample.z);
                byte block = _world.GetBlock(x, y, z);
                if (block != 0 && BlockDatabase.Get(block).solid) break;
                safe = sample;
            }
            return safe;
        }

        void ToggleMode() => SetFlyMode(!FlyMode);

        public void SetFlyMode(bool fly)
        {
            if (FlyMode == fly) return;
            FlyMode = fly;
            _velocity = Vector3.zero;
            _grounded = false;
            IsMoving = false;
            IsSprinting = false;
            IsCrouching = false;
            IsCrawling = false;
            _cameraHeight = EyeHeight;
            if (FlyMode) _flySpeed = FlySpeed;
        }

        // ---------- Walk mode ----------
        void HandleWalk()
        {
            Vector3 forward = _cam.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            Vector3 wish = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) wish += forward;
            if (Input.GetKey(KeyCode.S)) wish -= forward;
            if (Input.GetKey(KeyCode.D)) wish += right;
            if (Input.GetKey(KeyCode.A)) wish -= right;
            wish = wish.normalized;

            IsMoving = wish.sqrMagnitude > 0.001f;
            bool crouchHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (crouchHeld && !IsCrawling) IsCrouching = true;
            if (!crouchHeld && IsCrouching && CanOccupyHeight(PlayerHeight)) IsCrouching = false;
            if (!crouchHeld && IsCrawling && CanOccupyHeight(PlayerHeight))
            {
                IsCrawling = false;
                IsCrouching = false;
            }
            // If a passage is too low for the current stance, automatically
            // use the prone AABB instead of letting the camera clip through it.
            if (!IsCrawling && !CanOccupyHeight(IsCrouching ? CrouchHeight : PlayerHeight))
            {
                IsCrawling = true;
                IsCrouching = false;
            }
            IsSprinting = IsMoving && Input.GetKey(KeyCode.LeftShift) && !IsCrouching && !IsCrawling;
            float speed = IsCrawling ? CrawlSpeed : IsCrouching ? CrouchSpeed : IsSprinting ? SprintSpeed : WalkSpeed;

            _velocity.y -= Gravity * Time.deltaTime;
            if (Input.GetKeyDown(KeyCode.Space) && _grounded && !IsCrawling)
            {
                _velocity.y = JumpForce;
                PlayAction("jump", 0.35f);
            }

            Vector3 wishVel = wish * speed;
            _velocity.x = wishVel.x;
            _velocity.z = wishVel.z;

            if (wish.sqrMagnitude > 0 && _grounded)
                _bobPhase += Time.deltaTime * BobFrequency;
            else
                _bobPhase = lerp(_bobPhase, 0, Time.deltaTime * 8f);

            float impactSpeed = Mathf.Max(0f, -_velocity.y);
            bool wasGrounded = _grounded;
            MoveWithCollision(Time.deltaTime);
            if (!wasGrounded && _grounded && impactSpeed > 0f)
            {
                PlayAction("land", 0.45f);
                Landed?.Invoke(impactSpeed);
            }
            if (_grounded && IsMoving)
            {
                _stepTimer -= Time.deltaTime;
                if (_stepTimer <= 0f)
                {
                    _stepTimer = IsSprinting ? 0.24f : 0.36f;
                    PlayAction("step", IsSprinting ? 0.32f : 0.22f);
                }
            }
            else _stepTimer = 0f;
        }

        void PlayAction(string clip, float volume)
        {
            var audio = UnityEngine.Object.FindAnyObjectByType<GameAudio>();
            if (audio != null) audio.Play(clip, volume, UnityEngine.Random.Range(0.92f, 1.08f));
        }

        // ---------- Fly mode ----------
        void HandleFly()
        {
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (wheel != 0f)
                _flySpeed = Mathf.Clamp(_flySpeed * (1f + wheel * 0.15f), FlySpeedMin, FlySpeedMax);

            Vector3 forward = _cam.transform.forward.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
            right.Normalize();

            Vector3 wish = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) wish += forward;
            if (Input.GetKey(KeyCode.S)) wish -= forward;
            if (Input.GetKey(KeyCode.D)) wish += right;
            if (Input.GetKey(KeyCode.A)) wish -= right;
            if (Input.GetKey(KeyCode.Space)) wish += Vector3.up;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.LeftControl)) wish -= Vector3.up;

            wish = wish.normalized;
            IsMoving = wish.sqrMagnitude > 0.001f;
            IsSprinting = false;
            transform.position += wish * _flySpeed * Time.deltaTime;
            if (!ThirdPerson) _cam.transform.localPosition = new Vector3(0, _cameraHeight, 0);
        }

        // ---------- Axis-separated voxel collision ----------
        void MoveWithCollision(float dt)
        {
            Vector3 origin = transform.position; // feet

            Vector3 newPos = origin + new Vector3(_velocity.x * dt, 0, 0);
            if (!Collides(newPos)) origin.x = newPos.x;
            else _velocity.x = 0;

            newPos = origin + new Vector3(0, 0, _velocity.z * dt);
            if (!Collides(newPos)) origin.z = newPos.z;
            else _velocity.z = 0;

            newPos = origin + new Vector3(0, _velocity.y * dt, 0);
            _grounded = false;
            if (!Collides(newPos))
                origin.y = newPos.y;
            else
            {
                if (_velocity.y < 0) _grounded = true;
                _velocity.y = 0;
            }

            origin.y = Mathf.Max(0.01f, origin.y);
            transform.position = origin;

            float stanceScale = IsCrawling ? 0.35f : IsCrouching ? 0.65f : 1f;
            float bob = BobAmplitude * stanceScale * Mathf.Sin(_bobPhase * 2f);
            float sway = BobAmplitude * 0.5f * stanceScale * Mathf.Sin(_bobPhase);
            float targetHeight = CurrentEyeHeight + bob;
            _cameraHeight = Mathf.Lerp(_cameraHeight, targetHeight, 1f - Mathf.Exp(-12f * dt));
            if (!ThirdPerson) _cam.transform.localPosition = new Vector3(sway, _cameraHeight, 0);
        }

        // feetPos is the bottom center of the player's AABB.
        bool Collides(Vector3 feetPos) => CollidesAt(feetPos, CurrentHeight);

        bool CanOccupyHeight(float height) => _world == null || !CollidesAt(transform.position, height);

        bool CollidesAt(Vector3 feetPos, float height)
        {
            if (_world == null) return false;

            float minX = feetPos.x - PlayerRadius;
            float maxX = feetPos.x + PlayerRadius;
            float minY = feetPos.y + 0.001f;
            float maxY = feetPos.y + height - 0.001f;
            float minZ = feetPos.z - PlayerRadius;
            float maxZ = feetPos.z + PlayerRadius;

            int x0 = (int)Mathf.Floor(minX);
            int x1 = (int)Mathf.Floor(maxX);
            int y0 = (int)Mathf.Floor(minY);
            int y1 = (int)Mathf.Floor(maxY);
            int z0 = (int)Mathf.Floor(minZ);
            int z1 = (int)Mathf.Floor(maxZ);

            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    for (int z = z0; z <= z1; z++)
                    {
                        byte block = _world.GetBlock(x, y, z);
                        if (block == 0) continue;
                        var def = BlockDatabase.Get(block);
                        if (!def.solid) continue;

                        if (maxX > x && minX < x + 1f &&
                            maxY > y && minY < y + 1f &&
                            maxZ > z && minZ < z + 1f)
                            return true;
                    }
            return false;
        }

        void LockCursor(bool doLock)
        {
            if (doLock)
            {
                if (Cursor.lockState != CursorLockMode.Locked)
                    Cursor.lockState = CursorLockMode.Locked;
            }
            else if (Cursor.lockState != CursorLockMode.None)
                Cursor.lockState = CursorLockMode.None;
        }

        public void ReleaseCursor() => LockCursor(false);
        public void ReacquireCursor() => LockCursor(true);

        public void TeleportToSpawn()
        {
            float preferredX = GameManager.Instance != null ? GameManager.Instance.SpawnX : Constants.ChunkWidth * 2f;
            float preferredZ = GameManager.Instance != null ? GameManager.Instance.SpawnZ : Constants.ChunkDepth * 2f;
            Vector3 spawn = _world != null
                ? _world.FindSpawnPosition(preferredX, preferredZ)
                : new Vector3(preferredX, 120f, preferredZ);
            float x = spawn.x;
            float z = spawn.z;
            float y = spawn.y;
            if (_world != null)
            {
                // If the chunk is already generated, use its actual surface as
                // a final safety check. FindSpawnPosition normally supplies the
                // correct height before streaming has started.
                int surface = _world.GetSurfaceHeight(Mathf.FloorToInt(x), Mathf.FloorToInt(z));
                if (surface >= 0 && surface < Constants.ChunkHeight - 2)
                    y = Mathf.Max(y, surface + 0.1f);
            }
            transform.position = new Vector3(x, y, z);
            _velocity = Vector3.zero;
            _grounded = false;
            IsCrouching = false;
            IsCrawling = false;
            _cameraHeight = EyeHeight;
            if (_cam != null) _cam.transform.localPosition = new Vector3(0, _cameraHeight, 0);
        }

        public void TeleportTo(Vector3 position)
        {
            transform.position = position;
            _velocity = Vector3.zero;
            _grounded = false;
            IsMoving = false;
            IsSprinting = false;
            IsCrouching = false;
            IsCrawling = false;
            _cameraHeight = CurrentEyeHeight;
            if (_cam != null) _cam.transform.localPosition = new Vector3(0, _cameraHeight, 0);
        }
    }
}
