using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LestingCraft
{
    public partial class GameplayUIManager
    {
        RectTransform _craftingPanel, _recipeContent;
        TMP_InputField _recipeSearch;
        TMP_Text _recipeTitle, _recipeDescription, _recipeIngredients, _recipeResult;
        Button _craftButton;
        string _recipeQuery = "";
        string _recipeCategory = "";
        string _selectedRecipeId;
        readonly Image[] _craftGridIcons = new Image[9];
        readonly TMP_Text[] _craftGridCounts = new TMP_Text[9];
        Image _craftResultIcon;
        TMP_Text _craftResultCount;

        void BuildCraftingPanel()
        {
            _craftingRoot = _ui.FullRoot(CanvasRoot, "CraftingPanel").gameObject;
            var dim = _ui.Image(_craftingRoot.transform, "Dim", _ui.WhiteSprite, Vector2.one * 0.5f, Vector2.zero, new Vector2(10f, 10f), new Color(0f, 0f, 0f, 0.34f));
            var dimRect = (RectTransform)dim.transform;
            dimRect.anchorMin = Vector2.zero; dimRect.anchorMax = Vector2.one; dimRect.offsetMin = Vector2.zero; dimRect.offsetMax = Vector2.zero;
            dim.raycastTarget = true;
            var panel = _ui.Panel(_craftingRoot.transform, "CraftingWindow", Vector2.one * 0.5f, Vector2.zero, new Vector2(1080f, 680f));
            _craftingPanel = panel.rectTransform;
            _ui.Text(_craftingPanel, "КРАФТ", new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(400f, 42f), 28, UIFactory.TextColor);
            _ui.Button(_craftingPanel, "X", new Vector2(1f, 1f), new Vector2(-32f, -32f), new Vector2(42f, 42f), new Color(0.35f, 0.20f, 0.24f), ClosePanels);
            _recipeSearch = _ui.Input(_craftingPanel, "", new Vector2(0.5f, 0.5f), new Vector2(-265f, 250f), new Vector2(500f, 44f), 64, "Поиск предмета или рецепта");
            _recipeSearch.onValueChanged.AddListener(OnRecipeSearchChanged);
            _ui.Button(_craftingPanel, "ВСЕ", new Vector2(0.5f, 0.5f), new Vector2(-450f, 190f), new Vector2(120f, 38f), new Color(0.25f, 0.38f, 0.32f), () => SetRecipeCategory(""));
            _ui.Button(_craftingPanel, "ИНСТРУМЕНТЫ", new Vector2(0.5f, 0.5f), new Vector2(-315f, 190f), new Vector2(160f, 38f), new Color(0.25f, 0.32f, 0.42f), () => SetRecipeCategory("Инструменты"));
            _ui.Button(_craftingPanel, "СТРОИТЕЛЬСТВО", new Vector2(0.5f, 0.5f), new Vector2(-150f, 190f), new Vector2(170f, 38f), new Color(0.32f, 0.38f, 0.25f), () => SetRecipeCategory("Строительство"));
            _ui.Button(_craftingPanel, "БРОНЯ", new Vector2(0.5f, 0.5f), new Vector2(20f, 190f), new Vector2(120f, 38f), new Color(0.38f, 0.30f, 0.25f), () => SetRecipeCategory("Броня"));
            _ui.Scroll(_craftingPanel, "RecipeList", Vector2.one * 0.5f, new Vector2(-265f, -35f), new Vector2(500f, 390f), out _recipeContent);
            var details = _ui.Panel(_craftingPanel, "RecipeDetails", Vector2.one * 0.5f, new Vector2(285f, -25f), new Vector2(450f, 500f), new Color(0.055f, 0.08f, 0.12f, 0.78f));
            _ui.Text(details.transform, "СЕТКА РЕЦЕПТА", Vector2.one * 0.5f, new Vector2(-120f, 118f), new Vector2(180f, 18f), 12, UIFactory.MutedColor);
            _ui.Text(details.transform, "РЕЗУЛЬТАТ", Vector2.one * 0.5f, new Vector2(130f, 118f), new Vector2(120f, 18f), 12, UIFactory.MutedColor);
            for (int i = 0; i < 9; i++)
            {
                int column = i % 3;
                int row = i / 3;
                var cell = _ui.Image(details.transform, "RecipeGrid" + i, _ui.WhiteSprite, Vector2.one * 0.5f,
                    new Vector2(-120f + (column - 1) * 48f, 79f - row * 48f), new Vector2(42f, 42f), UIFactory.SlotColor);
                _craftGridIcons[i] = _ui.Image(cell.transform, "Ingredient", _icons.Get(ItemId.None), Vector2.one * 0.5f,
                    Vector2.zero, new Vector2(34f, 34f), Color.white);
                _craftGridCounts[i] = _ui.Text(cell.transform, "", new Vector2(1f, 0f), new Vector2(-3f, 3f),
                    new Vector2(24f, 16f), 11, Color.white, TextAlignmentOptions.Right);
            }
            var resultCell = _ui.Image(details.transform, "RecipeResultCell", _ui.WhiteSprite, Vector2.one * 0.5f,
                new Vector2(130f, 72f), new Vector2(56f, 56f), UIFactory.SlotColor);
            _craftResultIcon = _ui.Image(resultCell.transform, "Result", _icons.Get(ItemId.None), Vector2.one * 0.5f,
                Vector2.zero, new Vector2(46f, 46f), Color.white);
            _craftResultCount = _ui.Text(resultCell.transform, "", new Vector2(1f, 0f), new Vector2(-5f, 5f),
                new Vector2(34f, 20f), 13, Color.white, TextAlignmentOptions.Right);
            _recipeTitle = _ui.Text(details.transform, "Выберите рецепт", Vector2.one * 0.5f, new Vector2(0f, 205f), new Vector2(400f, 42f), 23, UIFactory.TextColor);
            _recipeDescription = _ui.Text(details.transform, "", Vector2.one * 0.5f, new Vector2(0f, 155f), new Vector2(400f, 50f), 15, UIFactory.MutedColor);
            _recipeIngredients = _ui.Text(details.transform, "", Vector2.one * 0.5f, new Vector2(0f, -75f), new Vector2(400f, 70f), 14, UIFactory.TextColor, TextAlignmentOptions.Left);
            _recipeResult = _ui.Text(details.transform, "", Vector2.one * 0.5f, new Vector2(0f, -140f), new Vector2(400f, 40f), 14, UIFactory.AccentColor);
            _craftButton = _ui.Button(details.transform, "СОЗДАТЬ", Vector2.one * 0.5f, new Vector2(0f, -195f), new Vector2(230f, 48f), new Color(0.20f, 0.48f, 0.32f), CraftSelected);
            _craftButton.interactable = false;
            _ui.Text(_craftingPanel, "Рецепты расходуют ресурсы только после успешного создания результата.",
                new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(900f, 24f), 13, UIFactory.MutedColor);
            _craftingRoot.SetActive(false);
        }

        void OnRecipeSearchChanged(string value)
        {
            _recipeQuery = value ?? "";
            RefreshRecipeList();
        }

        void SetRecipeCategory(string category)
        {
            _recipeCategory = category ?? "";
            RefreshRecipeList();
        }

        public void RefreshRecipeList()
        {
            if (_recipeContent == null || Game == null || Game.Crafting == null) return;
            for (int i = _recipeContent.childCount - 1; i >= 0; i--) Destroy(_recipeContent.GetChild(i).gameObject);
            var recipes = Game.Crafting.Search(_recipeQuery, _recipeCategory);
            if (recipes.Count == 0)
            {
                _selectedRecipeId = null;
                RefreshRecipeDetails();
                _ui.Text(_recipeContent, "Ничего не найдено", Vector2.one * 0.5f, Vector2.zero, new Vector2(420f, 42f), 16, UIFactory.MutedColor);
                return;
            }
            bool selectionVisible = false;
            for (int i = 0; i < recipes.Count; i++) if (recipes[i].Id == _selectedRecipeId) selectionVisible = true;
            if (!selectionVisible) _selectedRecipeId = recipes[0].Id;
            for (int i = 0; i < recipes.Count; i++)
            {
                var recipe = recipes[i];
                string currentId = recipe.Id;
                bool can = Game.Crafting.CanCraft(recipe, out _);
                string label = recipe.Name + "  →  " + ItemDatabase.Get(recipe.Result).name + " ×" + recipe.ResultCount + (can ? "  ✓" : "");
                _ui.Button(_recipeContent, label, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(450f, 44f),
                    can ? new Color(0.20f, 0.38f, 0.28f) : new Color(0.20f, 0.23f, 0.29f), () => SelectRecipe(currentId));
            }
            if (string.IsNullOrEmpty(_selectedRecipeId) && recipes.Count > 0) _selectedRecipeId = recipes[0].Id;
            RefreshRecipeDetails();
        }

        void SelectRecipe(string id)
        {
            _selectedRecipeId = id;
            RefreshRecipeDetails();
        }

        void RefreshRecipeDetails()
        {
            if (Game == null || Game.Crafting == null || _recipeTitle == null) return;
            var recipe = Game.Crafting.GetRecipe(_selectedRecipeId);
            if (recipe == null)
            {
                RefreshCraftingGrid(null);
                _recipeTitle.text = "Выберите рецепт";
                _recipeDescription.text = ""; _recipeIngredients.text = ""; _recipeResult.text = "";
                if (_craftButton != null) _craftButton.interactable = false;
                return;
            }
            RefreshCraftingGrid(recipe);
            _recipeTitle.text = ItemDatabase.Get(recipe.Result).name + " ×" + recipe.ResultCount;
            _recipeDescription.text = recipe.Name + "\nКатегория: " + recipe.Category;
            var missing = Game.Crafting.GetMissing(recipe);
            string ingredientText = "";
            for (int i = 0; i < missing.Count; i++)
            {
                var item = missing[i];
                ingredientText += (item.Missing ? "! " : "✓ ") + item.Name + ": " + item.Available + "/" + item.Required + "\n";
            }
            _recipeIngredients.text = ingredientText;
            bool can = Game.Crafting.CanCraft(recipe, out string reason);
            _recipeResult.text = can ? "Ресурсы и место в инвентаре готовы." : reason;
            if (_craftButton != null) _craftButton.interactable = can;
        }

        void RefreshCraftingGrid(CraftingRecipe recipe)
        {
            if (_craftGridIcons[0] == null || _icons == null) return;
            for (int i = 0; i < _craftGridIcons.Length; i++)
            {
                bool hasIngredient = recipe != null && i < recipe.Ingredients.Length;
                ItemId id = hasIngredient ? recipe.Ingredients[i].Id : ItemId.None;
                int count = hasIngredient ? recipe.Ingredients[i].Count : 0;
                _craftGridIcons[i].enabled = hasIngredient;
                if (hasIngredient) _craftGridIcons[i].sprite = _icons.Get(id);
                _craftGridCounts[i].text = hasIngredient ? count.ToString() : "";
                bool available = hasIngredient && Inventory != null && Inventory.CountItem(id) >= count;
                _craftGridCounts[i].color = !hasIngredient ? UIFactory.MutedColor :
                    available ? UIFactory.AccentColor : new Color(1f, 0.42f, 0.32f, 1f);
            }
            bool hasResult = recipe != null;
            _craftResultIcon.enabled = hasResult;
            if (hasResult)
            {
                _craftResultIcon.sprite = _icons.Get(recipe.Result);
                _craftResultCount.text = recipe.ResultCount.ToString();
            }
            else _craftResultCount.text = "";
        }

        void CraftSelected()
        {
            if (Game == null || Game.Crafting == null || string.IsNullOrEmpty(_selectedRecipeId)) return;
            var recipe = Game.Crafting.GetRecipe(_selectedRecipeId);
            if (Game.Crafting.Craft(_selectedRecipeId))
            {
                var audio = FindAnyObjectByType<GameAudio>();
                if (audio != null) audio.Play("craft", 0.55f);
                OnStatus("Создано: " + ItemDatabase.Get(recipe.Result).name);
                RefreshRecipeList();
            }
            else
            {
                Game.Crafting.CanCraft(recipe, out string reason);
                OnStatus(reason);
            }
            RefreshRecipeDetails();
        }
    }
}
