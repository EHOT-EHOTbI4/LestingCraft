using System;
using System.Collections.Generic;

namespace LestingCraft
{
    // The inventory's 2x2 grid is a real item container, not a decorative
    // recipe picture. All transfers are performed on an inventory clone first;
    // a failed transfer therefore cannot consume or duplicate an item.
    public sealed class CraftingGrid
    {
        public const int SlotCount = 4;
        readonly ItemStack[] _slots = new ItemStack[SlotCount];

        public Inventory Inventory { get; private set; }
        public event Action Changed;

        public CraftingGrid(Inventory inventory)
        {
            Inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            for (int i = 0; i < SlotCount; i++) _slots[i] = new ItemStack();
        }

        public ItemStack GetSlot(int index)
        {
            return index >= 0 && index < SlotCount && _slots[index] != null
                ? _slots[index].Clone() : new ItemStack();
        }

        public CraftingRecipe GetResult()
        {
            var recipe = FindRecipe();
            return recipe != null ? new ItemStack(recipe.Result, recipe.ResultCount) : null;
        }

        public bool MoveFromInventory(int inventoryIndex, int gridIndex)
        {
            if (gridIndex < 0 || gridIndex >= SlotCount || inventoryIndex < 0 || inventoryIndex >= Inventory.SlotCount) return false;
            var source = Inventory.GetSlot(inventoryIndex);
            if (source == null || source.IsEmpty) return false;

            var temp = Inventory.Clone();
            var moved = temp.Take(inventoryIndex);
            if (moved == null) return false;
            var previous = _slots[gridIndex].Clone();
            temp.SetSlot(inventoryIndex, previous.IsEmpty ? new ItemStack() : previous);
            _slots[gridIndex] = moved.Clone();
            Inventory.CopyFrom(temp);
            Changed?.Invoke();
            return true;
        }

        public bool MoveToInventory(int gridIndex)
        {
            if (gridIndex < 0 || gridIndex >= SlotCount || _slots[gridIndex].IsEmpty) return false;
            var temp = Inventory.Clone();
            if (temp.Add(_slots[gridIndex].Clone()) != null) return false;
            _slots[gridIndex].Clear();
            Inventory.CopyFrom(temp);
            Changed?.Invoke();
            return true;
        }

        // Dropping a grid stack onto a specific inventory slot swaps the two
        // stacks. This also handles non-stackable tools without losing durability.
        public bool MoveToInventory(int gridIndex, int inventoryIndex)
        {
            if (gridIndex < 0 || gridIndex >= SlotCount || inventoryIndex < 0 || inventoryIndex >= Inventory.SlotCount || _slots[gridIndex].IsEmpty) return false;
            var temp = Inventory.Clone();
            var previous = temp.GetSlot(inventoryIndex).Clone();
            temp.SetSlot(inventoryIndex, _slots[gridIndex].Clone());
            _slots[gridIndex] = previous.IsEmpty ? new ItemStack() : previous;
            Inventory.CopyFrom(temp);
            Changed?.Invoke();
            return true;
        }

        public bool MoveHalfToInventory(int gridIndex)
        {
            if (gridIndex < 0 || gridIndex >= SlotCount) return false;
            var source = _slots[gridIndex];
            if (source.IsEmpty || source.Count < 2 || source.MaxStack <= 1) return false;
            int amount = Math.Max(1, source.Count / 2);
            var moved = new ItemStack(source.Id, amount) { Durability = source.Durability };
            var temp = Inventory.Clone();
            if (temp.Add(moved) != null) return false;
            source.Count -= amount;
            if (source.Count == 0) source.Clear();
            Inventory.CopyFrom(temp);
            Changed?.Invoke();
            return true;
        }

        public bool Swap(int first, int second)
        {
            if (first < 0 || first >= SlotCount || second < 0 || second >= SlotCount || first == second) return false;
            var temp = _slots[first].Clone();
            _slots[first] = _slots[second].Clone();
            _slots[second] = temp;
            Changed?.Invoke();
            return true;
        }

        public CraftingRecipe FindRecipe()
        {
            var required = new Dictionary<ItemId, int>();
            var actual = new Dictionary<ItemId, int>();
            int requiredCount = 0;
            int actualCount = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                if (_slots[i].IsEmpty) continue;
                actual[_slots[i].Id] = actual.TryGetValue(_slots[i].Id, out int count) ? count + _slots[i].Count : _slots[i].Count;
                actualCount += _slots[i].Count;
            }
            if (actualCount == 0) return null;

            for (int i = 0; i < RecipeDatabase.Recipes.Length; i++)
            {
                var recipe = RecipeDatabase.Recipes[i];
                if (recipe.Station != CraftingStation.None || recipe.Ingredients == null || recipe.Ingredients.Length == 0) continue;
                required.Clear();
                requiredCount = 0;
                for (int j = 0; j < recipe.Ingredients.Length; j++)
                {
                    var ingredient = recipe.Ingredients[j];
                    required[ingredient.Id] = required.TryGetValue(ingredient.Id, out int count) ? count + ingredient.Count : ingredient.Count;
                    requiredCount += ingredient.Count;
                }
                if (requiredCount != actualCount || required.Count != actual.Count) continue;
                bool matches = true;
                foreach (var pair in required)
                {
                    if (!actual.TryGetValue(pair.Key, out int count) || count != pair.Value) { matches = false; break; }
                }
                if (matches) return recipe;
            }
            return null;
        }

        public bool CanCraft(out string reason)
        {
            reason = "";
            var recipe = FindRecipe();
            if (recipe == null) { reason = "Комбинация не соответствует рецепту"; return false; }
            var temp = Inventory.Clone();
            if (temp.Add(new ItemStack(recipe.Result, recipe.ResultCount)) != null)
            {
                reason = "Инвентарь переполнен";
                return false;
            }
            return true;
        }

        public bool Craft()
        {
            if (!CanCraft(out _)) return false;
            var recipe = FindRecipe();
            var temp = Inventory.Clone();
            if (temp.Add(new ItemStack(recipe.Result, recipe.ResultCount)) != null) return false;
            for (int i = 0; i < SlotCount; i++) _slots[i].Clear();
            Inventory.CopyFrom(temp);
            Changed?.Invoke();
            return true;
        }

        public List<ItemStack> Drain()
        {
            var result = new List<ItemStack>();
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_slots[i].IsEmpty) result.Add(_slots[i].Clone());
                _slots[i].Clear();
            }
            Changed?.Invoke();
            return result;
        }

        // Used only when a panel closes and there is nowhere to drop an
        // overflow stack. The item is put back rather than silently deleted.
        public bool Restore(ItemStack stack)
        {
            if (stack == null || stack.IsEmpty) return true;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_slots[i].IsEmpty) continue;
                _slots[i] = stack.Clone();
                Changed?.Invoke();
                return true;
            }
            return false;
        }

        public bool HasItems()
        {
            for (int i = 0; i < SlotCount; i++) if (!_slots[i].IsEmpty) return true;
            return false;
        }
    }
}
