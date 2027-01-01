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
            var dim = _ui.Image(_inventoryRoot.transform, "Dim", _ui.WhiteSprite, Vector2.one * 0.5f, Vector2.zero, new Vector2(10f, 10f), new Color(0f, 0f, 0f, 0.34f));
            var dimRect = (RectTransform)dim.transform;
            dimRect.anchorMin = Vector2.zero; dimRect.anchorMax = Vector2.one; dimRect.offsetMin = Vector2.zero; dimRect.offsetMax = Vector2.zero;
            dim.raycastTarget = true;
            var panel = _ui.Panel(_inventoryRoot.transform, "InventoryWindow", Vector2.one * 0.5f, Vector2.zero, new Vector2(1040f, 680f));
            _inventoryPanel = panel.rectTransform;
            _ui.Text(_inventoryPanel, "ИНВЕНТАРЬ", new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(400f, 42f), 28, UIFactory.TextColor);
            _ui.Button(_inventoryPanel, "X", new Vector2(1f, 1f), new Vector2(-32f, -32f), new Vector2(42f, 42f), new Color(0.35f, 0.20f, 0.24f), ClosePanels);
            _ui.Text(_inventoryPanel, "ОСНОВНОЙ ИНВЕНТАРЬ", new Vector2(0.5f, 0.5f), new Vector2(-190f, 220f), new Vector2(500f, 24f), 14, UIFactory.MutedColor);
            for (int i = 9; i < Inventory.SlotCount; i++)
            {
                int n = i - 9;
                int column = n % 9;
                int row = n / 9;
                CreateSlot(_inventoryPanel, i, false, 0, Vector2.one * 0.5f, new Vector2(-190f + (column - 4) * 60f, 155f - row * 62f));
            }
            _ui.Text(_inventoryPanel, "ХОТБАР", new Vector2(0.5f, 0.5f), new Vector2(-190f, -170f), new Vector2(300f, 24f), 14, UIFactory.MutedColor);
            for (int i = 0; i < Inventory.HotbarSize; i++)
                CreateSlot(_inventoryPanel, i, false, 0, Vector2.one * 0.5f, new Vector2(-190f + (i - 4) * 60f, -225f));

            _ui.Text(_inventoryPanel, "ЭКИПИРОВКА", new Vector2(0.5f, 0.5f), new Vector2(350f, 220f), new Vector2(250f, 24f), 14, UIFactory.MutedColor);
            string[] names = { "Голова", "Туловище", "Ноги", "Стопы" };
            for (int i = 0; i < Inventory.EquipmentCount; i++)
            {
                CreateSlot(_inventoryPanel, 0, true, i, Vector2.one * 0.5f, new Vector2(350f, 155f - i * 70f));
                _ui.Text(_inventoryPanel, names[i], new Vector2(0.5f, 0.5f), new Vector2(440f, 155f - i * 70f), new Vector2(120f, 24f), 14, UIFactory.TextColor);
            }
            _ui.Button(_inventoryPanel, "КРАФТ (C)", new Vector2(0.5f, 0.5f), new Vector2(350f, -135f), new Vector2(230f, 44f), new Color(0.20f, 0.42f, 0.30f), OpenCrafting);
            _ui.Button(_inventoryPanel, "НИКНЕЙМ (N)", new Vector2(0.5f, 0.5f), new Vector2(350f, -190f), new Vector2(230f, 44f), new Color(0.25f, 0.32f, 0.46f), OpenNickname);
            _ui.Button(_inventoryPanel, "СОХРАНИТЬ (F5)", new Vector2(0.5f, 0.5f), new Vector2(350f, -245f), new Vector2(230f, 44f), new Color(0.20f, 0.38f, 0.42f), () => Game.SaveGame());
            _ui.Button(_inventoryPanel, "ЗАГРУЗИТЬ (F9)", new Vector2(0.5f, 0.5f), new Vector2(350f, -300f), new Vector2(230f, 44f), new Color(0.32f, 0.28f, 0.42f), () => Game.LoadGame());
            _ui.Text(_inventoryPanel, "ЛКМ — быстрое перемещение / выбор  ·  ПКМ — разделить стопку\nПеретаскивание — точная постановка, обмен и объединение  ·  Q — выбросить",
                new Vector2(0.5f, 0f), new Vector2(-190f, 28f), new Vector2(570f, 48f), 13, UIFactory.MutedColor);
            _inventoryRoot.SetActive(false);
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
            if (slot == null || slot.Equipment || Inventory == null) return;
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
