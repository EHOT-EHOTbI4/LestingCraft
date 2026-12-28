using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LestingCraft
{
    // Top-level game state machine: MainMenu -> Playing -> Paused.
    // Creates texture arrays + materials and wires ChunkManager + PlayerController.
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("World spawn")]
        public int DefaultSeed = 20240711;
        public float SpawnX = 24f;
        public float SpawnZ = 24f;

        [Header("References")]
        public ChunkManager Chunks;
        public PlayerController Player;
        public UIManager UI;
        public Camera MenuCamera;

        public enum GameState { Menu, Playing, Paused }
        public GameState State { get; private set; }

        bool _worldReady;
        int _activeSeed;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void Start()
        {
            State = GameState.Menu;
            UI.ShowMainMenu();
        }

        void Update()
        {
            if (State == GameState.Playing)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                    Pause();
            }
            else if (State == GameState.Paused)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                    Resume();
            }
        }

        void LateUpdate()
        {
            // golden-hour fly-through behind the menu
            if (State == GameState.Menu && MenuCamera != null && UI != null && UI.MenuVisible)
            {
                float t = Time.time * 0.02f;
                MenuCamera.transform.position = new Vector3(
                    Mathf.Sin(t * 0.7f) * 34f,
                    46f + Mathf.Sin(t * 0.5f) * 8f,
                    Mathf.Cos(t * 0.7f) * 34f);
                MenuCamera.transform.LookAt(new Vector3(0, 30f, 0));
            }
        }

        // Called by UI: start a new world with the given seed
        public void StartGame(int seed)
        {
            _activeSeed = seed;
            Chunks.Seed = seed;
            State = GameState.Playing;

            UI.HideAll();
            Player.Paused = false;
            Player.ReacquireCursor();
            Player.TeleportToSpawn();

            _worldReady = false;
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            State = GameState.Paused;
            Player.Paused = true;
            Player.ReleaseCursor();
            UI.ShowPauseMenu();
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            State = GameState.Playing;
            Player.Paused = false;
            Player.ReacquireCursor();
            UI.HidePauseMenu();
        }

        public void QuitToMenu()
        {
            State = GameState.Menu;
            Player.Paused = true;
            Player.ReleaseCursor();
            UI.ShowMainMenu();
        }

        public void RestartWorld()
        {
            // re-seed and teleport
            StartGame(_activeSeed);
        }

        public void OnWorldMeshed(Chunk chunk)
        {
            if (!_worldReady && Chunks.IsLoaded(ChunkManager.WorldXToChunk(Player.transform.position.x),
                                               ChunkManager.WorldZToChunk(Player.transform.position.z)))
            {
                _worldReady = true;
            }
        }

        public bool WorldReady => _worldReady;
        public int ActiveSeed => _activeSeed;
    }
}
