using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace LestingCraft
{
    public struct FurnaceRecipe
    {
        public ItemId Input;
        public ItemId Output;
        public float Seconds;
    }

    [NoAutoStaticsCleanup]
    public static class FurnaceRecipes
    {
        public static readonly FurnaceRecipe[] Recipes = Build();

        static FurnaceRecipe[] Build()
        {
            var result = new List<FurnaceRecipe>();
            for (int i = 0; i < OreDatabase.Defs.Length; i++)
            {
                var ore = OreDatabase.Defs[i];
                result.Add(new FurnaceRecipe
                {
                    Input = ItemDatabase.GetBlockItem((byte)ore.block),
                    Output = ore.smelted,
                    Seconds = ore.smeltTime
                });
            }
            return result.ToArray();
        }

        public static FurnaceRecipe? Get(ItemId input)
        {
            for (int i = 0; i < Recipes.Length; i++) if (Recipes[i].Input == input) return Recipes[i];
            return null;
        }

        public static float GetFuelValue(ItemId id)
        {
            if (ItemDatabase.TryGetBlock(id, out byte block))
            {
                switch ((BlockType)block)
                {
                    case BlockType.OakWood:
                    case BlockType.PineWood:
                    case BlockType.BirchWood:
                    case BlockType.AcaciaWood:
                    case BlockType.JungleWood:
                    case BlockType.Bamboo: return 10f;
                    case BlockType.Planks: return 7f;
                    case BlockType.Torch: return 3f;
                }
            }
            if (id == ItemId.Stick) return 4f;
            if (id == ItemId.Fiber || id == ItemId.Cloth) return 2f;
            return 0f;
        }
    }

    [Serializable]
    public class FurnaceState
    {
        public ItemStack Input = new ItemStack();
        public ItemStack Fuel = new ItemStack();
        public ItemStack Output = new ItemStack();
        public float Progress;
        public float BurnRemaining;
        public float BurnDuration;

        public bool IsBurning => BurnRemaining > 0f;
        public float FuelFraction => BurnDuration <= 0f ? 0f : Math.Max(0f, Math.Min(1f, BurnRemaining / BurnDuration));
        public float ProgressFraction
        {
            get
            {
                var recipe = FurnaceRecipes.Get(Input != null ? Input.Id : ItemId.None);
                return recipe.HasValue && recipe.Value.Seconds > 0f ? Math.Max(0f, Math.Min(1f, Progress / recipe.Value.Seconds)) : 0f;
            }
        }

        public FurnaceState Clone()
        {
            return new FurnaceState
            {
                Input = Input != null ? Input.Clone() : new ItemStack(),
                Fuel = Fuel != null ? Fuel.Clone() : new ItemStack(),
                Output = Output != null ? Output.Clone() : new ItemStack(),
                Progress = Progress,
                BurnRemaining = BurnRemaining,
                BurnDuration = BurnDuration
            };
        }

        bool CanAcceptOutput(ItemId id)
        {
            if (Output == null || Output.IsEmpty) return true;
            if (Output.Id != id) return false;
            return Output.Count < ItemDatabase.Get(id).maxStack;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            if (Input == null) Input = new ItemStack();
            if (Fuel == null) Fuel = new ItemStack();
            if (Output == null) Output = new ItemStack();
            var recipe = FurnaceRecipes.Get(Input.IsEmpty ? ItemId.None : Input.Id);
            if (!recipe.HasValue) Progress = 0f;
            if (BurnRemaining > 0f) BurnRemaining = Math.Max(0f, BurnRemaining - deltaTime);

            if (!recipe.HasValue || !CanAcceptOutput(recipe.Value.Output))
            {
                Progress = 0f;
                return;
            }
            if (BurnRemaining <= 0f)
            {
                float fuelValue = FurnaceRecipes.GetFuelValue(Fuel.Id);
                if (fuelValue <= 0f || Fuel.IsEmpty) { Progress = 0f; return; }
                Fuel.Count--;
                if (Fuel.Count <= 0) Fuel.Clear();
                BurnRemaining = fuelValue;
                BurnDuration = fuelValue;
            }

            Progress += deltaTime;
            if (Progress < recipe.Value.Seconds) return;
            Progress = 0f;
            if (Output.IsEmpty) Output = new ItemStack(recipe.Value.Output, 1);
            else Output.Count++;
            Input.Count--;
            if (Input.Count <= 0) Input.Clear();
        }
    }
}
