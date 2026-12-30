using UnityEngine;
using UnityEngine.EventSystems;

namespace LestingCraft
{
    // DDA voxel raycast editing: left click breaks, right click places the
    // selected hotbar block. Only active while playing.
    public class BlockInteraction : MonoBehaviour
    {
        [Header("References")]
        public PlayerController Player;
        public ChunkManager World;
        public Camera PlayerCamera;

        [Header("Settings")]
        public float MaxDistance = 6f;
        public byte[] HotbarBlocks =
        {
            (byte)BlockType.Grass,
            (byte)BlockType.Dirt,
            (byte)BlockType.Stone,
            (byte)BlockType.Cobblestone,
            (byte)BlockType.Sand,
            (byte)BlockType.Sandstone,
            (byte)BlockType.OakWood,
            (byte)BlockType.OakLeaves,
            (byte)BlockType.Glowshroom
        };

        Camera _cam;
        int _selected;

        void Awake()
        {
            _cam = PlayerCamera != null ? PlayerCamera : GetComponentInChildren<Camera>();
        }

        void Update()
        {
            if (World == null || _cam == null) return;
            if (Player != null && Player.Paused) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            for (int i = 0; i < 9; i++)
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) SelectSlot(i);

            if (Input.GetMouseButtonDown(0)) BreakBlock();
            if (Input.GetMouseButtonDown(1)) PlaceBlock();
        }

        public void SelectSlot(int i)
        {
            if (i < 0 || i >= HotbarBlocks.Length) return;
            _selected = i;
        }

        public int Selected => _selected;
        public byte SelectedBlock => HotbarBlocks[_selected];

        // Amanatides-Woo DDA traversal. The normal is recorded when a voxel
        // boundary is crossed, rather than inferred from the next tMax values.
        bool RaycastVoxel(out int hitX, out int hitY, out int hitZ, out float hitDist,
            out int normalX, out int normalY, out int normalZ)
        {
            hitX = hitY = hitZ = 0;
            hitDist = 0f;
            normalX = normalY = normalZ = 0;
            if (World == null || _cam == null) return false;

            Vector3 origin = _cam.transform.position;
            Vector3 dir = _cam.transform.forward.normalized;
            origin += dir * 0.05f;

            int x = Mathf.FloorToInt(origin.x);
            int y = Mathf.FloorToInt(origin.y);
            int z = Mathf.FloorToInt(origin.z);

            float tMaxX = dir.x > 0 ? (x + 1f - origin.x) / dir.x
                      : dir.x < 0 ? (x - origin.x) / dir.x : float.PositiveInfinity;
            float tMaxY = dir.y > 0 ? (y + 1f - origin.y) / dir.y
                      : dir.y < 0 ? (y - origin.y) / dir.y : float.PositiveInfinity;
            float tMaxZ = dir.z > 0 ? (z + 1f - origin.z) / dir.z
                      : dir.z < 0 ? (z - origin.z) / dir.z : float.PositiveInfinity;

            float tDelX = dir.x != 0f ? Mathf.Abs(1f / dir.x) : float.PositiveInfinity;
            float tDelY = dir.y != 0f ? Mathf.Abs(1f / dir.y) : float.PositiveInfinity;
            float tDelZ = dir.z != 0f ? Mathf.Abs(1f / dir.z) : float.PositiveInfinity;

            int stepX = dir.x > 0 ? 1 : -1;
            int stepY = dir.y > 0 ? 1 : -1;
            int stepZ = dir.z > 0 ? 1 : -1;

            float t = 0f;
            int lastNormalX = 0, lastNormalY = 0, lastNormalZ = 0;

            while (t <= MaxDistance)
            {
                byte block = World.GetBlock(x, y, z);
                if (block != 0)
                {
                    var def = BlockDatabase.Get(block);
                    if (def.solid || def.opaque || def.liquid)
                    {
                        hitX = x; hitY = y; hitZ = z;
                        hitDist = t;
                        normalX = lastNormalX; normalY = lastNormalY; normalZ = lastNormalZ;
                        return true;
                    }
                }

                if (tMaxX <= tMaxY && tMaxX <= tMaxZ)
                {
                    if (tMaxX > MaxDistance) break;
                    x += stepX;
                    t = tMaxX;
                    tMaxX += tDelX;
                    lastNormalX = -stepX; lastNormalY = 0; lastNormalZ = 0;
                }
                else if (tMaxY <= tMaxZ)
                {
                    if (tMaxY > MaxDistance) break;
                    y += stepY;
                    t = tMaxY;
                    tMaxY += tDelY;
                    lastNormalX = 0; lastNormalY = -stepY; lastNormalZ = 0;
                }
                else
                {
                    if (tMaxZ > MaxDistance) break;
                    z += stepZ;
                    t = tMaxZ;
                    tMaxZ += tDelZ;
                    lastNormalX = 0; lastNormalY = 0; lastNormalZ = -stepZ;
                }
            }
            return false;
        }

        void BreakBlock()
        {
            if (RaycastVoxel(out int x, out int y, out int z, out _, out _, out _, out _))
                World.SetBlock(x, y, z, (byte)BlockType.Air);
        }

        void PlaceBlock()
        {
            if (!RaycastVoxel(out int x, out int y, out int z, out _,
                out int nx, out int ny, out int nz)) return;
            if (nx == 0 && ny == 0 && nz == 0) return; // camera started inside a block

            int px = x + nx, py = y + ny, pz = z + nz;
            byte existing = World.GetBlock(px, py, pz);
            // Never replace an existing solid block with a placement.
            if (existing != 0 && !BlockDatabase.Get(existing).liquid) return;
            if (IsBlockedByPlayer(px, py, pz)) return;

            World.SetBlock(px, py, pz, SelectedBlock);
        }

        bool IsBlockedByPlayer(int x, int y, int z)
        {
            if (Player == null) return false;
            Vector3 feet = Player.transform.position;
            float radius = Player.PlayerRadius;
            float height = Player.PlayerHeight;

            return x + 1f > feet.x - radius && x < feet.x + radius &&
                   y + 1f > feet.y && y < feet.y + height &&
                   z + 1f > feet.z - radius && z < feet.z + radius;
        }
    }
}
