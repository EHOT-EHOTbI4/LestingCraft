using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LestingCraft
{
    public class DropManager : MonoBehaviour
    {
        public PlayerController Player;
        public ChunkManager World;
        readonly List<ItemDrop> _drops = new List<ItemDrop>();

        void Start()
        {
            if (Player == null && GameManager.Instance != null) Player = GameManager.Instance.Player;
            if (World == null && GameManager.Instance != null) World = GameManager.Instance.Chunks;
        }

        public ItemDrop Spawn(ItemStack stack, Vector3 position, Vector3 velocity)
        {
            if (stack == null || stack.IsEmpty) return null;
            if (Player == null && GameManager.Instance != null) Player = GameManager.Instance.Player;
            if (World == null && GameManager.Instance != null) World = GameManager.Instance.Chunks;
            var go = new GameObject("ItemDrop_" + stack.Id);
            var drop = go.AddComponent<ItemDrop>();
            drop.Initialize(stack, position, velocity, this);
            _drops.Add(drop);
            return drop;
        }

        public void Remove(ItemDrop drop)
        {
            if (drop != null) _drops.Remove(drop);
        }

        public void Clear()
        {
            for (int i = _drops.Count - 1; i >= 0; i--)
                if (_drops[i] != null) Destroy(_drops[i].gameObject);
            _drops.Clear();
        }

        public List<ItemDrop> GetDropsSnapshot() => new List<ItemDrop>(_drops);
    }

    public class ItemDrop : MonoBehaviour
    {
        public ItemStack Stack { get; private set; }
        public DropManager Manager { get; private set; }

        Vector3 _velocity;
        float _pickupDelay = 0.35f;
        float _age;
        MeshRenderer _renderer;
        Material _material;

        void Awake()
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "DropVisual";
            cube.transform.SetParent(transform, false);
            cube.transform.localScale = Vector3.one * 0.18f;
            var collider = cube.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            _renderer = cube.GetComponent<MeshRenderer>();
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Diffuse");
            if (shader != null) _material = new Material(shader);
            if (_material != null) _renderer.sharedMaterial = _material;
        }

        public void Initialize(ItemStack stack, Vector3 position, Vector3 velocity, DropManager manager)
        {
            Stack = stack.Clone();
            Manager = manager;
            transform.position = position;
            _velocity = velocity;
            if (_material != null)
            {
                Color color = ItemDatabase.Get(Stack.Id).color;
                if (_material.HasProperty("_Color")) _material.SetColor("_Color", color);
                if (_material.HasProperty("_BaseColor")) _material.SetColor("_BaseColor", color);
            }
        }

        void Update()
        {
            if (Stack == null || Stack.IsEmpty || Manager == null) return;
            _age += Time.deltaTime;
            _pickupDelay -= Time.deltaTime;
            if (_age > 300f) { Collect(false); return; }

            _velocity.y -= 20f * Time.deltaTime;
            Vector3 next = transform.position + _velocity * Time.deltaTime;
            if (Manager.World != null && _velocity.y < 0f)
            {
                int x = Mathf.FloorToInt(next.x);
                int y = Mathf.FloorToInt(next.y);
                int z = Mathf.FloorToInt(next.z);
                if (y >= 0 && y < Constants.ChunkHeight)
                {
                    byte block = Manager.World.GetBlock(x, y, z);
                    if (block != 0 && BlockDatabase.Get(block).solid)
                    {
                        next.y = y + 1.15f;
                        _velocity = Vector3.zero;
                    }
                }
            }
            if (next.y < -4f) { Collect(false); return; }
            transform.position = next;
            transform.Rotate(0f, 90f * Time.deltaTime, 0f);

            if (_pickupDelay > 0f || Manager.Player == null || GameManager.Instance == null ||
                GameManager.Instance.Inventory == null || GameManager.Instance.State != GameManager.GameState.Playing) return;
            Vector3 playerCenter = Manager.Player.transform.position + Vector3.up;
            if ((playerCenter - transform.position).sqrMagnitude > 2.25f) return;
            var remainder = GameManager.Instance.Inventory.Add(Stack.Clone());
            if (remainder == null)
            {
                Collect(true);
            }
            else if (remainder.Count != Stack.Count)
            {
                Stack = remainder;
                if (_material != null)
                {
                    Color color = ItemDatabase.Get(Stack.Id).color;
                    if (_material.HasProperty("_Color")) _material.SetColor("_Color", color);
                    if (_material.HasProperty("_BaseColor")) _material.SetColor("_BaseColor", color);
                }
            }
        }

        void Collect(bool playSound)
        {
            if (Manager != null) Manager.Remove(this);
            if (playSound)
            {
                var audio = FindAnyObjectByType<GameAudio>();
                if (audio != null) audio.Play("pickup", 0.45f);
            }
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
