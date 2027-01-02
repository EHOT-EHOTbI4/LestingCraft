using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LestingCraft
{
    public partial class GameplayUIManager
    {
        RectTransform _inventoryPanel;

        void BuildInventoryPanel()
        {
            _inventoryRoot = _ui.FullRoot(CanvasRoot, "InventoryPanel").gameObject;
            var dim = _ui.Image(_inventoryRoot.transform, "Dim", null, Vector2.one * 0.5f, Vector2.zero, new Vector2(10f, 10f), new Color(0f, 0f, 0f, 0.34f));
            var dimRect = (RectTransform)dim.transform;
            dimRect.anchorMin = Vector2.zero; dimRect.anchorMax = Vector2.one; dimRect.offsetMin = Vector2.zero; dimRect.offsetMax = Vector2.zero;
            dim.raycastTarget = true;

            // The hotbar is the last row in the window. The 27 backpack slots
            // sit directly above it; equipment and the 2x2 grid have their own
            // columns so no panel depends on a stale absolute layout.
            var panel = _ui.Panel(_inventoryRoot.transform, "InventoryWindow", Vector2.one * 0.5f, Vector2.zero, new Vector2(1120f, 700f));
            _inventoryPanel = panel.rectTransform;
            _ui.Text(_inventoryPanel, "ИНВЕНТАРЬ", new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(400f, 42f), 28, UIFactory.TextColor);
            _ui.Button(_inventoryPanel, "X", new Vector2(1f, 1f), new Vector2(-32f, -32f), new Vector2(42f, 42f), new Color(0.35f, 0.20f, 0.24f), ClosePanels);

            var craft = _ui.Panel(_inventoryPanel, "InventoryCrafting2x2", Vector2.one * 0.5f, new Vector2(-420f, 105f), new Vector2(250f, 330f), new Color(0.045f, 0.075f, 0.11f, 0.94f));
            _ui.Text(craft.transform, "РЕМЕСЛО 2 × 2", new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(230f, 28f), 18, UIFactory.TextColor);
            _inventoryGrid = new CraftingGrid(Inventory);
            for (int i = 0; i < CraftingGrid.SlotCount; i++)
            {
                int column = i % 2;
                int row = i / 2;
                CreateInventoryGridSlot(craft.transform, i, new Vector2((column - 0.5f) * 68f, 62f - row * 68f));
            }
            var resultCell = _ui.Slot(craft.transform, "InventoryCraftResult", Vector2.one * 0.5f, new Vector2(82f, 0f), new Vector2(58f, 58f));
            _gridResultIcon = _ui.Image(resultCell.transform, "Icon", _icons.Get(ItemId.None), Vector2.one * 0.5f, Vector2.zero, new Vector2(46f, 46f), Color.white);
            _gridResultCount = _ui.Text(resultCell.transform, "", new Vector2(1f, 0f), new Vector2(-7f, 7f), new Vector2(30f, 20f), 14, Color.white, TextAlignmentOptions.Right);
            _gridResultButton = resultCell.gameObject.AddComponent<Button>();
            _gridResultButton.onClick.AddListener(CraftInventoryGrid);
            _gridStatus = _ui.Text(craft.transform, "Перетащите предметы в сетку", new Vector2(0.5f, 0f), new Vector2(-18f, 30f), new Vector2(190f, 42f), 12, UIFactory.MutedColor);
            _ui.Button(craft.transform, "КРАФТ", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(220f, 40f), new Color(0.20f, 0.42f, 0.30f), OpenCrafting);

            CreateCharacterPreview(_inventoryPanel, new Vector2(0f, 115f));

            var armor = _ui.Panel(_inventoryPanel, "ArmorSlots", Vector2.one * 0.5f, new Vector2(420f, 145f), new Vector2(170f, 310f), new Color(0.045f, 0.075f, 0.11f, 0.94f));
            _ui.Text(armor.transform, "БРОНЯ", new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(150f, 26f), 17, UIFactory.TextColor);
            for (int i = 0; i < Inventory.EquipmentCount; i++)
            {
                var equipmentSlot = CreateSlot(armor.transform, 0, true, i, Vector2.one * 0.5f, new Vector2(0f, 102f - i * 65f));
                equipmentSlot.EmptyIcon = _icons.GetArmorSlot(i);
                equipmentSlot.EmptyIconColor = new Color(0.65f, 0.75f, 0.82f, 0.42f);
                equipmentSlot.Refresh();
            }

            var backpack = _ui.Panel(_inventoryPanel, "BackpackSlots", Vector2.one * 0.5f, new Vector2(0f, -165f), new Vector2(570f, 190f), new Color(0.045f, 0.075f, 0.11f, 0.94f));
            _ui.Text(backpack.transform, "РЮКЗАК · ОСНОВНОЙ ИНВЕНТАРЬ", new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(540f, 20f), 14, UIFactory.MutedColor);
            for (int i = 9; i < Inventory.SlotCount; i++)
            {
                int n = i - 9;
                int column = n % 9;
                int row = n / 9;
                CreateSlot(backpack.transform, i, false, 0, Vector2.one * 0.5f, new Vector2((column - 4) * 60f, 40f - row * 50f));
            }

            var hotbar = _ui.Panel(_inventoryPanel, "InventoryHotbar", Vector2.one * 0.5f, new Vector2(0f, -305f), new Vector2(570f, 76f), new Color(0.025f, 0.045f, 0.070f, 0.88f));
            _ui.Text(hotbar.transform, "ХОТБАР", new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(250f, 18f), 13, UIFactory.MutedColor);
            for (int i = 0; i < Inventory.HotbarSize; i++)
                CreateSlot(hotbar.transform, i, false, 0, Vector2.one * 0.5f, new Vector2((i - 4) * 60f, -8f));
            _inventoryRoot.SetActive(false);
            RefreshInventoryGrid();
        }

        public void ClickSlot(InventorySlotView slot)
        {
            if (slot == null || Inventory == null) return;
            if (slot.Equipment)
            {
                Inventory.Unequip(slot.EquipmentIndex);
                return;
            }
            if (slot.IsHotbar)
            {
                Inventory.SelectedIndex = slot.SlotIndex;
                return;
            }
            // A normal click is a quick transfer; precise placement remains
            // available through drag and drop.
            Inventory.QuickMove(slot.SlotIndex);
        }

        public void SplitSlot(InventorySlotView slot)
        {
            if (slot == null || slot.Equipment || Inventory == null) return;
            var stack = slot.Stack;
            if (stack == null || stack.IsEmpty || stack.Count < 2) return;
            int amount = Mathf.Max(1, stack.Count / 2);
            if (!Inventory.Split(slot.SlotIndex, amount)) OnStatus("Нет свободного слота для разделения");
        }

        public void QuickMoveSlot(InventorySlotView slot)
        {
            if (slot == null || Inventory == null) return;
            if (slot.Equipment) Inventory.Unequip(slot.EquipmentIndex);
            else Inventory.QuickMove(slot.SlotIndex);
        }

        public void EndDrag(InventorySlotView source, Vector2 screenPosition)
        {
            if (_dragIcon != null) _dragIcon.gameObject.SetActive(false);
            var target = FindSlotAt(screenPosition);
            _dragSource = null;
            if (source == null || target == null || source == target) return;
            DropOnSlot(source, target);
        }

        void DropOnSlot(InventorySlotView source, InventorySlotView target)
        {
            if (source == null || target == null) return;
            if (source.IsCraftingGrid || target.IsCraftingGrid)
            {
                DropCraftingOnSlot(source, target);
                return;
            }
            if (source.Equipment && target.Equipment)
            {
                if (source.EquipmentIndex == target.EquipmentIndex) return;
                var first = Inventory.GetEquipment(source.EquipmentIndex).Clone();
                var second = Inventory.GetEquipment(target.EquipmentIndex).Clone();
                var firstDef = ItemDatabase.Get(first.Id);
                var secondDef = ItemDatabase.Get(second.Id);
                var sourceSlot = (EquipmentSlot)(source.EquipmentIndex + 1);
                var targetSlot = (EquipmentSlot)(target.EquipmentIndex + 1);
                bool firstFitsTarget = first.IsEmpty || (firstDef.category == ItemCategory.Armor && firstDef.equipmentSlot == targetSlot);
                bool secondFitsSource = second.IsEmpty || (secondDef.category == ItemCategory.Armor && secondDef.equipmentSlot == sourceSlot);
                if (!firstFitsTarget || !secondFitsSource)
                {
                    OnStatus("Предмет не подходит в этот слот экипировки");
                    return;
                }
                Inventory.SetEquipment(source.EquipmentIndex, second);
                Inventory.SetEquipment(target.EquipmentIndex, first);
                return;
            }
            if (source.Equipment)
            {
                var equipment = Inventory.GetEquipment(source.EquipmentIndex).Clone();
                var old = Inventory.GetSlot(target.SlotIndex).Clone();
                var required = (EquipmentSlot)(source.EquipmentIndex + 1);
                var oldDef = ItemDatabase.Get(old.Id);
                if (!old.IsEmpty && (oldDef.category != ItemCategory.Armor || oldDef.equipmentSlot != required))
                {
                    OnStatus("В слоте экипировки должен быть предмет того же типа");
                    return;
                }
                Inventory.SetEquipment(source.EquipmentIndex, old);
                Inventory.SetSlot(target.SlotIndex, equipment);
                return;
            }
            if (target.Equipment)
            {
                if (!Inventory.Equip(source.SlotIndex, target.EquipmentIndex)) OnStatus("Предмет не подходит в этот слот экипировки");
                return;
            }
            Inventory.MoveOrMerge(source.SlotIndex, target.SlotIndex);
        }

        public void DropHoveredSlot()
        {
            DropSlot(FindSlotAt(Input.mousePosition));
        }

        public void DropSlot(InventorySlotView slot)
        {
            if (slot == null || slot.Equipment || slot.IsCraftingGrid || Inventory == null) return;
            var stack = slot.Stack;
            if (stack == null || stack.IsEmpty) return;
            var drops = FindAnyObjectByType<DropManager>();
            if (drops == null) { OnStatus("Менеджер дропов недоступен"); return; }
            var removed = Inventory.Take(slot.SlotIndex);
            if (removed == null) return;
            Vector3 position = Player != null ? Player.transform.position + Vector3.up * 1.4f : transform.position;
            Vector3 velocity = Player != null && Player.ActiveCamera != null
                ? Player.ActiveCamera.transform.forward * 2f + Vector3.up * 1.5f : Vector3.up * 2f;
            drops.Spawn(removed, position, velocity);
            var audio = FindAnyObjectByType<GameAudio>();
            if (audio != null) audio.Play("pickup", 0.35f, 0.8f);
        }
    }
}
