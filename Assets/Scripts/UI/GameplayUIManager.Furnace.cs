using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LestingCraft
{
    public partial class GameplayUIManager
    {
        GameObject _furnaceRoot;
        Vector3Int _furnacePosition;
        FurnaceManager _furnaceManager;
        Image _furnaceInputIcon, _furnaceFuelIcon, _furnaceOutputIcon;
        TMP_Text _furnaceInputCount, _furnaceFuelCount, _furnaceOutputCount;
        TMP_Text _furnaceProgressLabel, _furnaceFuelLabel, _furnaceStatus;
        Image _furnaceProgressFill, _furnaceFuelFill;
        Button _furnaceOutputButton;

        void BuildFurnacePanel()
        {
            _furnaceRoot = _ui.FullRoot(CanvasRoot, "FurnacePanel").gameObject;
            var dim = _ui.Image(_furnaceRoot.transform, "Dim", null, Vector2.one * 0.5f, Vector2.zero, new Vector2(10f, 10f), new Color(0f, 0f, 0f, 0.34f));
            var dimRect = (RectTransform)dim.transform;
            dimRect.anchorMin = Vector2.zero; dimRect.anchorMax = Vector2.one; dimRect.offsetMin = Vector2.zero; dimRect.offsetMax = Vector2.zero;
            dim.raycastTarget = true;
            var panel = _ui.Panel(_furnaceRoot.transform, "FurnaceWindow", Vector2.one * 0.5f, Vector2.zero, new Vector2(650f, 500f), new Color(0.045f, 0.065f, 0.09f, 0.96f));
            _ui.Text(panel.transform, "ПЕЧЬ", new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(300f, 40f), 27, UIFactory.TextColor);
            _ui.Button(panel.transform, "X", new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(40f, 40f), new Color(0.35f, 0.20f, 0.24f), ClosePanels);

            CreateFurnaceSlot(panel.transform, "Input", -190f, "РУДА", out _furnaceInputIcon, out _furnaceInputCount);
            CreateFurnaceSlot(panel.transform, "Fuel", 0f, "ТОПЛИВО", out _furnaceFuelIcon, out _furnaceFuelCount);
            CreateFurnaceSlot(panel.transform, "Output", 190f, "РЕЗУЛЬТАТ", out _furnaceOutputIcon, out _furnaceOutputCount);
            _ui.Button(panel.transform, "ЗАГРУЗИТЬ РУДУ", new Vector2(0.5f, 0.5f), new Vector2(-190f, -35f), new Vector2(170f, 42f), new Color(0.25f, 0.38f, 0.30f), () => FurnaceInsert(false));
            _ui.Button(panel.transform, "ЗАГРУЗИТЬ ТОПЛИВО", new Vector2(0.5f, 0.5f), new Vector2(0f, -35f), new Vector2(170f, 42f), new Color(0.38f, 0.32f, 0.22f), () => FurnaceInsert(true));
            _furnaceOutputButton = _ui.Button(panel.transform, "ЗАБРАТЬ", new Vector2(0.5f, 0.5f), new Vector2(190f, -35f), new Vector2(170f, 42f), new Color(0.25f, 0.34f, 0.42f), FurnaceTakeOutput);

            _ui.Text(panel.transform, "ПРОГРЕСС ПЛАВКИ", new Vector2(0.5f, 0.5f), new Vector2(0f, -105f), new Vector2(400f, 24f), 14, UIFactory.MutedColor);
            var progressBack = _ui.Panel(panel.transform, "ProgressBack", Vector2.one * 0.5f, new Vector2(0f, -140f), new Vector2(440f, 22f), new Color(0.10f, 0.12f, 0.15f, 0.95f));
            _furnaceProgressFill = CreateFurnaceBar(progressBack.transform, new Color(0.36f, 0.72f, 0.48f));
            _furnaceProgressLabel = _ui.Text(panel.transform, "0%", new Vector2(0.5f, 0.5f), new Vector2(0f, -140f), new Vector2(440f, 22f), 13, UIFactory.TextColor);
            _ui.Text(panel.transform, "ОСТАТОК ТОПЛИВА", new Vector2(0.5f, 0.5f), new Vector2(0f, -185f), new Vector2(400f, 24f), 14, UIFactory.MutedColor);
            var fuelBack = _ui.Panel(panel.transform, "FuelBack", Vector2.one * 0.5f, new Vector2(0f, -220f), new Vector2(440f, 22f), new Color(0.10f, 0.12f, 0.15f, 0.95f));
            _furnaceFuelFill = CreateFurnaceBar(fuelBack.transform, new Color(0.95f, 0.52f, 0.16f));
            _furnaceFuelLabel = _ui.Text(panel.transform, "0%", new Vector2(0.5f, 0.5f), new Vector2(0f, -220f), new Vector2(440f, 22f), 13, UIFactory.TextColor);
            _furnaceStatus = _ui.Text(panel.transform, "Выберите предмет в хотбаре и нажмите кнопку загрузки.", new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(590f, 48f), 14, UIFactory.MutedColor);
            _furnaceRoot.SetActive(false);
        }

        void CreateFurnaceSlot(Transform parent, string name, float x, string caption,
            out Image icon, out TMP_Text count)
        {
            _ui.Text(parent, caption, new Vector2(0.5f, 0.5f), new Vector2(x, 145f), new Vector2(170f, 26f), 16, UIFactory.TextColor);
            var cell = _ui.Slot(parent, name + "Slot", new Vector2(0.5f, 0.5f), new Vector2(x, 75f), new Vector2(82f, 82f));
            icon = _ui.Image(cell.transform, "Icon", _icons.Get(ItemId.None), Vector2.one * 0.5f, Vector2.zero, new Vector2(64f, 64f), Color.white);
            count = _ui.Text(cell.transform, "", new Vector2(1f, 0f), new Vector2(-8f, 8f), new Vector2(36f, 22f), 15, Color.white, TextAlignmentOptions.Right);
        }

        Image CreateFurnaceBar(Transform parent, Color color)
        {
            var fill = _ui.Image(parent, "Fill", _ui.WhiteSprite, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(436f, 18f), color);
            var rect = (RectTransform)fill.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            return fill;
        }

        public void OpenFurnace(Vector3Int position)
        {
            _furnacePosition = position;
            _furnaceManager = FindAnyObjectByType<FurnaceManager>();
            OpenPanel(_furnaceRoot);
            RefreshFurnace();
        }

        public void FurnaceInsert(bool fuel)
        {
            if (_furnaceManager == null) _furnaceManager = FindAnyObjectByType<FurnaceManager>();
            bool success = _furnaceManager != null && _furnaceManager.InsertFromSelected(_furnacePosition, fuel);
            if (_furnaceStatus != null) _furnaceStatus.text = success ? "Предмет загружен" : "Выбранный предмет не подходит для этого слота";
            RefreshFurnace();
        }

        public void FurnaceTakeOutput()
        {
            if (_furnaceManager == null) _furnaceManager = FindAnyObjectByType<FurnaceManager>();
            bool success = _furnaceManager != null && _furnaceManager.TakeOutput(_furnacePosition);
            if (_furnaceStatus != null) _furnaceStatus.text = success ? "Результат перемещён в инвентарь" : "Результат пуст или инвентарь переполнен";
            RefreshFurnace();
        }

        void RefreshFurnace()
        {
            if (_furnaceRoot == null || !_furnaceRoot.activeSelf) return;
            if (_furnaceManager == null) _furnaceManager = FindAnyObjectByType<FurnaceManager>();
            if (_furnaceManager == null) return;
            var state = _furnaceManager.GetState(_furnacePosition);
            SetFurnaceSlot(state.Input, _furnaceInputIcon, _furnaceInputCount);
            SetFurnaceSlot(state.Fuel, _furnaceFuelIcon, _furnaceFuelCount);
            SetFurnaceSlot(state.Output, _furnaceOutputIcon, _furnaceOutputCount);
            float progress = state.ProgressFraction;
            float fuel = state.FuelFraction;
            SetFurnaceBar(_furnaceProgressFill, progress);
            SetFurnaceBar(_furnaceFuelFill, fuel);
            if (_furnaceProgressLabel != null) _furnaceProgressLabel.text = Mathf.RoundToInt(progress * 100f) + "%";
            if (_furnaceFuelLabel != null) _furnaceFuelLabel.text = Mathf.RoundToInt(fuel * 100f) + "%";
            if (_furnaceOutputButton != null) _furnaceOutputButton.interactable = state.Output != null && !state.Output.IsEmpty;
        }

        void SetFurnaceSlot(ItemStack stack, Image icon, TMP_Text count)
        {
            if (icon == null) return;
            bool empty = stack == null || stack.IsEmpty;
            icon.enabled = !empty;
            if (!empty) icon.sprite = _icons.Get(stack.Id);
            if (count != null) count.text = !empty && stack.Count > 1 ? stack.Count.ToString() : "";
        }

        static void SetFurnaceBar(Image fill, float fraction)
        {
            if (fill == null) return;
            var rect = (RectTransform)fill.transform;
            rect.sizeDelta = new Vector2(436f * Mathf.Clamp01(fraction), 18f);
        }
    }
}
