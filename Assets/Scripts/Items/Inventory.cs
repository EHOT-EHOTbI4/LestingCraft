using System;

namespace LestingCraft
{
    [Serializable]
    public class ItemStack
    {
        public ItemId Id;
        public int Count;
        public int Durability;

        public ItemStack() { Id = ItemId.None; Count = 0; Durability = 0; }
        public ItemStack(ItemId id, int count = 1)
        {
            Id = id;
            Count = Math.Max(0, count);
            var def = ItemDatabase.Get(id);
            Durability = def.maxDurability > 0 && Count > 0 ? def.maxDurability : 0;
            if (Count == 0) Id = ItemId.None;
        }
        public bool IsEmpty => Id == ItemId.None || Count <= 0;
        public ItemDef Def => ItemDatabase.Get(Id);
        public int MaxStack => Def.maxStack;
        public ItemStack Clone() => new ItemStack { Id = Id, Count = Count, Durability = Durability };
        public void Clear() { Id = ItemId.None; Count = 0; Durability = 0; }
        public static bool CanMerge(ItemStack a, ItemStack b)
        {
            if (a == null || b == null || a.IsEmpty || b.IsEmpty || a.Id != b.Id) return false;
            var def = ItemDatabase.Get(a.Id);
            if (def.maxStack <= 1) return a.Durability == b.Durability;
            return true;
        }
    }

    // Plain C# inventory model. It has no Unity dependency, which makes the
    // stack rules testable without launching a scene.
    public sealed class Inventory
    {
        public const int HotbarSize = 9;
        public const int MainSize = 27;
        public const int SlotCount = HotbarSize + MainSize;
        public const int EquipmentCount = 4;

        readonly ItemStack[] _slots = new ItemStack[SlotCount];
        readonly ItemStack[] _equipment = new ItemStack[EquipmentCount];
        int _selectedIndex;

        public event Action Changed;
        public event Action<int> SelectionChanged;

        public Inventory()
        {
            for (int i = 0; i < SlotCount; i++) _slots[i] = new ItemStack();
            for (int i = 0; i < EquipmentCount; i++) _equipment[i] = new ItemStack();
        }

        public int SelectedIndex
        {
            get => _selectedIndex;
            set
            {
                int next = Math.Max(0, Math.Min(HotbarSize - 1, value));
                if (_selectedIndex == next) return;
                _selectedIndex = next;
                SelectionChanged?.Invoke(next);
                Changed?.Invoke();
            }
        }

        public ItemStack Selected => _slots[_selectedIndex];
        public ItemStack GetSlot(int index) => index >= 0 && index < SlotCount ? _slots[index] : null;
        public ItemStack GetEquipment(int index) => index >= 0 && index < EquipmentCount ? _equipment[index] : null;
        public int CountItem(ItemId id)
        {
            int result = 0;
            for (int i = 0; i < SlotCount; i++) if (_slots[i].Id == id) result += _slots[i].Count;
            return result;
        }

        public bool CanAdd(ItemStack stack)
        {
            if (stack == null || stack.IsEmpty) return true;
            var temp = Clone();
            return temp.AddInternal(stack.Clone()) == null;
        }

        // Returns the unaccepted remainder, or null when the whole stack fit.
        public ItemStack Add(ItemStack stack)
        {
            if (stack == null || stack.IsEmpty) return null;
            var result = AddInternal(stack.Clone());
            Changed?.Invoke();
            return result;
        }

        public int Add(ItemId id, int count)
        {
            if (count <= 0 || id == ItemId.None) return 0;
            var remainder = Add(new ItemStack(id, count));
            return count - (remainder != null ? remainder.Count : 0);
        }

        ItemStack AddInternal(ItemStack stack)
        {
            var def = ItemDatabase.Get(stack.Id);
            int remaining = stack.Count;
            // First fill compatible existing stacks.
            for (int i = 0; i < SlotCount && remaining > 0; i++)
            {
                var target = _slots[i];
                if (target.IsEmpty || target.Id != stack.Id) continue;
                if (def.maxStack > 1 || target.Durability == stack.Durability)
                {
                    int amount = Math.Min(remaining, def.maxStack - target.Count);
                    if (amount <= 0) continue;
                    target.Count += amount;
                    remaining -= amount;
                }
            }
            // Tools and other non-stackable items need a free slot each.
            for (int i = 0; i < SlotCount && remaining > 0; i++)
            {
                if (!_slots[i].IsEmpty) continue;
                int amount = def.maxStack <= 1 ? 1 : Math.Min(remaining, def.maxStack);
                _slots[i] = new ItemStack(stack.Id, amount) { Durability = stack.Durability };
                remaining -= amount;
            }
            if (remaining <= 0) return null;
            return new ItemStack(stack.Id, remaining) { Durability = stack.Durability };
        }

