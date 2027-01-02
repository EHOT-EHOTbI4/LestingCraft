using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace LestingCraft
{
    // Top-level game state machine: MainMenu -> Playing -> Paused.
    public class GameManager : MonoBehaviour
    {
        // OnDestroy clears Instance explicitly; do not add generator-managed
        // static cleanup that could change scene lifetime behavior.
        [NoAutoStaticsCleanup]
        public static GameManager Instance { get; private set; }

        [Header("World spawn")]
        public int DefaultSeed = 20240711;
        public float SpawnX = 100f;
        public float SpawnZ = -102f;

        [Header("References")]
        public ChunkManager Chunks;
        public PlayerController Player;
        public UIManager UI;
        public GameplayUIManager GameplayUI { get; set; }
        public Camera MenuCamera;

        public Inventory Inventory { get; private set; }
        public CraftingSystem Crafting { get; private set; }
        public ChatSystem Chat { get; private set; }
        public SaveSystem Save { get; set; }
        public bool UIOpen { get; private set; }

        public enum GameState { Menu, Playing, Paused }
        public GameState State { get; private set; }

        bool _worldReady;
        bool _hasStartedWorld;
        int _activeSeed;
        int _suppressPauseFrame = -1;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Inventory = new Inventory();
            Crafting = new CraftingSystem(Inventory);
            Chat = new ChatSystem();
            DontDestroyOnLoad(gameObject);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            _activeSeed = DefaultSeed;
            EnterMenu();
        }

        void Update()
        {
            // Settings owns Escape while it is open; do not also resume or
            // open the pause menu in the same frame.
            if (UI != null && UI.SettingsVisible) return;
            if (_suppressPauseFrame == Time.frameCount) return;
            if (State == GameState.Playing)
            {
                // Gameplay panels own input while they are open. Closing a
                // panel must not also trigger the pause menu in the same frame.
                if (UIOpen || _suppressPauseFrame == Time.frameCount) return;
                if (Input.GetKeyDown(KeyCode.Escape)) Pause();
                CheckWorldReady();
            }
            else if (State == GameState.Paused && Input.GetKeyDown(KeyCode.Escape))
            {
                Resume();
            }
        }

        void LateUpdate()
        {
            // Golden-hour fly-through behind the main menu. The menu camera is
            // enabled only in Menu state; the player camera is never competing
            // with it for Camera.main.
            if (State == GameState.Menu && MenuCamera != null && MenuCamera.enabled)
            {
                float t = Time.unscaledTime * 0.02f;
                MenuCamera.transform.position = new Vector3(
                    Mathf.Sin(t * 0.7f) * 34f,
                    46f + Mathf.Sin(t * 0.5f) * 8f,
                    Mathf.Cos(t * 0.7f) * 34f);
                MenuCamera.transform.LookAt(new Vector3(0, 30f, 0));
            }
        }

        void SetCameraMode(bool menu)
        {
            if (Player != null && Player.ActiveCamera != null)
                Player.ActiveCamera.enabled = !menu;
            if (MenuCamera != null)
            {
                MenuCamera.gameObject.SetActive(menu);
                MenuCamera.enabled = menu;
            }
        }

        public void SuppressPauseForFrame() => _suppressPauseFrame = Time.frameCount;

        public void SetUIOpen(bool open)
        {
            UIOpen = open;
            if (Player == null) return;
            if (open)
            {
                Player.Paused = true;
                Player.ReleaseCursor();
            }
            else if (State == GameState.Playing && !Player.Dead)
            {
                Player.Paused = false;
                Player.ReacquireCursor();
            }
        }

        void EnterMenu()
        {
            UIOpen = false;
            State = GameState.Menu;
            if (Player != null)
            {
                Player.Paused = true;
                Player.ReleaseCursor();
            }
            SetCameraMode(true);
            if (GameplayUI != null) GameplayUI.ClosePanels();
            if (UI != null) UI.ShowMainMenu();
        }

        // Called by UI: start a new world with the given seed.
        public void StartGame(int seed)
        {
            if (Chunks == null || Player == null) return;
            bool returningToMenu = State == GameState.Menu && _hasStartedWorld;
            if (returningToMenu && (seed != _activeSeed || Chunks.ChunkCount > 0))
                Chunks.ResetWorld();
            _activeSeed = seed;
            _hasStartedWorld = true;
            Chunks.Seed = seed;
            UIOpen = false;
            Player.Dead = false;
            Player.SetFlyMode(false);
            Player.SetThirdPerson(false);
            // Close the old panels before clearing the new world's inventory;
            // otherwise a grid overflow could be returned into the fresh game.
            if (GameplayUI != null) GameplayUI.ClosePanels();
            if (Inventory != null) Inventory.Clear();
            var drops = FindAnyObjectByType<DropManager>();
            if (drops != null) drops.Clear();
            var furnaces = FindAnyObjectByType<FurnaceManager>();
            if (furnaces != null) furnaces.Clear();
            var survival = Player.GetComponent<PlayerSurvival>();
            if (survival != null) survival.Stats.Respawn();
            State = GameState.Playing;
            _worldReady = false;

            SetCameraMode(false);
            if (UI != null) UI.HideAll();
            Player.Paused = false;
            Player.ReacquireCursor();
            Player.TeleportToSpawn();
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            UIOpen = false;
            State = GameState.Paused;
            if (Save != null && !ChunkManager.EnableMeshDiagnostics) Save.SaveGame();
            Player.Paused = true;
            Player.ReleaseCursor();
            if (UI != null) UI.ShowPauseMenu();
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            UIOpen = false;
            State = GameState.Playing;
            Player.Paused = false;
            Player.ReacquireCursor();
            if (UI != null) UI.HidePauseMenu();
        }

        public bool SaveGame() => Save != null && !ChunkManager.EnableMeshDiagnostics && Save.SaveGame();
        public bool LoadGame() => Save != null && Save.LoadGame();
        public bool HasSavedGame() => SaveSystem.HasSave();
        public void ContinueGame() { if (!LoadGame() && UI != null) UI.ShowMainMenu(); }

        public void QuitToMenu()
        {
            if (State == GameState.Playing && Save != null && !ChunkManager.EnableMeshDiagnostics) Save.SaveGame();
            EnterMenu();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && State == GameState.Playing && Save != null && !ChunkManager.EnableMeshDiagnostics) Save.SaveGame();
        }

        void OnApplicationQuit()
        {
            if ((State == GameState.Playing || State == GameState.Paused) && Save != null && !ChunkManager.EnableMeshDiagnostics)
                Save.SaveGame();
        }

        public void RestartWorld()
        {
            if (Chunks != null) Chunks.ResetWorld();
            StartGame(_activeSeed);
        }

        void CheckWorldReady()
        {
            if (_worldReady || Chunks == null || Player == null) return;
            int cx = ChunkManager.WorldXToChunk(Player.transform.position.x);
            int cz = ChunkManager.WorldZToChunk(Player.transform.position.z);
            var chunk = Chunks.GetChunk(cx, cz);
            if (chunk != null && chunk.Generated && chunk.Meshed) _worldReady = true;
        }

        public void OnWorldMeshed(Chunk chunk) => CheckWorldReady();

        public bool WorldReady => _worldReady;
        public int ActiveSeed => _activeSeed;
    }
}
