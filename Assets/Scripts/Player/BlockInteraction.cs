using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LestingCraft
{
    public struct VoxelHit
    {
        public int X, Y, Z;
        public int NormalX, NormalY, NormalZ;
        public float Distance;
        public byte Block;
        public Vector3 Center => new Vector3(X + 0.5f, Y + 0.5f, Z + 0.5f);
    }

    public class BlockInteraction : MonoBehaviour
    {
        [Header("References")]
        public PlayerController Player;
        public ChunkManager World;
        public Camera PlayerCamera;

        [Header("Settings")]
        public float MaxDistance = 6f;

        Camera _cam;
        Inventory _inventory => GameManager.Instance != null ? GameManager.Instance.Inventory : null;
        DropManager _drops;
        GameAudio _audio;
        PlayerSurvival _survival;
        FurnaceManager _furnaces;

        public int Selected => _inventory != null ? _inventory.SelectedIndex : 0;
        public ItemStack SelectedItem => _inventory != null ? _inventory.Selected : null;
        public byte SelectedBlock
        {
            get
            {
                var item = SelectedItem;
                if (item == null || item.IsEmpty) return 0;
                var def = ItemDatabase.Get(item.Id);
                return BlockGameplay.IsPlaceable(def) ? def.blockId : (byte)0;
            }
        }

        public event Action<string> StatusMessage;

        VoxelHit _currentHit;
        bool _hasCurrentHit;
        bool _mining;
        int _miningX, _miningY, _miningZ;
        byte _miningBlock;
        float _miningProgress;
        float _miningDuration;
        float _soundTimer;
        int _damageStage = -1;

        GameObject _highlight;
        LineRenderer _highlightLine;
        GameObject _ghost;
        MeshRenderer _ghostRenderer;
        Material _ghostMaterial;
        GameObject _damageOverlay;
        MeshRenderer _damageRenderer;
        Material _damageMaterial;
        Texture2D[] _crackTextures;

        void Start()
        {
            if (Player == null) Player = GetComponent<PlayerController>();
            if (_cam == null) _cam = PlayerCamera != null ? PlayerCamera : GetComponentInChildren<Camera>();
            if (World == null && GameManager.Instance != null) World = GameManager.Instance.Chunks;
            _drops = FindAnyObjectByType<DropManager>();
            _audio = FindAnyObjectByType<GameAudio>();
            _survival = GetComponent<PlayerSurvival>();
            _furnaces = FindAnyObjectByType<FurnaceManager>();
            CreateHighlight();
            CreateGhost();
            CreateDamageOverlay();
        }

        void OnDestroy()
        {
            if (_highlight != null) Destroy(_highlight);
            if (_ghost != null) Destroy(_ghost);
            if (_damageOverlay != null) Destroy(_damageOverlay);
            if (_ghostMaterial != null) Destroy(_ghostMaterial);
            if (_damageMaterial != null) Destroy(_damageMaterial);
            if (_crackTextures != null)
                for (int i = 0; i < _crackTextures.Length; i++) if (_crackTextures[i] != null) Destroy(_crackTextures[i]);
        }

        void Update()
        {
            if (World == null || _cam == null || _inventory == null) return;
            bool blocked = Player != null && (Player.Paused || Player.Dead) ||
                GameManager.Instance == null || GameManager.Instance.State != GameManager.GameState.Playing || GameManager.Instance.UIOpen ||
                (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
            if (blocked)
            {
                StopMining();
                HideInteractionPreview();
                return;
            }

            for (int i = 0; i < Inventory.HotbarSize; i++)
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) SelectSlot(i);

            _hasCurrentHit = RaycastVoxel(out _currentHit);
            UpdateHighlightAndGhost();

            if (Input.GetMouseButtonDown(0)) BeginMining();
            if (Input.GetMouseButton(0) && _mining) UpdateMining();
            if (Input.GetMouseButtonUp(0)) StopMining();
            if (Input.GetMouseButtonDown(1))
            {
                if (!TryUseBlock())
                {
                    if (!PlaceBlock()) UseSelectedItem();
                }
            }
            if (Input.GetKeyDown(KeyCode.Q)) DropSelected();
            if (Input.GetKeyDown(KeyCode.R)) UseSelectedItem();
        }

        public void SelectSlot(int index)
        {
            if (_inventory != null) _inventory.SelectedIndex = index;
        }

        // Amanatides-Woo DDA traversal in world voxel coordinates. The normal
        // belongs to the crossed boundary and is also valid at chunk borders.
        public bool RaycastVoxel(out VoxelHit hit)
        {
            hit = default;
            if (World == null || _cam == null) return false;
            Vector3 origin = _cam.transform.position;
            Vector3 dir = _cam.transform.forward.normalized;
            origin += dir * 0.05f;
            int x = Mathf.FloorToInt(origin.x);
            int y = Mathf.FloorToInt(origin.y);
            int z = Mathf.FloorToInt(origin.z);
            float tMaxX = dir.x > 0 ? (x + 1f - origin.x) / dir.x : dir.x < 0 ? (x - origin.x) / dir.x : float.PositiveInfinity;
            float tMaxY = dir.y > 0 ? (y + 1f - origin.y) / dir.y : dir.y < 0 ? (y - origin.y) / dir.y : float.PositiveInfinity;
            float tMaxZ = dir.z > 0 ? (z + 1f - origin.z) / dir.z : dir.z < 0 ? (z - origin.z) / dir.z : float.PositiveInfinity;
            float tDelX = dir.x != 0f ? Mathf.Abs(1f / dir.x) : float.PositiveInfinity;
            float tDelY = dir.y != 0f ? Mathf.Abs(1f / dir.y) : float.PositiveInfinity;
            float tDelZ = dir.z != 0f ? Mathf.Abs(1f / dir.z) : float.PositiveInfinity;
            int stepX = dir.x > 0 ? 1 : -1;
            int stepY = dir.y > 0 ? 1 : -1;
            int stepZ = dir.z > 0 ? 1 : -1;
            float t = 0f;
            int nx = 0, ny = 0, nz = 0;
            while (t <= MaxDistance)
            {
                byte block = World.GetBlock(x, y, z);
                if (block != 0)
                {
                    var def = BlockDatabase.Get(block);
                    if (def.solid || def.liquid || def.leaf || def.groundDetail)
                    {
                        hit = new VoxelHit { X = x, Y = y, Z = z, NormalX = nx, NormalY = ny, NormalZ = nz, Distance = t, Block = block };
                        return true;
                    }
                }
                if (tMaxX <= tMaxY && tMaxX <= tMaxZ)
                {
                    if (tMaxX > MaxDistance) break;
                    x += stepX; t = tMaxX; tMaxX += tDelX; nx = -stepX; ny = 0; nz = 0;
                }
                else if (tMaxY <= tMaxZ)
                {
                    if (tMaxY > MaxDistance) break;
                    y += stepY; t = tMaxY; tMaxY += tDelY; nx = 0; ny = -stepY; nz = 0;
                }
                else
                {
                    if (tMaxZ > MaxDistance) break;
                    z += stepZ; t = tMaxZ; tMaxZ += tDelZ; nx = 0; ny = 0; nz = -stepZ;
                }
            }
            return false;
        }

        void BeginMining()
        {
            if (!_hasCurrentHit) return;
            _mining = true;
            _miningX = _currentHit.X; _miningY = _currentHit.Y; _miningZ = _currentHit.Z;
            _miningBlock = _currentHit.Block;
            _miningProgress = 0f;
            _damageStage = -1;
            _soundTimer = 0f;
            _miningDuration = BlockGameplay.GetMiningTime(_miningBlock, SelectedItem);
            if (!BlockGameplay.CanMine(_miningBlock, SelectedItem, out string reason))
            {
                _mining = false;
                StatusMessage?.Invoke(reason);
            }
        }

        void UpdateMining()
        {
            if (!_hasCurrentHit || _currentHit.X != _miningX || _currentHit.Y != _miningY ||
                _currentHit.Z != _miningZ || _currentHit.Block != _miningBlock)
            {
                StopMining();
                return;
            }
            if (float.IsInfinity(_miningDuration) || _miningDuration <= 0f)
            {
                StopMining();
                return;
            }
            if (Player != null) Player.IsMining = true;
            _miningProgress += Time.deltaTime / _miningDuration;
            _soundTimer -= Time.deltaTime;
            if (_soundTimer <= 0f)
            {
                _soundTimer = 0.22f;
                if (_audio != null) _audio.PlayBlock(BlockGameplay.GetMaterial(_miningBlock));
            }
            int stage = Mathf.Clamp(Mathf.FloorToInt(_miningProgress * 4f), 0, 3);
            if (stage != _damageStage)
            {
                _damageStage = stage;
                if (_damageMaterial != null && _crackTextures != null)
                    _damageMaterial.mainTexture = _crackTextures[stage];
            }
            if (_damageOverlay != null)
            {
                _damageOverlay.SetActive(true);
                _damageOverlay.transform.position = _currentHit.Center;
            }
            if (_miningProgress >= 1f) CompleteBreak();
        }

        void StopMining()
        {
            _mining = false;
            _miningProgress = 0f;
            _damageStage = -1;
            if (Player != null) Player.IsMining = false;
            if (_damageOverlay != null) _damageOverlay.SetActive(false);
        }

        void CompleteBreak()
        {
            byte block = _miningBlock;
            Vector3 center = new Vector3(_miningX + 0.5f, _miningY + 0.5f, _miningZ + 0.5f);
            if (block == (byte)BlockType.Furnace && _furnaces != null)
                _furnaces.BreakFurnace(new Vector3Int(_miningX, _miningY, _miningZ));
            World.SetBlock(_miningX, _miningY, _miningZ, (byte)BlockType.Air);
            SpawnDrop(block, center);
            SpawnParticles(center, BlockGameplay.GetParticleColor(block));
            if (_audio != null) _audio.PlayBlock(BlockGameplay.GetMaterial(block));
            if (_inventory != null && SelectedItem != null && ItemDatabase.IsTool(SelectedItem.Id))
            {
                _inventory.DamageTool(Selected);
                bool toolBroke = SelectedItem == null || SelectedItem.IsEmpty;
                if (toolBroke && _audio != null) _audio.Play("break_tool", 0.5f);
            }
            StopMining();
            StatusMessage?.Invoke("Разрушено: " + BlockDatabase.Get(block).name);
        }

        void SpawnDrop(byte block, Vector3 center)
        {
            if (_drops == null) _drops = FindAnyObjectByType<DropManager>();
            if (_drops == null) return;
            ItemId drop = BlockGameplay.GetDropItem(block);
            if (drop != ItemId.None)
            {
                int count = BlockGameplay.GetDropCount(block);
                _drops.Spawn(new ItemStack(drop, count), center + new Vector3(0f, 0.15f, 0f),
                    new Vector3(UnityEngine.Random.Range(-1.2f, 1.2f), 2.8f, UnityEngine.Random.Range(-1.2f, 1.2f)));
            }
            // Small, real resource bonuses make the first crafting loop possible
            // without changing the block drop itself.
            if ((block == (byte)BlockType.OakLeaves || block == (byte)BlockType.BirchLeaves ||
                 block == (byte)BlockType.PineLeaves) && UnityEngine.Random.value < 0.04f)
                _drops.Spawn(new ItemStack(ItemId.Apple), center, new Vector3(0f, 2.2f, 0f));
            if (block == (byte)BlockType.Bush && UnityEngine.Random.value < 0.45f)
                _drops.Spawn(new ItemStack(ItemId.Fiber), center, new Vector3(0.5f, 2f, 0.5f));
            if (block == (byte)BlockType.CrystalStone && UnityEngine.Random.value < 0.08f)
                _drops.Spawn(new ItemStack(ItemId.Diamond), center, new Vector3(0f, 2.4f, 0f));
        }

        bool TryUseBlock()
        {
            if (!_hasCurrentHit) return false;
            var ui = FindAnyObjectByType<GameplayUIManager>();
            if (_currentHit.Block == (byte)BlockType.Workbench)
            {
                if (ui == null) return false;
                ui.OpenWorkbench();
                return true;
            }
            if (_currentHit.Block == (byte)BlockType.Furnace)
            {
                if (ui == null || _furnaces == null) return false;
                ui.OpenFurnace(new Vector3Int(_currentHit.X, _currentHit.Y, _currentHit.Z));
                return true;
            }
            return false;
        }

        bool PlaceBlock()
        {
            var item = SelectedItem;
            if (item == null || item.IsEmpty) return false;
            var def = ItemDatabase.Get(item.Id);
            if (!BlockGameplay.IsPlaceable(def)) return false;
            if (!_hasCurrentHit || _currentHit.NormalX == 0 && _currentHit.NormalY == 0 && _currentHit.NormalZ == 0) return false;
            int x = _currentHit.X + _currentHit.NormalX;
            int y = _currentHit.Y + _currentHit.NormalY;
            int z = _currentHit.Z + _currentHit.NormalZ;
            if (!CanPlaceAt(x, y, z)) return false;
            World.SetBlock(x, y, z, def.blockId);
            _inventory.Take(Selected, 1);
            Vector3 center = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f);
            SpawnParticles(center, BlockGameplay.GetParticleColor(def.blockId));
            if (_audio != null) _audio.PlayBlock(BlockGameplay.GetMaterial(def.blockId), true);
            if (Player != null) Player.TriggerPlace();
            StatusMessage?.Invoke("Установлено: " + def.name);
            return true;
        }

        public bool CanPlaceAt(int x, int y, int z)
        {
            if (World == null || y < 0 || y >= Constants.ChunkHeight) return false;
            byte existing = World.GetBlock(x, y, z);
            if (existing != 0 && !BlockDatabase.Get(existing).liquid && !BlockDatabase.Get(existing).groundDetail) return false;
            return !IsBlockedByPlayer(x, y, z);
        }

        bool IsBlockedByPlayer(int x, int y, int z)
        {
            if (Player == null) return false;
            Vector3 feet = Player.transform.position;
            float radius = Player.PlayerRadius;
            float height = Player.CurrentHeight;
            return x + 1f > feet.x - radius && x < feet.x + radius &&
                   y + 1f > feet.y && y < feet.y + height &&
                   z + 1f > feet.z - radius && z < feet.z + radius;
        }

        public bool UseSelectedItem()
        {
            var item = SelectedItem;
            if (item == null || item.IsEmpty) return false;
            var def = ItemDatabase.Get(item.Id);
            if (def.category == ItemCategory.Food)
            {
                if (_survival == null) _survival = GetComponent<PlayerSurvival>();
                if (_survival != null && _survival.ConsumeSelectedItem())
                {
                    if (_audio != null) _audio.Play("eat", 0.55f);
                    if (Player != null) Player.TriggerUse();
                    StatusMessage?.Invoke("Использовано: " + def.name);
                    return true;
                }
                StatusMessage?.Invoke("Голод и здоровье уже полны");
                return false;
            }
            if (ItemDatabase.IsTool(item.Id) || def.category == ItemCategory.Weapon)
            {
                if (Player != null) Player.TriggerUse();
                if (_audio != null) _audio.Play("ui_move", 0.25f, 0.8f);
                return true;
            }
            return false;
        }

        public bool DropSelected()
        {
            if (_inventory == null || _inventory.Selected.IsEmpty) return false;
            if (_drops == null) _drops = FindAnyObjectByType<DropManager>();
            if (_drops == null || _cam == null) return false;
            var stack = _inventory.Take(Selected);
            if (stack == null) return false;
            _drops.Spawn(stack, _cam.transform.position + _cam.transform.forward * 1.2f,
                _cam.transform.forward * 2f + Vector3.up * 1.5f);
            if (_audio != null) _audio.Play("pickup", 0.35f, 0.8f);
            return true;
        }

        void HideInteractionPreview()
        {
            if (_highlightLine != null) _highlightLine.enabled = false;
            if (_ghost != null) _ghost.SetActive(false);
        }

        void UpdateHighlightAndGhost()
        {
            if (_highlightLine != null)
            {
                _highlightLine.enabled = _hasCurrentHit;
                if (_hasCurrentHit) SetHighlightPoints(_currentHit.Center);
            }
            bool showGhost = _hasCurrentHit && SelectedItem != null && !SelectedItem.IsEmpty &&
                BlockGameplay.IsPlaceable(ItemDatabase.Get(SelectedItem.Id)) &&
                (_currentHit.NormalX != 0 || _currentHit.NormalY != 0 || _currentHit.NormalZ != 0);
            if (_ghost != null)
            {
                _ghost.SetActive(showGhost);
                if (showGhost)
                {
                    int x = _currentHit.X + _currentHit.NormalX;
                    int y = _currentHit.Y + _currentHit.NormalY;
                    int z = _currentHit.Z + _currentHit.NormalZ;
                    _ghost.transform.position = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f);
                    bool valid = CanPlaceAt(x, y, z);
                    SetMaterialColor(_ghostMaterial, valid ? new Color(0.25f, 0.95f, 0.45f, 0.38f) : new Color(1f, 0.25f, 0.20f, 0.38f));
                }
            }
        }

        void CreateHighlight()
        {
            _highlight = new GameObject("BlockHighlight");
            _highlightLine = _highlight.AddComponent<LineRenderer>();
            _highlightLine.positionCount = 24;
            _highlightLine.useWorldSpace = true;
            _highlightLine.startWidth = 0.025f;
            _highlightLine.endWidth = 0.025f;
            var material = CreateMaterial(new Color(1f, 0.82f, 0.25f, 1f), false);
            if (material != null) _highlightLine.material = material;
            _highlightLine.enabled = false;
        }

        void SetHighlightPoints(Vector3 center)
        {
            if (_highlightLine == null) return;
            Vector3[] c =
            {
                center + new Vector3(-.501f,-.501f,-.501f), center + new Vector3(.501f,-.501f,-.501f),
                center + new Vector3(.501f,.501f,-.501f), center + new Vector3(-.501f,.501f,-.501f),
                center + new Vector3(-.501f,-.501f,.501f), center + new Vector3(.501f,-.501f,.501f),
                center + new Vector3(.501f,.501f,.501f), center + new Vector3(-.501f,.501f,.501f)
            };
            int[] edges = { 0,1, 1,2, 2,3, 3,0, 4,5, 5,6, 6,7, 7,4, 0,4, 1,5, 2,6, 3,7 };
            for (int i = 0; i < edges.Length; i++) _highlightLine.SetPosition(i, c[edges[i]]);
        }

        void CreateGhost()
        {
            _ghost = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ghost.name = "BlockPlacementPreview";
            var collider = _ghost.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            _ghost.transform.localScale = Vector3.one * 1.002f;
            _ghostRenderer = _ghost.GetComponent<MeshRenderer>();
            _ghostMaterial = CreateMaterial(new Color(0.25f, 0.95f, 0.45f, 0.38f), true);
            if (_ghostMaterial != null) _ghostRenderer.sharedMaterial = _ghostMaterial;
            _ghost.SetActive(false);
        }

        void CreateDamageOverlay()
        {
            _damageOverlay = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _damageOverlay.name = "BlockDamageStages";
            var collider = _damageOverlay.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            _damageOverlay.transform.localScale = Vector3.one * 1.004f;
            _damageRenderer = _damageOverlay.GetComponent<MeshRenderer>();
            _crackTextures = new Texture2D[4];
            for (int i = 0; i < 4; i++) _crackTextures[i] = MakeCrackTexture(i);
            _damageMaterial = CreateMaterial(Color.white, true);
            if (_damageMaterial != null) _damageMaterial.mainTexture = _crackTextures[0];
            if (_damageMaterial != null) _damageRenderer.sharedMaterial = _damageMaterial;
            _damageOverlay.SetActive(false);
        }

        static Texture2D MakeCrackTexture(int stage)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);
            var random = new System.Random(7300 + stage);
            int lines = 2 + stage * 2;
            for (int line = 0; line < lines; line++)
            {
                float x = size * (0.2f + 0.6f * (float)random.NextDouble());
                float y = size * (0.2f + 0.6f * (float)random.NextDouble());
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                int length = 8 + stage * 5 + random.Next(8);
                for (int step = 0; step < length; step++)
                {
                    x += Mathf.Cos(angle) * 1.4f;
                    y += Mathf.Sin(angle) * 1.4f;
                    angle += (float)(random.NextDouble() - 0.5) * 0.8f;
                    int px = Mathf.Clamp(Mathf.RoundToInt(x), 0, size - 1);
                    int py = Mathf.Clamp(Mathf.RoundToInt(y), 0, size - 1);
                    pixels[py * size + px] = new Color32(35, 25, 20, 210);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            texture.filterMode = FilterMode.Point;
            return texture;
        }

        static Material CreateMaterial(Color color, bool transparent)
        {
            Shader shader = transparent ? Resources.Load<Shader>("Shaders/InteractionTransparent") : null;
            if (shader == null && transparent) shader = Shader.Find("LestingCraft/InteractionTransparent");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Diffuse");
            if (shader == null) return null;
            var material = new Material(shader) { name = "LC_InteractionMaterial" };
            SetMaterialColor(material, color);
            if (transparent)
            {
                material.renderQueue = 3000;
                material.SetOverrideTag("RenderType", "Transparent");
            }
            return material;
        }

        static void SetMaterialColor(Material material, Color color)
        {
            if (material == null) return;
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        }

        void SpawnParticles(Vector3 position, Color color)
        {
            try
            {
                var go = new GameObject("BlockParticles");
                go.transform.position = position;
                var system = go.AddComponent<ParticleSystem>();
                var main = system.main;
                main.duration = 0.65f;
                main.loop = false;
                main.startLifetime = 0.65f;
                main.startSpeed = 2.2f;
                main.startSize = 0.09f;
                main.startColor = color;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = system.emission;
                emission.enabled = true;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });
                var shape = system.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(0.75f, 0.75f, 0.75f);
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                Shader shader = Shader.Find("Particles/Default");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                if (shader != null) renderer.material = new Material(shader);
                system.Play();
                Destroy(go, 1.4f);
            }
            catch (Exception e) { Debug.LogWarning("[LestingCraft] Particle effect unavailable: " + e.Message); }
        }
    }
}
