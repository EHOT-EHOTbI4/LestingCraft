using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace LestingCraft
{
    public enum CraftingStation : byte { None, Workbench, Furnace }

    [Serializable]
    public struct CraftingIngredient
    {
        public ItemId Id;
        public int Count;
        public CraftingIngredient(ItemId id, int count) { Id = id; Count = count; }
    }

    [Serializable]
    public sealed class CraftingRecipe
    {
        public string Id;
        public string Name;
        public string Category;
        public ItemId Result;
        public int ResultCount;
        public CraftingStation Station;
        public CraftingIngredient[] Ingredients;
    }

    [NoAutoStaticsCleanup]
    public static class RecipeDatabase
    {
        public static readonly CraftingRecipe[] Recipes = Build();

        static ItemId B(BlockType block) => (ItemId)(ItemDatabase.BlockItemBase + (byte)block);
        static CraftingIngredient I(ItemId id, int count) => new CraftingIngredient(id, count);
        static CraftingRecipe R(string id, string name, string category, ItemId result, int count, params CraftingIngredient[] ingredients)
        {
            return new CraftingRecipe { Id = id, Name = name, Category = category, Result = result, ResultCount = count, Station = CraftingStation.None, Ingredients = ingredients };
        }

        static CraftingRecipe S(string id, string name, string category, ItemId result, int count,
            CraftingStation station, params CraftingIngredient[] ingredients)
        {
            return new CraftingRecipe { Id = id, Name = name, Category = category, Result = result, ResultCount = count, Station = station, Ingredients = ingredients };
        }

        static CraftingRecipe[] Build()
        {
            var list = new List<CraftingRecipe>();
            list.Add(R("planks_oak", "Доски из дуба", "Строительство", B(BlockType.Planks), 4, I(B(BlockType.OakWood), 1)));
            list.Add(R("planks_pine", "Доски из хвойного дерева", "Строительство", B(BlockType.Planks), 4, I(B(BlockType.PineWood), 1)));
            list.Add(R("planks_birch", "Доски из берёзы", "Строительство", B(BlockType.Planks), 4, I(B(BlockType.BirchWood), 1)));
            list.Add(R("planks_acacia", "Доски из акации", "Строительство", B(BlockType.Planks), 4, I(B(BlockType.AcaciaWood), 1)));
            list.Add(R("planks_jungle", "Доски из тропического дерева", "Строительство", B(BlockType.Planks), 4, I(B(BlockType.JungleWood), 1)));
            list.Add(R("sticks", "Палки", "Инструменты", ItemId.Stick, 4, I(B(BlockType.Planks), 1)));
            list.Add(R("cloth", "Ткань", "Броня", ItemId.Cloth, 1, I(ItemId.Fiber, 3)));
            list.Add(R("wood_pickaxe", "Деревянная кирка", "Инструменты", ItemId.WoodenPickaxe, 1, I(B(BlockType.Planks), 3), I(ItemId.Stick, 2)));
            list.Add(R("wood_axe", "Деревянный топор", "Инструменты", ItemId.WoodenAxe, 1, I(B(BlockType.Planks), 3), I(ItemId.Stick, 2)));
            list.Add(R("wood_shovel", "Деревянная лопата", "Инструменты", ItemId.WoodenShovel, 1, I(B(BlockType.Planks), 1), I(ItemId.Stick, 2)));
            list.Add(R("stone_pickaxe", "Каменная кирка", "Инструменты", ItemId.StonePickaxe, 1, I(B(BlockType.Stone), 3), I(ItemId.Stick, 2)));
            list.Add(R("stone_axe", "Каменный топор", "Инструменты", ItemId.StoneAxe, 1, I(B(BlockType.Stone), 3), I(ItemId.Stick, 2)));
            list.Add(R("stone_shovel", "Каменная лопата", "Инструменты", ItemId.StoneShovel, 1, I(B(BlockType.Stone), 1), I(ItemId.Stick, 2)));
            list.Add(R("stone_sword", "Каменный меч", "Инструменты", ItemId.StoneSword, 1, I(B(BlockType.Stone), 2), I(ItemId.Stick, 1)));
            list.Add(R("woven_cap", "Плетёный головной убор", "Броня", ItemId.WovenCap, 1, I(ItemId.Cloth, 2), I(ItemId.Fiber, 2)));
            list.Add(R("woven_tunic", "Плетёная куртка", "Броня", ItemId.WovenTunic, 1, I(ItemId.Cloth, 4), I(ItemId.Fiber, 3)));
            list.Add(R("woven_pants", "Плетёные штаны", "Броня", ItemId.WovenPants, 1, I(ItemId.Cloth, 3), I(ItemId.Fiber, 3)));
            list.Add(R("woven_boots", "Плетёные ботинки", "Броня", ItemId.WovenBoots, 1, I(ItemId.Cloth, 2), I(ItemId.Fiber, 2)));
            list.Add(R("workbench", "Верстак", "Строительство", B(BlockType.Workbench), 1, I(B(BlockType.Planks), 4), I(B(BlockType.Cobblestone), 2)));
            list.Add(R("furnace", "Печь", "Строительство", B(BlockType.Furnace), 1, I(B(BlockType.Cobblestone), 8), I(B(BlockType.Planks), 2)));
            list.Add(R("torches", "Факелы", "Строительство", B(BlockType.Torch), 4, I(ItemId.Stick, 1), I(B(BlockType.Planks), 1)));
            list.Add(R("wood_hoe", "Деревянная мотыга", "Инструменты", ItemId.WoodenHoe, 1, I(B(BlockType.Planks), 1), I(ItemId.Stick, 2)));
            list.Add(R("stone_hoe", "Каменная мотыга", "Инструменты", ItemId.StoneHoe, 1, I(B(BlockType.Stone), 1), I(ItemId.Stick, 2)));
            list.Add(S("steel_ingot", "Стальной слиток", "Инструменты", ItemId.SteelIngot, 1,
                CraftingStation.Workbench, I(ItemId.IronIngot, 2), I(ItemId.CopperIngot, 1)));

            ItemId[] advancedTools =
            {
                ItemId.CopperPickaxe, ItemId.CopperAxe, ItemId.CopperShovel, ItemId.CopperHoe,
                ItemId.IronPickaxe, ItemId.IronAxe, ItemId.IronShovel, ItemId.IronHoe,
                ItemId.SteelPickaxe, ItemId.SteelAxe, ItemId.SteelShovel, ItemId.SteelHoe,
                ItemId.GoldPickaxe, ItemId.GoldAxe, ItemId.GoldShovel, ItemId.GoldHoe,
                ItemId.DiamondPickaxe, ItemId.DiamondAxe, ItemId.DiamondShovel, ItemId.DiamondHoe
            };
            ItemId[] materials = { ItemId.CopperIngot, ItemId.IronIngot, ItemId.SteelIngot, ItemId.GoldIngot, ItemId.Diamond };
            string[] materialNames = { "Медный", "Железный", "Стальной", "Золотой", "Алмазный" };
            string[] toolNames = { "кирка", "топор", "лопата", "мотыга" };
            for (int i = 0; i < advancedTools.Length; i++)
            {
                int material = i / 4;
                int kind = i % 4;
                int materialCount = kind < 2 ? 3 : 1;
                list.Add(S("advanced_" + i, materialNames[material] + " " + toolNames[kind], "Инструменты",
                    advancedTools[i], 1, CraftingStation.Workbench, I(materials[material], materialCount), I(ItemId.Stick, 2)));
            }
            return list.ToArray();
        }
    }

    public sealed class IngredientStatus
    {
        public ItemId Id;
        public string Name;
        public int Required;
        public int Available;
        public bool Missing => Available < Required;
    }

    // Crafting is a transaction on a clone of the inventory. A recipe can only
    // consume resources when its result also fits, preventing item duplication
    // or partial consumption on a full inventory.
    public sealed class CraftingSystem
    {
        public Inventory Inventory { get; private set; }
        public CraftingStation AvailableStation { get; set; }
        public event Action Changed;

        public CraftingSystem(Inventory inventory, CraftingStation station = CraftingStation.None)
        {
            Inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            AvailableStation = station;
            Inventory.Changed += () => Changed?.Invoke();
        }

        public CraftingRecipe GetRecipe(string id)
        {
            for (int i = 0; i < RecipeDatabase.Recipes.Length; i++)
                if (RecipeDatabase.Recipes[i].Id == id) return RecipeDatabase.Recipes[i];
            return null;
        }

        public List<CraftingRecipe> Search(string query, string category = null)
        {
            var result = new List<CraftingRecipe>();
            string q = query == null ? "" : query.Trim();
            for (int i = 0; i < RecipeDatabase.Recipes.Length; i++)
            {
                var recipe = RecipeDatabase.Recipes[i];
                if (!string.IsNullOrEmpty(category) && recipe.Category != category) continue;
                string haystack = recipe.Name + " " + ItemDatabase.Get(recipe.Result).name + " " + recipe.Category;
                if (q.Length == 0 || haystack.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) result.Add(recipe);
            }
            return result;
        }

        public List<IngredientStatus> GetMissing(CraftingRecipe recipe)
        {
            var result = new List<IngredientStatus>();
            if (recipe == null) return result;
            for (int i = 0; i < recipe.Ingredients.Length; i++)
            {
                var ingredient = recipe.Ingredients[i];
                result.Add(new IngredientStatus
                {
                    Id = ingredient.Id,
                    Name = ItemDatabase.Get(ingredient.Id).name,
                    Required = ingredient.Count,
                    Available = Inventory.CountItem(ingredient.Id)
                });
            }
            return result;
        }

        public bool CanCraft(CraftingRecipe recipe, out string reason)
        {
            reason = "";
            if (recipe == null) { reason = "Рецепт не найден"; return false; }
            if (recipe.Station != CraftingStation.None && recipe.Station != AvailableStation)
            {
                reason = "Требуется станция: " + recipe.Station;
                return false;
            }
            for (int i = 0; i < recipe.Ingredients.Length; i++)
            {
                var ingredient = recipe.Ingredients[i];
                if (Inventory.CountItem(ingredient.Id) < ingredient.Count)
                {
                    reason = "Не хватает: " + ItemDatabase.Get(ingredient.Id).name;
                    return false;
                }
            }
            var temp = Inventory.Clone();
            for (int i = 0; i < recipe.Ingredients.Length; i++)
                if (!temp.Remove(recipe.Ingredients[i].Id, recipe.Ingredients[i].Count))
                {
                    reason = "Не удалось освободить ресурсы";
                    return false;
                }
            if (temp.Add(new ItemStack(recipe.Result, recipe.ResultCount)) != null)
            {
                reason = "Инвентарь переполнен";
                return false;
            }
            return true;
        }

        public bool Craft(string recipeId)
        {
            var recipe = GetRecipe(recipeId);
            if (!CanCraft(recipe, out _)) return false;
            var temp = Inventory.Clone();
            for (int i = 0; i < recipe.Ingredients.Length; i++)
                if (!temp.Remove(recipe.Ingredients[i].Id, recipe.Ingredients[i].Count)) return false;
            if (temp.Add(new ItemStack(recipe.Result, recipe.ResultCount)) != null) return false;
            Inventory.CopyFrom(temp);
            Changed?.Invoke();
            return true;
        }
    }
}
