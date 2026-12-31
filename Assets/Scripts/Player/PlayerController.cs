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
        public float MouseSensitivity = 0.0024f;

        [Header("Fly")]
        public float FlySpeed = 14f;
        public float FlySpeedMin = 4f;
        public float FlySpeedMax = 60f;

        [Header("Camera bob")]
        public float BobAmplitude = 0.05f;
        public float BobFrequency = 8f;

        public bool FlyMode { get; private set; }
        public bool Paused { get; set; }
        public float CurrentFlySpeed => FlyMode ? _flySpeed : FlySpeed;
        public Camera ActiveCamera => _cam;

        private Camera _cam;
        private ChunkManager _world;

        private float _yaw, _pitch;
        private Vector3 _velocity;
        private bool _grounded;
        private float _bobPhase;
        private float _flySpeed = 14f;

        void Awake()
        {
            _cam = PlayerCamera != null ? PlayerCamera : GetComponentInChildren<Camera>();
            if (_cam == null)
            {
                Debug.LogError("[LestingCraft] PlayerController requires a child camera.");
                enabled = false;
                return;
            }
            _world = Object.FindAnyObjectByType<ChunkManager>();
            _flySpeed = FlySpeed;
            _yaw = _cam.transform.localEulerAngles.y;
            _pitch = _cam.transform.localEulerAngles.x;
            if (_pitch > 180f) _pitch -= 360f;
            Paused = true;
        }

        void Update()
        {
            if (Paused || _cam == null) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing) return;

            if (Input.GetKeyDown(KeyCode.F))
                ToggleMode();

            // Mouse look is local to the player, so it works in both modes and
            // cannot be overwritten by a menu camera or a parent transform.
            float dx = Input.GetAxis("Mouse X") * MouseSensitivity;
            float dy = Input.GetAxis("Mouse Y") * MouseSensitivity;
            _yaw += dx * 57.29578f;
            _pitch -= dy * 57.29578f;
            _pitch = Mathf.Clamp(_pitch, -89f, 89f);
            _cam.transform.localRotation = Quaternion.Euler(_pitch, _yaw, 0);

            if (FlyMode)
                HandleFly();
            else
                HandleWalk();
        }

        void ToggleMode()
        {
            FlyMode = !FlyMode;
            _velocity = Vector3.zero;
            _grounded = false;
            if (FlyMode)
                _flySpeed = FlySpeed;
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

            float speed = Input.GetKey(KeyCode.LeftShift) ? SprintSpeed : WalkSpeed;

            _velocity.y -= Gravity * Time.deltaTime;
            if (Input.GetKeyDown(KeyCode.Space) && _grounded)
                _velocity.y = JumpForce;

            Vector3 wishVel = wish * speed;
            _velocity.x = wishVel.x;
            _velocity.z = wishVel.z;

            if (wish.sqrMagnitude > 0 && _grounded)
                _bobPhase += Time.deltaTime * BobFrequency;
            else
                _bobPhase = lerp(_bobPhase, 0, Time.deltaTime * 8f);

            MoveWithCollision(Time.deltaTime);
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
            transform.position += wish * _flySpeed * Time.deltaTime;
            _cam.transform.localPosition = new Vector3(0, EyeHeight, 0);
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

            float bob = BobAmplitude * Mathf.Sin(_bobPhase * 2f);
            float sway = BobAmplitude * 0.5f * Mathf.Sin(_bobPhase);
            _cam.transform.localPosition = new Vector3(sway, EyeHeight + bob, 0);
        }

        // feetPos is the bottom center of the player's AABB.
        bool Collides(Vector3 feetPos)
        {
            if (_world == null) return false;

            float minX = feetPos.x - PlayerRadius;
            float maxX = feetPos.x + PlayerRadius;
            float minY = feetPos.y + 0.001f;
            float maxY = feetPos.y + PlayerHeight - 0.001f;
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
            if (_cam != null) _cam.transform.localPosition = new Vector3(0, EyeHeight, 0);
        }
    }
}
