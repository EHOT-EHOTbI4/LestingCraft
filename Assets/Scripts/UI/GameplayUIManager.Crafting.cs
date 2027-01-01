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

        void BuildCraftingPanel()
        {
            _craftingRoot = _ui.FullRoot(CanvasRoot, "CraftingPanel").gameObject;
            var dim = _ui.Image(_craftingRoot.transform, "Dim", _ui.WhiteSprite, Vector2.one * 0.5f, Vector2.zero, new Vector2(10f, 10f), new Color(0f, 0f, 0f, 0.62f));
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
            var details = _ui.Panel(_craftingPanel, "RecipeDetails", Vector2.one * 0.5f, new Vector2(285f, -25f), new Vector2(450f, 500f), new Color(0.08f, 0.10f, 0.15f, 0.96f));
            _recipeTitle = _ui.Text(details.transform, "Выберите рецепт", Vector2.one * 0.5f, new Vector2(0f, 205f), new Vector2(400f, 42f), 23, UIFactory.TextColor);
            _recipeDescription = _ui.Text(details.transform, "", Vector2.one * 0.5f, new Vector2(0f, 155f), new Vector2(400f, 50f), 15, UIFactory.MutedColor);
            _recipeIngredients = _ui.Text(details.transform, "", Vector2.one * 0.5f, new Vector2(0f, 35f), new Vector2(400f, 190f), 16, UIFactory.TextColor, TextAlignmentOptions.Left);
            _recipeResult = _ui.Text(details.transform, "", Vector2.one * 0.5f, new Vector2(0f, -105f), new Vector2(400f, 70f), 15, UIFactory.AccentColor);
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
                _ui.Text(_recipeContent, "Ничего не найдено", Vector2.one * 0.5f, Vector2.zero, new Vector2(420f, 42f), 16, UIFactory.MutedColor);
                return;
            }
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
                _recipeTitle.text = "Выберите рецепт";
                _recipeDescription.text = ""; _recipeIngredients.text = ""; _recipeResult.text = "";
                if (_craftButton != null) _craftButton.interactable = false;
                return;
            }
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