        public bool Remove(ItemId id, int count)
        {
            if (count <= 0) return true;
            if (CountItem(id) < count) return false;
            int remaining = count;
            for (int i = 0; i < SlotCount && remaining > 0; i++)
            {
                var slot = _slots[i];
                if (slot.Id != id || slot.IsEmpty) continue;
                int amount = Math.Min(remaining, slot.Count);
                slot.Count -= amount;
                remaining -= amount;
                if (slot.Count == 0) slot.Clear();
            }
            Changed?.Invoke();
            return remaining == 0;
        }

        public ItemStack Take(int index, int count = -1)
        {
            if (index < 0 || index >= SlotCount || _slots[index].IsEmpty) return null;
            var slot = _slots[index];
            int amount = count < 0 ? slot.Count : Math.Min(count, slot.Count);
            if (amount <= 0) return null;
            var result = new ItemStack(slot.Id, amount) { Durability = slot.Durability };
            slot.Count -= amount;
            if (slot.Count == 0) slot.Clear();
            Changed?.Invoke();
            return result;
        }

        public void SetSlot(int index, ItemStack stack)
        {
            if (index < 0 || index >= SlotCount) return;
            _slots[index] = stack != null && !stack.IsEmpty ? stack.Clone() : new ItemStack();
            Changed?.Invoke();
        }

        public void SetEquipment(int index, ItemStack stack)
        {
            if (index < 0 || index >= EquipmentCount) return;
            _equipment[index] = stack != null && !stack.IsEmpty ? stack.Clone() : new ItemStack();
            Changed?.Invoke();
        }

        public bool MoveOrMerge(int from, int to)
        {
            if (from == to || from < 0 || from >= SlotCount || to < 0 || to >= SlotCount) return false;
            var source = _slots[from];
            var target = _slots[to];
            if (source.IsEmpty) return false;
            if (target.IsEmpty)
            {
                _slots[to] = source.Clone();
                source.Clear();
            }
            else if (ItemStack.CanMerge(source, target) && target.Count < target.MaxStack)
            {
                int amount = Math.Min(source.Count, target.MaxStack - target.Count);
                target.Count += amount;
                source.Count -= amount;
                if (source.Count == 0) source.Clear();
            }
            else
            {
                _slots[from] = target.Clone();
                _slots[to] = source.Clone();
            }
            Changed?.Invoke();
            return true;
        }

        public bool Split(int index, int count)
        {
            if (index < 0 || index >= SlotCount) return false;
            var source = _slots[index];
            if (source.IsEmpty || count <= 0 || count >= source.Count) return false;
            int destination = FindEmptySlot(index < HotbarSize ? HotbarSize : 0, index < HotbarSize ? SlotCount : HotbarSize);
            if (destination < 0) destination = FindEmptySlot(0, SlotCount, index);
            if (destination < 0) return false;
            _slots[destination] = new ItemStack(source.Id, count) { Durability = source.Durability };
            source.Count -= count;
            Changed?.Invoke();
            return true;
        }

        public bool QuickMove(int index)
        {
            if (index < 0 || index >= SlotCount || _slots[index].IsEmpty) return false;
            int start = index < HotbarSize ? HotbarSize : 0;
            int end = index < HotbarSize ? SlotCount : HotbarSize;
            var temp = Clone();
            bool moved = temp.TransferInternal(index, start, end, int.MaxValue);
            if (!moved) return false;
            CopyFrom(temp);
            return true;
        }

        public bool Transfer(int from, int start, int end, int count)
        {
            if (from < 0 || from >= SlotCount || start < 0 || end > SlotCount || start >= end || count <= 0 ||
                (from >= start && from < end)) return false;
            var temp = Clone();
            bool moved = temp.TransferInternal(from, start, end, count);
            if (!moved) return false;
            CopyFrom(temp);
            return true;
        }

        bool TransferInternal(int from, int start, int end, int count)
        {
            var source = _slots[from];
            if (source.IsEmpty) return false;
            int remaining = Math.Min(count, source.Count);
            int initial = remaining;
            var def = ItemDatabase.Get(source.Id);
            for (int i = start; i < end && remaining > 0; i++)
            {
                var target = _slots[i];
                if (target.IsEmpty || target.Id != source.Id) continue;
                if (def.maxStack > 1 || target.Durability == source.Durability)
                {
                    int amount = Math.Min(remaining, def.maxStack - target.Count);
                    if (amount <= 0) continue;
                    target.Count += amount;
                    remaining -= amount;
                }
            }
            for (int i = start; i < end && remaining > 0; i++)
            {
                if (!_slots[i].IsEmpty) continue;
                int amount = def.maxStack <= 1 ? 1 : Math.Min(remaining, def.maxStack);
                _slots[i] = new ItemStack(source.Id, amount) { Durability = source.Durability };
                remaining -= amount;
            }
            // remaining is the part that did not fit in the destination.
            source.Count = remaining;
            if (source.Count == 0) source.Clear();
            if (remaining == initial) return false;
            Changed?.Invoke();
            return true;
        }

