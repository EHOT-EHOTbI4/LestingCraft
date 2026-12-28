using UnityEngine;
using Unity.Mathematics;
using static Unity.Mathematics.math;

namespace LestingCraft
{
    // First-person controller with two modes toggled by F:
    //   Walk   : voxel-collision movement, gravity, jump, sprint, camera bob
    //   Fly    : free camera movement, mouse-wheel speed control
    [RequireComponent(typeof(Camera))]
    public class PlayerController : MonoBehaviour
    {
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

        private Camera _cam;
        private ChunkManager _world;

        private float _yaw, _pitch;
        private Vector3 _velocity;
        private bool _grounded;
        private float _bobPhase;
        private float _flySpeed = 14f;

        private Vector3 _baseEye; // eye position before bob

        void Awake()
        {
            _cam = GetComponent<Camera>();
            _world = FindObjectOfType<ChunkManager>();
            _baseEye = transform.position;
            _flySpeed = FlySpeed;
            LockCursor(true);
        }

        void Start()
        {
            FlyMode = false;
            transform.position = new Vector3(Constants.ChunkWidth * 2, 120, Constants.ChunkDepth * 2);
            _baseEye = transform.position;
        }

        void Update()
        {
            if (Paused) return;

            if (Input.GetKeyDown(KeyCode.F))
                ToggleMode();

            // mouse look (works in both modes; disabled while menu is open)
            float dx = Input.GetAxis("Mouse X") * MouseSensitivity;
            float dy = Input.GetAxis("Mouse Y") * MouseSensitivity;
            _yaw += dx;
            _pitch -= dy;
            _pitch = Mathf.Clamp(_pitch, -1.5f, 1.5f);

            _cam.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0);

            if (FlyMode)
                HandleFly();
            else
                HandleWalk();
        }

        void ToggleMode()
        {
            FlyMode = !FlyMode;
            _velocity = Vector3.zero;
            if (FlyMode)
                _flySpeed = FlySpeed;
            else
            {
                // drop to the ground below
                _grounded = false;
            }
        }

        // ---------- Walk mode ----------
        void HandleWalk()
        {
            // input vector in camera space
            Vector3 forward = _cam.transform.forward;
            forward.y = 0f; forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);

            Vector3 wish = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) wish += forward;
            if (Input.GetKey(KeyCode.S)) wish -= forward;
            if (Input.GetKey(KeyCode.D)) wish += right;
            if (Input.GetKey(KeyCode.A)) wish -= right;
            wish.Normalize();

            float speed = Input.GetKey(KeyCode.LeftShift) ? SprintSpeed : WalkSpeed;

            // gravity + jump
            _velocity.y -= Gravity * Time.deltaTime;
            if (Input.GetKeyDown(KeyCode.Space) && _grounded)
                _velocity.y = JumpForce;

            Vector3 wishVel = wish * speed;
            _velocity.x = wishVel.x;
            _velocity.z = wishVel.z;

            // camera bob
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

            Vector3 forward = _cam.transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);

            Vector3 wish = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) wish += forward;
            if (Input.GetKey(KeyCode.S)) wish -= forward;
            if (Input.GetKey(KeyCode.D)) wish += right;
            if (Input.GetKey(KeyCode.A)) wish -= right;
            if (Input.GetKey(KeyCode.Space)) wish += Vector3.up;
            if (Input.GetKey(KeyCode.LeftControl)) wish -= Vector3.up;

            wish.Normalize();
            Vector3 velocity = wish * _flySpeed * Time.deltaTime;

            // fly: simple move, no collision (creative flying)
            transform.position += velocity;
        }

        // ---------- Axis-separated voxel collision ----------
        void MoveWithCollision(float dt)
        {
            Vector3 origin = transform.position;

            // move X
            Vector3 newPos = origin + new Vector3(_velocity.x * dt, 0, 0);
            if (!Collides(newPos))
                origin.x = newPos.x;
            else
                _velocity.x = 0;

            // move Z
            newPos = origin + new Vector3(0, 0, _velocity.z * dt);
            if (!Collides(newPos))
                origin.z = newPos.z;
            else
                _velocity.z = 0;

            // move Y
            newPos = origin + new Vector3(0, _velocity.y * dt, 0);
            _grounded = false;
            if (!Collides(newPos))
                origin.y = newPos.y;
            else
            {
                if (_velocity.y < 0) _grounded = true;
                _velocity.y = 0;
            }

            // clamp to world bounds
            origin.y = Mathf.Max(0.5f, origin.y);

            transform.position = origin;

            // camera bob offset
            float bob = BobAmplitude * Mathf.Sin(_bobPhase * 2f);
            float sway = BobAmplitude * 0.5f * Mathf.Sin(_bobPhase);
            _cam.transform.localPosition = new Vector3(
                sway,
                EyeHeight + bob,
                0);
        }

        bool Collides(Vector3 eyePos)
        {
            if (_world == null) return false;

            float halfH = PlayerHeight / 2f;
            int minX = (int)Mathf.Floor(eyePos.x - PlayerRadius);
            int maxX = (int)Mathf.Ceil(eyePos.x + PlayerRadius);
            int minY = (int)Mathf.Floor(eyePos.y - halfH);
            int maxY = (int)Mathf.Ceil(eyePos.y + halfH);
            int minZ = (int)Mathf.Floor(eyePos.z - PlayerRadius);
            int maxZ = (int)Mathf.Ceil(eyePos.z + PlayerRadius);

            for (int x = minX; x <= maxX; x++)
                for (int y = minY; y <= maxY; y++)
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        byte block = _world.GetBlock(x, y, z);
                        if (block == 0) continue;
                        var def = BlockDatabase.Get(block);
                        if (!def.solid) continue;

                        // AABB overlap with player box
                        float bx0 = x, bx1 = x + 1f;
                        float by0 = y, by1 = y + 1f;
                        float bz0 = z, bz1 = z + 1f;
                        float px0 = eyePos.x - PlayerRadius, px1 = eyePos.x + PlayerRadius;
                        float py0 = eyePos.y - halfH, py1 = eyePos.y + halfH;
                        float pz0 = eyePos.z - PlayerRadius, pz1 = eyePos.z + PlayerRadius;

                        if (px1 > bx0 && px0 < bx1 &&
                            py1 > by0 && py0 < by1 &&
                            pz1 > bz0 && pz0 < bz1)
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
            else
            {
                if (Cursor.lockState != CursorLockMode.Normal)
                    Cursor.lockState = CursorLockMode.Normal;
            }
        }

        public void ReleaseCursor() => LockCursor(false);
        public void ReacquireCursor() => LockCursor(true);

        public void TeleportToSpawn()
        {
            transform.position = new Vector3(Constants.ChunkWidth * 2, 120, Constants.ChunkDepth * 2);
            _velocity = Vector3.zero;
        }
    }
}
