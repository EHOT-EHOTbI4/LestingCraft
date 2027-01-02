using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LestingCraft
{
    public partial class GameplayUIManager
    {
        readonly List<InventorySlotView> _inventoryGridViews = new List<InventorySlotView>();
        CraftingGrid _inventoryGrid;
        Image _gridResultIcon;
        TMP_Text _gridResultCount;
        TMP_Text _gridStatus;
        Button _gridResultButton;

        void CreateInventoryGridSlot(Transform parent, int index, Vector2 position)
        {
            var background = _ui.Slot(parent, "CraftGrid" + index, Vector2.one * 0.5f, position, new Vector2(58f, 58f));
            var view = background.gameObject.AddComponent<InventorySlotView>();
            view.UI = this;
            view.SlotIndex = -1;
            view.CraftingGrid = _inventoryGrid;
            view.CraftingIndex = index;
            view.Background = background;
            view.Icon = _ui.Image(background.transform, "Icon", _icons.Get(ItemId.None), Vector2.one * 0.5f, Vector2.zero, new Vector2(46f, 46f), Color.white);
            view.CountLabel = _ui.Text(background.transform, "", new Vector2(1f, 0f), new Vector2(-7f, 7f), new Vector2(30f, 20f), 14, Color.white, TextAlignmentOptions.Right);
            view.DurabilityLabel = _ui.Text(background.transform, "", new Vector2(0f, 1f), new Vector2(7f, -6f), new Vector2(42f, 14f), 9, UIFactory.MutedColor, TextAlignmentOptions.Left);
            _inventoryGridViews.Add(view);
            view.Refresh();
        }

        void CreateCharacterPreview(Transform parent, Vector2 position)
        {
            // The central column reserves a separate, larger viewport. Its
            // bottom edge meets the backpack panel without overlapping it.
            var root = _ui.Panel(parent, "CharacterPreview", Vector2.one * 0.5f, position, new Vector2(270f, 370f), new Color(0.055f, 0.085f, 0.12f, 0.94f));
            _ui.Text(root.transform, "ПЕРСОНАЖ", new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(240f, 26f), 17, UIFactory.TextColor);
            // The inventory shows the actual voxel model through a dedicated
            // 3D camera and render texture, not a flat character illustration.
            var previewRect = _ui.Rect(root.transform, "VoxelCharacterPreview", Vector2.one * 0.5f,
                new Vector2(0f, -5f), new Vector2(240f, 290f));
            var previewImage = previewRect.gameObject.AddComponent<RawImage>();
            previewImage.raycastTarget = false;
            var preview = previewRect.gameObject.AddComponent<InventoryVoxelPreview>();
            preview.Initialize(previewImage, Inventory);
            _ui.Text(root.transform, "ЛКМ · поворот", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(240f, 18f), 12, UIFactory.MutedColor);
        }

        void RefreshInventoryGrid()
        {
            if (_inventoryGrid == null) return;
            for (int i = 0; i < _inventoryGridViews.Count; i++)
                if (_inventoryGridViews[i] != null) _inventoryGridViews[i].Refresh();
            if (_gridResultIcon == null) return;
            var result = _inventoryGrid.GetResult();
            bool hasResult = result != null && !result.IsEmpty;
            _gridResultIcon.enabled = hasResult;
            if (hasResult) _gridResultIcon.sprite = _icons.Get(result.Id);
            if (_gridResultCount != null) _gridResultCount.text = hasResult && result.Count > 1 ? result.Count.ToString() : "";
            string reason = "";
            bool canCraft = hasResult && _inventoryGrid.CanCraft(out reason);
            if (!hasResult) reason = "Перетащите предметы в сетку";
            if (_gridResultButton != null) _gridResultButton.interactable = canCraft;
            if (_gridStatus != null) _gridStatus.text = hasResult ? (canCraft ? "Рецепт готов" : reason) : reason;
        }

        public void ClickCraftingGridSlot(InventorySlotView slot)
        {
            if (slot == null || !_inventoryGrid.MoveToInventory(slot.CraftingIndex))
                OnStatus("Нет места в инвентаре");
            RefreshSlots();
        }

        public void SplitCraftingGridSlot(InventorySlotView slot)
        {
            if (slot == null || !_inventoryGrid.MoveHalfToInventory(slot.CraftingIndex))
                OnStatus("Нельзя разделить этот предмет");
            RefreshSlots();
        }

        public void CraftInventoryGrid()
        {
            if (_inventoryGrid == null) return;
            if (_inventoryGrid.Craft())
            {
                var audio = FindAnyObjectByType<GameAudio>();
                if (audio != null) audio.Play("craft", 0.55f);
                OnStatus("Предмет создан");
            }
            else
            {
                _inventoryGrid.CanCraft(out string reason);
                OnStatus(reason);
            }
            RefreshSlots();
        }

        void ReturnInventoryGrid()
        {
            if (_inventoryGrid == null || ! _inventoryGrid.HasItems() || Inventory == null) return;
            var stacks = _inventoryGrid.Drain();
            var drops = FindAnyObjectByType<DropManager>();
            for (int i = 0; i < stacks.Count; i++)
            {
                var remainder = Inventory.Add(stacks[i]);
                if (remainder == null) continue;
                if (drops != null)
                {
                    Vector3 position = Player != null ? Player.transform.position + Vector3.up * 1.2f : transform.position;
                    drops.Spawn(remainder, position, Vector3.up * 1.5f);
                }
                else _inventoryGrid.Restore(remainder);
            }
            RefreshInventoryGrid();
        }

        void DropCraftingOnSlot(InventorySlotView source, InventorySlotView target)
        {
            if (source == null || target == null || _inventoryGrid == null) return;
            bool sourceGrid = source.IsCraftingGrid;
            bool targetGrid = target.IsCraftingGrid;
            bool success = false;
            if (sourceGrid && targetGrid) success = _inventoryGrid.Swap(source.CraftingIndex, target.CraftingIndex);
            else if (sourceGrid && !target.Equipment) success = _inventoryGrid.MoveToInventory(source.CraftingIndex, target.SlotIndex);
            else if (!sourceGrid && targetGrid && !source.Equipment) success = _inventoryGrid.MoveFromInventory(source.SlotIndex, target.CraftingIndex);
            else OnStatus("Предмет не подходит в этот слот");
            if (!success && sourceGrid && targetGrid) OnStatus("Не удалось перенести предмет");
            RefreshSlots();
        }
    }
}
