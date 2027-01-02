using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace LestingCraft
{
    public class InventorySlotView : MonoBehaviour,
        IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerEnterHandler, IPointerExitHandler
    {
        public GameplayUIManager UI;
        public int SlotIndex;
        public bool Equipment;
        public int EquipmentIndex;
        public Image Background;
        public Image Icon;
        public Sprite EmptyIcon;
        public Color EmptyIconColor = new Color(0.65f, 0.75f, 0.82f, 0.38f);
        public TMP_Text CountLabel;
        public TMP_Text DurabilityLabel;
        public CraftingGrid CraftingGrid;
        public int CraftingIndex = -1;

        public bool IsCraftingGrid => CraftingGrid != null && CraftingIndex >= 0 && CraftingIndex < LestingCraft.CraftingGrid.SlotCount;
        public bool IsHotbar => !Equipment && !IsCraftingGrid && SlotIndex >= 0 && SlotIndex < Inventory.HotbarSize;
        public ItemStack Stack => IsCraftingGrid
            ? CraftingGrid.GetSlot(CraftingIndex)
            : Equipment ? UI.Inventory.GetEquipment(EquipmentIndex) : UI.Inventory.GetSlot(SlotIndex);

        public void Refresh()
        {
            if (UI == null || UI.Inventory == null || Background == null) return;
            var stack = Stack;
            bool empty = stack == null || stack.IsEmpty;
            bool selected = IsHotbar && UI.Inventory.SelectedIndex == SlotIndex;
            Background.color = selected ? new Color(0.34f, 0.55f, 0.42f, 0.98f) : UIFactory.SlotColor;
            if (Icon != null)
            {
                if (empty && EmptyIcon != null)
                {
                    Icon.enabled = true;
                    Icon.sprite = EmptyIcon;
                    Icon.color = EmptyIconColor;
                }
                else
                {
                    Icon.enabled = !empty;
                    Icon.color = Color.white;
                    if (!empty) Icon.sprite = UI.Icons.Get(stack.Id);
                }
            }
            if (CountLabel != null) CountLabel.text = !empty && stack.Count > 1 ? stack.Count.ToString() : "";
            if (DurabilityLabel != null)
            {
                var def = empty ? ItemDatabase.Get(ItemId.None) : ItemDatabase.Get(stack.Id);
                DurabilityLabel.text = !empty && def.maxDurability > 0 ? stack.Durability + "/" + def.maxDurability : "";
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (IsCraftingGrid)
            {
                if (eventData.button == PointerEventData.InputButton.Right) UI.SplitCraftingGridSlot(this);
                else if (eventData.button == PointerEventData.InputButton.Left) UI.ClickCraftingGridSlot(this);
                return;
            }
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                UI.SplitSlot(this);
                return;
            }
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (Input.GetKey(KeyCode.LeftShift)) UI.QuickMoveSlot(this);
            else UI.ClickSlot(this);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) UI.BeginDrag(this);
        }
        public void OnDrag(PointerEventData eventData) => UI.DragTo(eventData.position);
        public void OnEndDrag(PointerEventData eventData) => UI.EndDrag(this, eventData.position);
        public void OnPointerEnter(PointerEventData eventData) => UI.ShowTooltip(this);
        public void OnPointerExit(PointerEventData eventData) => UI.HideTooltip();
    }
}
