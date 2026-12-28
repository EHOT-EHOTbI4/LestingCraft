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

        public enum State { Menu, Playing, Paused }
        public State State { get; private set; }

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
            State = State.Menu;
            UI.ShowMainMenu();
        }

        void Update()
        {
            if (State == State.Playing)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                    Pause();
            }
            else if (State == State.Paused)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                    Resume();
            }
        }

        void LateUpdate()
        {
            // golden-hour fly-through behind the menu
            if (State == State.Menu && MenuCamera != null && UI != null && UI.MenuVisible)
            {
                float t = Time.time * 0.02f;
                MenuCamera.transform.position = new Vector3(
                    Mathf.Sin(t * 0.7f) * 34f,
                    46f + Mathf.Sin(t * 0.5f) * 8f,
                    Mathf.Cos(t * 0.7f) * 34f);
                MenuCamera.transform.LookAt(0, 30f, 0);
            }
        }

        // Called by UI: start a new world with the given seed
        public void StartGame(int seed)
        {
            _activeSeed = seed;
            Chunks.Seed = seed;
            State = State.Playing;

            UI.HideAll();
            Player.Paused = false;
            Player.ReacquireCursor();
            Player.TeleportToSpawn();

            _worldReady = false;
        }

        public void Pause()
        {
            if (State != State.Playing) return;
            State = State.Paused;
            Player.Paused = true;
            Player.ReleaseCursor();
            UI.ShowPauseMenu();
        }

        public void Resume()
        {
            if (State != State.Paused) return;
            State = State.Playing;
            Player.Paused = false;
            Player.ReacquireCursor();
            UI.HidePauseMenu();
        }

        public void QuitToMenu()
        {
            State = State.Menu;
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
            if (!_worldReady && Chunks.IsLoaded(Chunks.WorldXToChunk(Player.transform.position.x),
                                               Chunks.WorldZToChunk(Player.transform.position.z)))
            {
                _worldReady = true;
            }
        }

        public bool WorldReady => _worldReady;
        public int ActiveSeed => _activeSeed;
    }
}
