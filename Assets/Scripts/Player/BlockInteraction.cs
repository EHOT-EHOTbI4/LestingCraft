using UnityEngine;
using Unity.Mathematics;
using static Unity.Mathematics.math;

namespace LestingCraft
{
    // Raycast-based block editing: left click breaks, right click places the
    // selected hotbar block. Only active while playing.
    public class BlockInteraction : MonoBehaviour
    {
        [Header("References")]
        public PlayerController Player;
        public ChunkManager World;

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
            _cam = GetComponent<Camera>();
        }

        void Update()
        {
            if (Player != null && Player.Paused) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing) return;

            if (Input.GetKeyDown(KeyCode.Alpha1)) SelectSlot(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SelectSlot(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SelectSlot(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) SelectSlot(3);
            if (Input.GetKeyDown(KeyCode.Alpha5)) SelectSlot(4);
            if (Input.GetKeyDown(KeyCode.Alpha6)) SelectSlot(5);
            if (Input.GetKeyDown(KeyCode.Alpha7)) SelectSlot(6);
            if (Input.GetKeyDown(KeyCode.Alpha8)) SelectSlot(7);
            if (Input.GetKeyDown(KeyCode.Alpha9)) SelectSlot(8);

            if (Input.GetMouseButtonDown(0))
                BreakBlock();
            if (Input.GetMouseButtonDown(1))
                PlaceBlock();
        }

        void SelectSlot(int i) => _selected = i;

        public int Selected => _selected;

        // DDA voxel raycast
        bool RaycastVoxel(out int hitX, out int hitY, out int hitZ, out float hitDist, out int normalX, out int normalY, out int normalZ)
        {
            hitX = hitY = hitZ = 0;
            hitDist = 0f;
            normalX = normalY = normalZ = 0;

            Vector3 origin = _cam.transform.position;
            Vector3 dir = (_cam.transform.forward).normalized;

            // start just in front of the camera
            origin += dir * 0.3f;

            int x = Mathf.FloorToInt(origin.x);
            int y = Mathf.FloorToInt(origin.y);
            int z = Mathf.FloorToInt(origin.z);

            // standard DDA: signed step distances. Zero direction -> infinity.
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
            int lastX = x, lastY = y, lastZ = z;

            while (t < MaxDistance)
            {
                byte block = World.GetBlock(x, y, z);
                if (block != 0)
                {
                    var def = BlockDatabase.Get(block);
                    if (def.solid || def.opaque)
                    {
                        hitX = x; hitY = y; hitZ = z;
                        hitDist = t;

                        // face normal: the axis we crossed most recently
                        if (tMaxX <= tMaxY && tMaxX <= tMaxZ) { normalX = -stepX; normalY = 0; normalZ = 0; }
                        else if (tMaxY <= tMaxX && tMaxY <= tMaxZ) { normalX = 0; normalY = -stepY; normalZ = 0; }
                        else { normalX = 0; normalY = 0; normalZ = -stepZ; }

                        return true;
                    }
                }

                if (tMaxX < tMaxY)
                {
                    if (tMaxX < tMaxZ)
                    {
                        x += stepX;
                        t = tMaxX;
                        tMaxX += tDelX;
                        lastY = y; lastZ = z;
                    }
                    else
                    {
                        z += stepZ;
                        t = tMaxZ;
                        tMaxZ += tDelZ;
                        lastX = x; lastY = y;
                    }
                }
                else
                {
                    if (tMaxY < tMaxZ)
                    {
                        y += stepY;
                        t = tMaxY;
                        tMaxY += tDelY;
                        lastX = x; lastZ = z;
                    }
                    else
                    {
                        z += stepZ;
                        t = tMaxZ;
                        tMaxZ += tDelZ;
                        lastX = x; lastY = y;
                    }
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
            if (RaycastVoxel(out int x, out int y, out int z, out _,
                out int nx, out int ny, out int nz))
            {
                byte place = HotbarBlocks[_selected];
                int px = x + nx, py = y + ny, pz = z + nz;

                // don't place inside the player
                if (IsBlockedByPlayer(px, py, pz)) return;

                World.SetBlock(px, py, pz, place);
            }
        }

        bool IsBlockedByPlayer(int x, int y, int z)
        {
            if (Player == null) return false;
            var eye = Player.transform.position;
            float halfH = 1.8f / 2f;
            float r = 0.4f;

            float bx0 = x, bx1 = x + 1f;
            float by0 = y, by1 = y + 1f;
            float bz0 = z, bz1 = z + 1f;
            float px0 = eye.x - r, px1 = eye.x + r;
            float py0 = eye.y - halfH, py1 = eye.y + halfH;
            float pz0 = eye.z - r, pz1 = eye.z + r;

            return px1 > bx0 && px0 < bx1 &&
                   py1 > by0 && py0 < by1 &&
                   pz1 > bz0 && pz0 < bz1;
        }
    }
}
