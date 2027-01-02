using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace LestingCraft
{
    public partial class GameplayUIManager : MonoBehaviour
    {
        public RectTransform CanvasRoot;
        public GameManager Game;
        public PlayerController Player;
        public BlockInteraction Interaction;

        public Inventory Inventory => Game != null ? Game.Inventory : null;
        public ItemIconFactory Icons => _icons;
        PlayerSurvival Survival => Player != null ? Player.GetComponent<PlayerSurvival>() : null;

        UIFactory _ui;
        ItemIconFactory _icons;
        bool _built;

        GameObject _hudRoot, _inventoryRoot, _craftingRoot, _chatRoot, _nicknameRoot, _deathRoot;
        Image[] _hearts, _hungerIcons, _saturationIcons, _armorIcons;
        TMP_Text _selectedLabel, _statusText;
        Image _damageOverlay;
        float _statusTimer, _damageFlash;

        readonly List<InventorySlotView> _slotViews = new List<InventorySlotView>();
        InventorySlotView _dragSource;
        Image _dragIcon;
        GameObject _tooltip;
        TMP_Text _tooltipText;

        void Start() => EnsureInitialized();

        public void EnsureInitialized()
        {
            if (_built) return;
            if (CanvasRoot == null || Game == null) return;
            _ui = new UIFactory();
            _icons = new ItemIconFactory();
            BuildHUD();
            BuildInventoryPanel();
            BuildCraftingPanel();
            BuildFurnacePanel();
            BuildChatPanel();
            BuildNicknamePanel();
            BuildDeathPanel();
            BuildTooltipAndDrag();
            if (Interaction != null) Interaction.StatusMessage += OnStatus;
            if (Game.Chat != null) Game.Chat.MessageReceived += OnChatMessage;
            if (Inventory != null) Inventory.Changed += RefreshSlots;
            if (Survival != null) Survival.Stats.Damaged += OnDamaged;
            _built = true;
            RefreshSlots();
            RefreshHud();
        }

        void OnDestroy()
        {
            if (Interaction != null) Interaction.StatusMessage -= OnStatus;
            if (Game != null && Game.Chat != null) Game.Chat.MessageReceived -= OnChatMessage;
            if (Inventory != null) Inventory.Changed -= RefreshSlots;
            if (Survival != null) Survival.Stats.Damaged -= OnDamaged;
            if (_ui != null) _ui.Dispose();
            if (_icons != null) _icons.Dispose();
        }

        void Update()
        {
            if (!_built || Game == null) return;
            if (Game.State != GameManager.GameState.Playing)
            {
                HideAllPanels();
                if (_hudRoot != null) _hudRoot.SetActive(false);
                return;
            }
            SyncHudVisibility();
            if (Survival != null && Survival.Stats.IsDead) ShowDeath();
            HandleInput();
            RefreshHud();
            if (_furnaceRoot != null && _furnaceRoot.activeSelf) RefreshFurnace();
            if (_statusTimer > 0f)
            {
                _statusTimer -= Time.unscaledDeltaTime;
                if (_statusTimer <= 0f && _statusText != null) _statusText.text = "";
            }
            if (_damageFlash > 0f) _damageFlash -= Time.unscaledDeltaTime;
            if (_damageOverlay != null)
            {
                float alpha = _damageFlash > 0f ? _damageFlash * 0.35f : 0f;
                if (Survival != null && Survival.Stats.IsDead) alpha = 0.28f;
                _damageOverlay.color = new Color(0.65f, 0.03f, 0.05f, alpha);
            }
            if (_tooltip != null && _tooltip.activeSelf) PositionTooltip();
            if (_dragSource != null && _dragIcon != null) _dragIcon.transform.position = Input.mousePosition;
        }

        void SyncHudVisibility()
        {
            if (_hudRoot == null || Game == null) return;
            if (Game.State != GameManager.GameState.Playing)
            {
                _hudRoot.SetActive(false);
                return;
            }
            // Chat is the only gameplay panel that keeps the HUD visible.
            // Synchronize here as well as in Update so a modal never leaves a
            // one-frame strip of hearts, armor or hotbar around its edges.
            bool chatVisible = _chatRoot != null && _chatRoot.activeSelf;
            _hudRoot.SetActive(!Game.UIOpen || chatVisible);
        }

        void HandleInput()
        {
            if (_deathRoot != null && _deathRoot.activeSelf) return;
            if (IsTyping())
            {
                if (Input.GetKeyDown(KeyCode.Escape) ||
                    (_chatRoot != null && _chatRoot.activeSelf && Input.GetKeyDown(KeyCode.T)) ||
                    (_nicknameRoot != null && _nicknameRoot.activeSelf && Input.GetKeyDown(KeyCode.N))) ClosePanels();
                return;
            }
            if (Game.UIOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) ClosePanels();
                else if (_inventoryRoot != null && _inventoryRoot.activeSelf && Input.GetKeyDown(KeyCode.E)) ClosePanels();
                else if (_craftingRoot != null && _craftingRoot.activeSelf && Input.GetKeyDown(KeyCode.C)) ClosePanels();
                else if (_chatRoot != null && _chatRoot.activeSelf && Input.GetKeyDown(KeyCode.T)) ClosePanels();
                else if (_nicknameRoot != null && _nicknameRoot.activeSelf && Input.GetKeyDown(KeyCode.N)) ClosePanels();
                else if (Input.GetKeyDown(KeyCode.Q)) DropHoveredSlot();
                return;
            }
            if (Input.GetKeyDown(KeyCode.E)) OpenInventory();
            else if (Input.GetKeyDown(KeyCode.C)) OpenCrafting();
            else if (Input.GetKeyDown(KeyCode.T)) OpenChat();
            else if (Input.GetKeyDown(KeyCode.N)) OpenNickname();
            else if (Input.GetKeyDown(KeyCode.F5)) Game.SaveGame();
            else if (Input.GetKeyDown(KeyCode.F9)) Game.LoadGame();
            if (Inventory != null)
                for (int i = 0; i < Inventory.HotbarSize; i++)
                    if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) Inventory.SelectedIndex = i;
        }

        static bool IsTyping()
        {
            if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null) return false;
            var input = EventSystem.current.currentSelectedGameObject.GetComponentInParent<TMP_InputField>();
            return input != null && input.isActiveAndEnabled;
        }

        void OpenPanel(GameObject panel)
        {
            if (panel == null || Game == null) return;
            HideAllPanels();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            panel.SetActive(true);
            var voxelPreview = panel.GetComponentInChildren<InventoryVoxelPreview>(true);
            if (voxelPreview != null) voxelPreview.RenderNow();
            Game.SetUIOpen(true);
            SyncHudVisibility();
            Canvas.ForceUpdateCanvases();
            var audio = FindAnyObjectByType<GameAudio>();
            if (audio != null) audio.PlayUI("open");
        }

        public void ClosePanels()
        {
            HideAllPanels();
            SyncHudVisibility();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (Game != null && Game.State == GameManager.GameState.Playing && (Player == null || !Player.Dead))
            {
                Game.SuppressPauseForFrame();
                Game.SetUIOpen(false);
            }
            SyncHudVisibility();
            Canvas.ForceUpdateCanvases();
            var audio = FindAnyObjectByType<GameAudio>();
            if (audio != null) audio.PlayUI("close");
        }

        void HideAllPanels()
        {
            if (Game != null && Game.Crafting != null) Game.Crafting.AvailableStation = CraftingStation.None;
            // Items in the inventory's crafting grid belong to the player too.
            // Return them before changing panels; overflow is dropped, never
            // silently deleted when the inventory is full.
            ReturnInventoryGrid();
            if (_inventoryRoot != null) _inventoryRoot.SetActive(false);
            if (_craftingRoot != null) _craftingRoot.SetActive(false);
            if (_furnaceRoot != null) _furnaceRoot.SetActive(false);
            if (_chatRoot != null) _chatRoot.SetActive(false);
            if (_nicknameRoot != null) _nicknameRoot.SetActive(false);
            if (_deathRoot != null) _deathRoot.SetActive(false);
            _dragSource = null;
            if (_dragIcon != null) _dragIcon.gameObject.SetActive(false);
            HideTooltip();
        }

        public void OpenInventory()
        {
            RefreshSlots();
            OpenPanel(_inventoryRoot);
        }
        public void OpenCrafting()
        {
            OpenPanel(_craftingRoot);
            if (Game != null && Game.Crafting != null) Game.Crafting.AvailableStation = CraftingStation.None;
            RefreshRecipeList();
        }
        public void OpenWorkbench()
        {
            OpenPanel(_craftingRoot);
            if (Game != null && Game.Crafting != null) Game.Crafting.AvailableStation = CraftingStation.Workbench;
            RefreshRecipeList();
        }
        public void OpenChat()
        {
            OpenPanel(_chatRoot);
            RefreshChatHistory();
            StartCoroutine(FocusInput(_chatInput));
        }
        public void OpenNickname()
        {
            if (_nicknameInput != null && Player != null)
            {
                var profile = Player.GetComponent<PlayerProfile>();
                if (profile != null) _nicknameInput.text = profile.Nickname;
            }
            OpenPanel(_nicknameRoot);
            StartCoroutine(FocusInput(_nicknameInput));
        }

        System.Collections.IEnumerator FocusInput(TMP_InputField input)
        {
            yield return null;
            if (input != null && input.isActiveAndEnabled)
            {
                input.Select();
                input.ActivateInputField();
            }
        }

        void ShowDeath()
        {
            if (_deathRoot == null || _deathRoot.activeSelf) return;
            HideAllPanels();
            _deathRoot.SetActive(true);
            if (Game != null) Game.SetUIOpen(true);
            if (Player != null) Player.ReleaseCursor();
        }

        public void RespawnPlayer()
        {
            if (Survival != null) Survival.Respawn();
            ClosePanels();
            if (Game != null) Game.SetUIOpen(false);
        }

        void BuildHUD()
        {
            _hudRoot = _ui.FullRoot(CanvasRoot, "GameplayHUD").gameObject;
            var hotbar = _ui.Panel(_hudRoot.transform, "Hotbar", new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(570f, 70f), new Color(0.025f, 0.045f, 0.070f, 0.68f));
            for (int i = 0; i < Inventory.HotbarSize; i++)
                CreateSlot(hotbar.transform, i, false, 0, new Vector2(0.5f, 0.5f), new Vector2((i - 4) * 60f, 0f));

            // The survival HUD is intentionally icon-only. Control hints live
            // in the settings screen instead of covering the world.
            _selectedLabel = _ui.Text(_hudRoot.transform, "", new Vector2(0.5f, 0f), new Vector2(0f, 160f), new Vector2(440f, 28f), 17, UIFactory.TextColor);
            _selectedLabel.gameObject.SetActive(false);
            _ui.Image(_hudRoot.transform, "HealthBacking", _ui.WhiteSprite, new Vector2(0f, 0f), new Vector2(164f, 108f), new Vector2(310f, 42f), new Color(0.018f, 0.032f, 0.050f, 0.48f));
            _ui.Image(_hudRoot.transform, "HungerBacking", _ui.WhiteSprite, new Vector2(1f, 0f), new Vector2(-164f, 108f), new Vector2(310f, 68f), new Color(0.018f, 0.032f, 0.050f, 0.48f));
            _hearts = new Image[10];
            _hungerIcons = new Image[10];
            _saturationIcons = new Image[10];
            for (int i = 0; i < 10; i++)
            {
                _hearts[i] = _ui.Image(_hudRoot.transform, "Heart" + i, _icons.GetHeart(2), new Vector2(0f, 0f), new Vector2(34f + i * 29f, 108f), new Vector2(25f, 25f), Color.white);
                _hungerIcons[i] = _ui.Image(_hudRoot.transform, "Hunger" + i, _icons.GetHunger(2), new Vector2(1f, 0f), new Vector2(-34f - i * 29f, 93f), new Vector2(25f, 25f), Color.white);
                _saturationIcons[i] = _ui.Image(_hudRoot.transform, "Saturation" + i, _icons.GetSaturation(), new Vector2(1f, 0f), new Vector2(-34f - i * 29f, 124f), new Vector2(14f, 14f), Color.white);
            }
            _ui.Image(_hudRoot.transform, "ArmorBacking", _ui.WhiteSprite, new Vector2(0f, 0f), new Vector2(68f, 67f), new Vector2(146f, 34f), new Color(0.018f, 0.032f, 0.050f, 0.42f));
            _armorIcons = new Image[Inventory.EquipmentCount];
            for (int i = 0; i < _armorIcons.Length; i++)
                _armorIcons[i] = _ui.Image(_hudRoot.transform, "ArmorIcon" + i, _icons.GetArmorSlot(i), new Vector2(0f, 0f), new Vector2(20f + i * 32f, 67f), new Vector2(27f, 27f), Color.white);
            _statusText = _ui.Text(_hudRoot.transform, "", new Vector2(0.5f, 0.5f), new Vector2(0f, 155f), new Vector2(560f, 30f), 16, UIFactory.AccentColor);
            _damageOverlay = _ui.Image(_hudRoot.transform, "DamageFlash", null, Vector2.one * 0.5f, Vector2.zero, new Vector2(10f, 10f), new Color(0.65f, 0.03f, 0.05f, 0f));
            var damageRect = (RectTransform)_damageOverlay.transform;
            damageRect.anchorMin = Vector2.zero; damageRect.anchorMax = Vector2.one; damageRect.offsetMin = Vector2.zero; damageRect.offsetMax = Vector2.zero;
            var crosshair = _icons.GetCrosshair();
            _ui.Image(_hudRoot.transform, "Crosshair", crosshair != null ? crosshair : _ui.WhiteSprite, Vector2.one * 0.5f, Vector2.zero,
                crosshair != null ? new Vector2(18f, 18f) : new Vector2(4f, 4f), new Color(1f, 1f, 1f, 0.75f));
        }

        InventorySlotView CreateSlot(Transform parent, int index, bool equipment, int equipmentIndex, Vector2 anchor, Vector2 position)
        {
            var background = _ui.Slot(parent, (equipment ? "Equipment" : "Slot") + index, anchor, position, new Vector2(56f, 56f));
            var view = background.gameObject.AddComponent<InventorySlotView>();
            view.UI = this; view.SlotIndex = index; view.Equipment = equipment; view.EquipmentIndex = equipmentIndex; view.Background = background;
            view.Icon = _ui.Image(background.transform, "Icon", _icons.Get(ItemId.None), Vector2.one * 0.5f, Vector2.zero, new Vector2(44f, 44f), Color.white);
            view.CountLabel = _ui.Text(background.transform, "", new Vector2(1f, 0f), new Vector2(-7f, 7f), new Vector2(30f, 20f), 14, Color.white, TextAlignmentOptions.Right);
            view.DurabilityLabel = _ui.Text(background.transform, "", new Vector2(0f, 1f), new Vector2(7f, -6f), new Vector2(42f, 14f), 9, UIFactory.MutedColor, TextAlignmentOptions.Left);
            _slotViews.Add(view);
            view.Refresh();
            return view;
        }

        public void RefreshSlots()
        {
            for (int i = 0; i < _slotViews.Count; i++) if (_slotViews[i] != null) _slotViews[i].Refresh();
            for (int i = 0; i < _inventoryGridViews.Count; i++) if (_inventoryGridViews[i] != null) _inventoryGridViews[i].Refresh();
            RefreshInventoryGrid();
            if (_craftingRoot != null && _craftingRoot.activeSelf) RefreshRecipeDetails();
        }

        void RefreshHud()
        {
            if (Inventory == null || Survival == null) return;
            bool critical = Survival.Stats.CriticalHunger;
            for (int i = 0; i < 10; i++)
            {
                float health = Survival.Stats.Health - i * 2f;
                float hunger = Survival.Stats.Hunger - i * 2f;
                if (_hearts[i] != null) _hearts[i].sprite = _icons.GetHeart(health >= 2f ? 2 : health >= 1f ? 1 : 0);
                if (_hungerIcons[i] != null)
                {
                    _hungerIcons[i].sprite = _icons.GetHunger(hunger >= 2f ? 2 : hunger >= 1f ? 1 : 0);
                    _hungerIcons[i].color = critical ? new Color(1f, 0.48f, 0.38f, 1f) : Color.white;
                }
            }
            float saturation = Survival.Stats.Saturation;
            for (int i = 0; i < _saturationIcons.Length; i++)
            {
                float amount = saturation - i * 2f;
                _saturationIcons[i].color = amount >= 2f ? Color.white :
                    amount >= 1f ? new Color(1f, 1f, 1f, 0.55f) : new Color(0.40f, 0.46f, 0.52f, 0.55f);
            }

            // The selected item is already visible in the hotbar. Keeping its
            // old caption hidden avoids another line of text above the HUD.
            if (_selectedLabel != null) _selectedLabel.text = "";
            var equipment = Inventory.GetEquipmentSnapshot();
            for (int i = 0; i < _armorIcons.Length; i++)
            {
                bool equipped = i < equipment.Length && equipment[i] != null && !equipment[i].IsEmpty;
                _armorIcons[i].color = equipped ? Color.white : new Color(0.65f, 0.72f, 0.78f, 0.42f);
            }
        }

        void BuildTooltipAndDrag()
        {
            _tooltip = _ui.Panel(CanvasRoot, "ItemTooltip", Vector2.one * 0.5f, Vector2.zero, new Vector2(360f, 150f), new Color(0.035f, 0.05f, 0.08f, 0.86f)).gameObject;
            _tooltip.GetComponent<Image>().raycastTarget = false;
            _tooltipText = _ui.Text(_tooltip.transform, "", Vector2.one * 0.5f, Vector2.zero, new Vector2(330f, 125f), 15, UIFactory.TextColor, TextAlignmentOptions.Left);
            _tooltip.SetActive(false);
            _dragIcon = _ui.Image(CanvasRoot, "DragIcon", _icons.Get(ItemId.Stick), Vector2.one * 0.5f, Vector2.zero, new Vector2(48f, 48f), Color.white).gameObject.GetComponent<Image>();
            _dragIcon.raycastTarget = false;
            _dragIcon.gameObject.SetActive(false);
        }

        public void ShowTooltip(InventorySlotView slot)
        {
            if (slot == null || slot.Stack == null || slot.Stack.IsEmpty) { HideTooltip(); return; }
            var stack = slot.Stack;
            var def = ItemDatabase.Get(stack.Id);
            string durability = def.maxDurability > 0 ? "\nПрочность: " + stack.Durability + "/" + def.maxDurability : "";
            _tooltipText.text = def.name + "\n" + def.category + "  ·  Стопка: " + stack.Count + "/" + def.maxStack + durability + "\n" + def.description;
            _tooltip.SetActive(true);
            PositionTooltip();
        }

        public void HideTooltip() { if (_tooltip != null) _tooltip.SetActive(false); }
        void PositionTooltip()
        {
            if (_tooltip == null) return;
            Vector3 position = Input.mousePosition + new Vector3(18f, -18f, 0f);
            position.x = Mathf.Clamp(position.x, 190f, Screen.width - 190f);
            position.y = Mathf.Clamp(position.y, 85f, Screen.height - 85f);
            _tooltip.transform.position = position;
        }

        public void BeginDrag(InventorySlotView slot)
        {
            if (slot == null || slot.Stack == null || slot.Stack.IsEmpty) return;
            _dragSource = slot;
            _dragIcon.sprite = _icons.Get(slot.Stack.Id);
            _dragIcon.gameObject.SetActive(true);
            DragTo(Input.mousePosition);
        }

        public void DragTo(Vector2 screenPosition)
        {
            if (_dragIcon != null) _dragIcon.transform.position = screenPosition;
        }

        public InventorySlotView FindSlotAt(Vector2 screenPosition)
        {
            bool modalOpen = (_inventoryRoot != null && _inventoryRoot.activeSelf) ||
                (_craftingRoot != null && _craftingRoot.activeSelf) ||
                (_furnaceRoot != null && _furnaceRoot.activeSelf) ||
                (_chatRoot != null && _chatRoot.activeSelf) ||
                (_nicknameRoot != null && _nicknameRoot.activeSelf) ||
                (_deathRoot != null && _deathRoot.activeSelf);
            for (int i = 0; i < _slotViews.Count; i++)
            {
                var view = _slotViews[i];
                if (view == null || !view.gameObject.activeInHierarchy) continue;
                if (modalOpen && _hudRoot != null && view.transform.IsChildOf(_hudRoot.transform)) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)view.transform, screenPosition, null)) return view;
            }
            for (int i = 0; i < _inventoryGridViews.Count; i++)
            {
                var view = _inventoryGridViews[i];
                if (view != null && view.gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint((RectTransform)view.transform, screenPosition, null)) return view;
            }
            return null;
        }

        void OnStatus(string message)
        {
            if (_statusText == null) return;
            _statusText.text = message;
            _statusTimer = 3f;
        }

        void OnDamaged(DamageSource source, float amount) { _damageFlash = 0.4f; }
        void OnChatMessage(ChatMessage message) { RefreshChatHistory(); }

        public string RuntimeStateDiagnostic()
        {
            var buttonTexture = Resources.Load<Texture2D>("UI/Buttons/button_background");
            var heartTexture = Resources.Load<Texture2D>("UI/Icons/heart_full");
            string assetAudit = ",assets=button:" +
                (buttonTexture != null ? buttonTexture.width + "x" + buttonTexture.height : "null") +
                ",heart:" + (heartTexture != null ? heartTexture.width + "x" + heartTexture.height : "null");
            string voxelAudit = "";
            if (_inventoryRoot != null && _inventoryRoot.activeInHierarchy && _inventoryPanel != null)
            {
                var preview = _inventoryPanel.GetComponentInChildren<InventoryVoxelPreview>(true);
                if (preview != null) voxelAudit = ",voxelAudit=" + preview.RenderAudit();
            }
            return "frame=" + Time.frameCount +
                ",state=" + (Game != null ? Game.State.ToString() : "null") +
                ",uiOpen=" + (Game != null && Game.UIOpen) +
                ",hud=" + (_hudRoot != null && _hudRoot.activeInHierarchy) +
                ",inventory=" + (_inventoryRoot != null && _inventoryRoot.activeInHierarchy) +
                ",crafting=" + (_craftingRoot != null && _craftingRoot.activeInHierarchy) +
                ",chat=" + (_chatRoot != null && _chatRoot.activeInHierarchy) +
                ",built=" + _built + assetAudit + voxelAudit;
        }

        // Runs in the standalone screenshot runner before that runner hides the
        // HUD. It verifies real UI construction and state transitions, rather
        // than treating a world-only screenshot as proof of the survival UI.
        public List<string> RuntimeSmokeTest()
        {
            var errors = new List<string>();
            if (!_built)
            {
                errors.Add("Gameplay UI was not built (canvas=" + (CanvasRoot != null) +
                    ", game=" + (Game != null) + ", active=" + gameObject.activeInHierarchy + ")");
                return errors;
            }
            if (Game == null || Inventory == null)
            {
                errors.Add("Game or inventory reference is missing");
                return errors;
            }
            int expectedSlots = Inventory.SlotCount + Inventory.HotbarSize + Inventory.EquipmentCount;
            if (_slotViews.Count != expectedSlots) errors.Add("Unexpected slot view count: " + _slotViews.Count);
            if (_inventoryGridViews.Count != CraftingGrid.SlotCount) errors.Add("Inventory 2x2 crafting grid is incomplete");
            if (_inventoryPanel != null)
            {
                string[] removedButtons = { "Button_НИКНЕЙМ", "Button_СОХРАНИТЬ", "Button_ЗАГРУЗИТЬ" };
                for (int i = 0; i < removedButtons.Length; i++)
                    if (_inventoryPanel.Find(removedButtons[i]) != null) errors.Add("Removed inventory button is still present: " + removedButtons[i]);
                var previewTransform = _inventoryPanel.Find("CharacterPreview/VoxelCharacterPreview");
                var previewImage = previewTransform != null ? previewTransform.GetComponent<RawImage>() : null;
                var voxelPreview = previewTransform != null ? previewTransform.GetComponent<InventoryVoxelPreview>() : null;
                if (previewImage == null || voxelPreview == null || !voxelPreview.IsBuilt || voxelPreview.PreviewTexture == null)
                    errors.Add("Voxel inventory player preview is missing");
            }
            if (_hearts == null || _hearts.Length != 10 || _hungerIcons == null || _hungerIcons.Length != 10 ||
                _saturationIcons == null || _saturationIcons.Length != 10)
                errors.Add("Survival status icon rows are incomplete");
            if (_armorIcons == null || _armorIcons.Length != Inventory.EquipmentCount)
                errors.Add("Armor equipment icons are incomplete");
            if (_hudRoot == null || _inventoryRoot == null || _craftingRoot == null ||
                _furnaceRoot == null || _chatRoot == null || _nicknameRoot == null || _deathRoot == null) errors.Add("A gameplay panel is missing");
            if (_chatInput == null || _nicknameInput == null || _chatScroll == null) errors.Add("Chat or nickname input is missing");
            if (_ui == null || !_ui.HasFont) errors.Add("UI font is missing (" + UIFactory.FontDiagnostic + ")");
            if (_selectedLabel != null && !UIFactory.IsFontUsable(_selectedLabel.font))
                errors.Add("HUD text font is missing or invalid");
            if (_recipeTitle != null && !UIFactory.IsFontUsable(_recipeTitle.font))
                errors.Add("Crafting text font is missing or invalid");
            if (_chatInput != null && _chatInput.textComponent != null && !UIFactory.IsFontUsable(_chatInput.textComponent.font))
                errors.Add("Chat input font is missing or invalid");
            for (int i = 0; i < _craftGridIcons.Length; i++)
                if (_craftGridIcons[i] == null || _craftGridCounts[i] == null) errors.Add("Crafting grid is incomplete");
            if (_craftResultIcon == null || _craftResultCount == null) errors.Add("Crafting result is missing");

            OpenInventory();
            if (!Game.UIOpen || _inventoryRoot == null || !_inventoryRoot.activeSelf) errors.Add("Inventory did not open");
            ClosePanels();
            if (Game.UIOpen) errors.Add("Inventory did not close");
            OpenCrafting();
            if (!Game.UIOpen || _craftingRoot == null || !_craftingRoot.activeSelf) errors.Add("Crafting did not open");
            ClosePanels();
            if (Game.UIOpen) errors.Add("Crafting did not close");
            OpenWorkbench();
            if (Game.Crafting.AvailableStation != CraftingStation.Workbench) errors.Add("Workbench station context was not activated");
            ClosePanels();
            OpenFurnace(Vector3Int.zero);
            if (!Game.UIOpen || _furnaceRoot == null || !_furnaceRoot.activeSelf) errors.Add("Furnace did not open");
            ClosePanels();
            if (Game.UIOpen) errors.Add("Furnace did not close");
            RefreshSlots();
            return errors;
        }
    }
}
