using System.Collections.Generic;
using UnityEngine;

namespace LestingCraft
{
    // Owns the state of placed furnaces. The voxel block remains the source of
    // truth for position; this component owns only its three item slots and
    // smelting timers, and serializes those states with the existing save file.
    public class FurnaceManager : MonoBehaviour
    {
        public GameManager Game;
        readonly Dictionary<Vector3Int, FurnaceState> _states = new Dictionary<Vector3Int, FurnaceState>();

        void Start()
        {
            if (Game == null) Game = GameManager.Instance;
        }

        void Update() => Tick();

        public FurnaceState GetState(Vector3Int position)
        {
            if (!_states.TryGetValue(position, out var state))
            {
                state = new FurnaceState();
                _states[position] = state;
            }
            return state;
        }

        public bool InsertFromSelected(Vector3Int position, bool fuel)
        {
            if (Game == null || Game.Inventory == null) return false;
            var inventory = Game.Inventory;
            var selected = inventory.Selected;
            if (selected == null || selected.IsEmpty) return false;
            var state = GetState(position);
            ItemId id = selected.Id;
            if (fuel)
            {
                if (FurnaceRecipes.GetFuelValue(id) <= 0f) return false;
                if (!state.Fuel.IsEmpty && state.Fuel.Id != id) return false;
                if (state.Fuel.Count >= ItemDatabase.Get(id).maxStack) return false;
            }
            else
            {
                if (!FurnaceRecipes.Get(id).HasValue) return false;
                if (!state.Input.IsEmpty && state.Input.Id != id) return false;
                if (state.Input.Count >= ItemDatabase.Get(id).maxStack) return false;
            }

            var temp = inventory.Clone();
            if (temp.Take(inventory.SelectedIndex, 1) == null) return false;
            if (fuel)
            {
                if (state.Fuel.IsEmpty) state.Fuel = new ItemStack(id, 1);
                else state.Fuel.Count++;
            }
            else
            {
                if (state.Input.IsEmpty) state.Input = new ItemStack(id, 1);
                else state.Input.Count++;
            }
            inventory.CopyFrom(temp);
            return true;
        }

        public bool TakeOutput(Vector3Int position)
        {
            if (Game == null || Game.Inventory == null) return false;
            var state = GetState(position);
            if (state.Output == null || state.Output.IsEmpty) return false;
            var temp = Game.Inventory.Clone();
            if (temp.Add(state.Output.Clone()) != null) return false;
            state.Output.Clear();
            Game.Inventory.CopyFrom(temp);
            return true;
        }

        public void Tick()
        {
            if (Game == null || Game.State != GameManager.GameState.Playing) return;
            float dt = Time.deltaTime;
            foreach (var pair in _states) pair.Value.Tick(dt);
        }

        public void BreakFurnace(Vector3Int position)
        {
            if (!_states.TryGetValue(position, out var state)) return;
            var drops = FindAnyObjectByType<DropManager>();
            Vector3 center = new Vector3(position.x + 0.5f, position.y + 0.5f, position.z + 0.5f);
            if (drops != null)
            {
                SpawnDrop(drops, state.Input, center);
                SpawnDrop(drops, state.Fuel, center);
                SpawnDrop(drops, state.Output, center);
            }
            _states.Remove(position);
        }

        static void SpawnDrop(DropManager drops, ItemStack stack, Vector3 center)
        {
            if (stack == null || stack.IsEmpty) return;
            drops.Spawn(stack.Clone(), center + Vector3.up * 0.4f,
                new Vector3(Random.Range(-0.8f, 0.8f), 2f, Random.Range(-0.8f, 0.8f)));
        }

        public List<KeyValuePair<Vector3Int, FurnaceState>> GetStatesSnapshot()
        {
            var result = new List<KeyValuePair<Vector3Int, FurnaceState>>();
            foreach (var pair in _states) result.Add(new KeyValuePair<Vector3Int, FurnaceState>(pair.Key, pair.Value.Clone()));
            return result;
        }

        public void Restore(IEnumerable<KeyValuePair<Vector3Int, FurnaceState>> states)
        {
            Clear();
            if (states == null) return;
            foreach (var pair in states) _states[pair.Key] = pair.Value != null ? pair.Value.Clone() : new FurnaceState();
        }

        public void Clear() => _states.Clear();
    }
}