        public bool Equip(int inventoryIndex, int equipmentIndex)
        {
            if (inventoryIndex < 0 || inventoryIndex >= SlotCount || equipmentIndex < 0 || equipmentIndex >= EquipmentCount) return false;
            var item = _slots[inventoryIndex];
            var def = ItemDatabase.Get(item.Id);
            if (item.IsEmpty || def.category != ItemCategory.Armor || def.equipmentSlot != (EquipmentSlot)(equipmentIndex + 1)) return false;
            var old = _equipment[equipmentIndex];
            _equipment[equipmentIndex] = item.Clone();
            _slots[inventoryIndex] = old.IsEmpty ? new ItemStack() : old.Clone();
            Changed?.Invoke();
            return true;
        }

        public bool Unequip(int equipmentIndex)
        {
            if (equipmentIndex < 0 || equipmentIndex >= EquipmentCount || _equipment[equipmentIndex].IsEmpty) return false;
            int destination = FindEmptySlot(0, SlotCount);
            if (destination < 0) return false;
            _slots[destination] = _equipment[equipmentIndex].Clone();
            _equipment[equipmentIndex].Clear();
            Changed?.Invoke();
            return true;
        }

        public void DamageTool(int index, int amount = 1)
        {
            if (index < 0 || index >= SlotCount || amount <= 0) return;
            var slot = _slots[index];
            var def = ItemDatabase.Get(slot.Id);
            if (slot.IsEmpty || def.maxDurability <= 0) return;
            slot.Durability = Math.Max(0, slot.Durability - amount);
            if (slot.Durability == 0) slot.Clear();
            Changed?.Invoke();
        }

        public Inventory Clone()
        {
            var result = new Inventory { _selectedIndex = _selectedIndex };
            for (int i = 0; i < SlotCount; i++) result._slots[i] = _slots[i].Clone();
            for (int i = 0; i < EquipmentCount; i++) result._equipment[i] = _equipment[i].Clone();
            return result;
        }

        public void CopyFrom(Inventory other)
        {
            if (other == null) return;
            for (int i = 0; i < SlotCount; i++) _slots[i] = other._slots[i].Clone();
            for (int i = 0; i < EquipmentCount; i++) _equipment[i] = other._equipment[i].Clone();
            _selectedIndex = other._selectedIndex;
            Changed?.Invoke();
        }

        public ItemStack[] GetSlotsSnapshot()
        {
            var result = new ItemStack[SlotCount];
            for (int i = 0; i < SlotCount; i++) result[i] = _slots[i].Clone();
            return result;
        }

        public ItemStack[] GetEquipmentSnapshot()
        {
            var result = new ItemStack[EquipmentCount];
            for (int i = 0; i < EquipmentCount; i++) result[i] = _equipment[i].Clone();
            return result;
        }

        public void Restore(ItemStack[] slots, ItemStack[] equipment)
        {
            if (slots == null || slots.Length != SlotCount) throw new ArgumentException("Invalid inventory slot count");
            if (equipment == null || equipment.Length != EquipmentCount) throw new ArgumentException("Invalid equipment slot count");
            for (int i = 0; i < SlotCount; i++) _slots[i] = slots[i] != null && !slots[i].IsEmpty ? slots[i].Clone() : new ItemStack();
            for (int i = 0; i < EquipmentCount; i++) _equipment[i] = equipment[i] != null && !equipment[i].IsEmpty ? equipment[i].Clone() : new ItemStack();
            _selectedIndex = Math.Max(0, Math.Min(HotbarSize - 1, _selectedIndex));
            Changed?.Invoke();
        }

        public void Clear()
        {
            for (int i = 0; i < SlotCount; i++) _slots[i].Clear();
            for (int i = 0; i < EquipmentCount; i++) _equipment[i].Clear();
            _selectedIndex = 0;
            Changed?.Invoke();
        }

        int FindEmptySlot(int start, int end, int ignore = -1)
        {
            for (int i = start; i < end; i++) if (i != ignore && _slots[i].IsEmpty) return i;
            return -1;
        }
    }
}
