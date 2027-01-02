using System.Collections.Generic;
using UnityEngine;

namespace LestingCraft
{
    // Lightweight executable checks used by the Windows CI screenshot runner.
    // They deliberately exercise the same plain C# models as gameplay.
    public static class SurvivalLogicTests
    {
        static ItemId B(BlockType block) => (ItemId)(ItemDatabase.BlockItemBase + (byte)block);

        public static List<string> Run()
        {
            var errors = new List<string>();
            TestInventory(errors);
            TestCrafting(errors);
            TestCraftingGrid(errors);
            TestMining(errors);
            TestPhaseTwo(errors);
            TestSurvival(errors);
            TestSerialization(errors);
            TestInventorySerialization(errors);
            return errors;
        }

        static void TestInventory(List<string> errors)
        {
            var inventory = new Inventory();
            inventory.Add(ItemId.Stick, 10);
            var remainder = inventory.Add(new ItemStack(ItemId.Stick, 60));
            Check(errors, remainder == null && inventory.CountItem(ItemId.Stick) == 70,
                "stack cap should fill the next slot instead of discarding items");
            Check(errors, inventory.GetSlot(0).Count == 64 && inventory.GetSlot(1).Count == 6,
                "stack cap should produce a full stack and a remainder stack");

            var full = new Inventory();
            for (int i = 0; i < Inventory.SlotCount; i++) full.SetSlot(i, new ItemStack(ItemId.Stick, 64));
            var overflow = full.Add(new ItemStack(ItemId.Stick, 1));
            Check(errors, overflow != null && overflow.Count == 1 && full.CountItem(ItemId.Stick) == Inventory.SlotCount * 64,
                "full inventory should return the unaccepted remainder");

            var split = new Inventory();
            split.Add(B(BlockType.Planks), 10);
            Check(errors, split.Split(0, 5), "split should succeed");
            Check(errors, split.CountItem(B(BlockType.Planks)) == 10, "split must preserve total count");

            var quick = new Inventory();
            quick.Add(B(BlockType.OakWood), 4);
            Check(errors, quick.QuickMove(0), "quick move should succeed");
            Check(errors, quick.GetSlot(0).IsEmpty && quick.CountItem(B(BlockType.OakWood)) == 4, "quick move should relocate stack");

            var merge = new Inventory();
            merge.Add(ItemId.Apple, 3);
            merge.Add(ItemId.Apple, 4);
            Check(errors, merge.CountItem(ItemId.Apple) == 7 && merge.GetSlot(0).Count == 7, "identical items should merge");
        }

        static void TestCrafting(List<string> errors)
        {
            var inventory = new Inventory();
            inventory.Add(B(BlockType.Planks), 3);
            inventory.Add(ItemId.Stick, 2);
            var crafting = new CraftingSystem(inventory);
            Check(errors, crafting.Craft("wood_pickaxe"), "wooden pickaxe recipe should craft");
            Check(errors, inventory.CountItem(ItemId.WoodenPickaxe) == 1, "craft result should be added");
            Check(errors, inventory.CountItem(B(BlockType.Planks)) == 0 && inventory.CountItem(ItemId.Stick) == 0, "craft should consume ingredients");

            var full = new Inventory();
            for (int i = 0; i < Inventory.SlotCount; i++) full.SetSlot(i, new ItemStack(B(BlockType.Stone), 1));
            full.SetSlot(0, new ItemStack(B(BlockType.Planks), 5));
            full.SetSlot(1, new ItemStack(ItemId.Stick, 5));
            var fullCrafting = new CraftingSystem(full);
            Check(errors, !fullCrafting.CanCraft(fullCrafting.GetRecipe("wood_pickaxe"), out _), "full inventory should reject craft");
            Check(errors, full.CountItem(B(BlockType.Planks)) == 5 && full.CountItem(ItemId.Stick) == 5, "failed craft must not consume resources");
        }

        static void TestCraftingGrid(List<string> errors)
        {
            var inventory = new Inventory();
            inventory.Add(B(BlockType.Planks), 3);
            inventory.Add(ItemId.Stick, 2);
            var grid = new CraftingGrid(inventory);
            Check(errors, grid.MoveFromInventory(0, 0) && grid.MoveFromInventory(1, 1), "inventory items should enter the 2x2 grid");
            Check(errors, inventory.CountItem(B(BlockType.Planks)) == 0 && inventory.CountItem(ItemId.Stick) == 0, "grid transfer must remove source stacks");
            var result = grid.GetResult();
            Check(errors, result != null && result.Id == ItemId.WoodenPickaxe, "2x2 grid should recognize a recipe");
            Check(errors, grid.Craft() && inventory.CountItem(ItemId.WoodenPickaxe) == 1 && !grid.HasItems(), "grid craft should consume ingredients and deliver result");

            var transferInventory = new Inventory();
            transferInventory.Add(B(BlockType.Stone), 2);
            var transferGrid = new CraftingGrid(transferInventory);
            Check(errors, transferGrid.MoveFromInventory(0, 0) && transferInventory.CountItem(B(BlockType.Stone)) == 0, "grid source should be emptied");
            Check(errors, transferGrid.MoveToInventory(0) && transferInventory.CountItem(B(BlockType.Stone)) == 2 && !transferGrid.HasItems(), "grid return should preserve the complete stack");
        }

        static void TestMining(List<string> errors)
        {
            Check(errors, !BlockGameplay.CanMine((byte)BlockType.Stone, null, out _), "stone should require a pickaxe");
            Check(errors, BlockGameplay.CanMine((byte)BlockType.Stone, new ItemStack(ItemId.WoodenPickaxe), out _), "wooden pickaxe should mine stone");
            float wooden = BlockGameplay.GetMiningTime((byte)BlockType.Stone, new ItemStack(ItemId.WoodenPickaxe));
            float stone = BlockGameplay.GetMiningTime((byte)BlockType.Stone, new ItemStack(ItemId.StonePickaxe));
            Check(errors, stone < wooden, "stone pickaxe should be faster");
            Check(errors, !BlockGameplay.CanMine((byte)BlockType.Bedrock, new ItemStack(ItemId.StonePickaxe), out _), "bedrock should be unbreakable");
        }

        static void TestPhaseTwo(List<string> errors)
        {
            Check(errors, OreDatabase.Defs.Length == 20, "exactly twenty ore definitions are required");
            bool uniqueOres = true;
            bool veinTablesMatch = OreVeinGenerator.Count == OreDatabase.Defs.Length;
            for (int i = 0; i < OreDatabase.Defs.Length; i++)
            {
                var ore = OreDatabase.Defs[i];
                var vein = OreVeinGenerator.Get(i);
                if (vein.block != ore.block || vein.rarity != ore.rarity ||
                    vein.minDepth != ore.minDepth || vein.maxDepth != ore.maxDepth)
                    veinTablesMatch = false;
                if (ItemDatabase.GetBlockItem((byte)ore.block) == ItemId.None || !FurnaceRecipes.Get(ItemDatabase.GetBlockItem((byte)ore.block)).HasValue)
                    uniqueOres = false;
                for (int j = i + 1; j < OreDatabase.Defs.Length; j++)
                    if (ore.block == OreDatabase.Defs[j].block) uniqueOres = false;
            }
            Check(errors, uniqueOres, "every ore needs a distinct block, drop and smelting path");
            Check(errors, veinTablesMatch, "Burst vein parameters must match the ore metadata table");
            Check(errors, BlockGameplay.CanMine((byte)BlockType.IronOre, new ItemStack(ItemId.WoodenPickaxe), out _), "wood pickaxe should mine iron ore");
            Check(errors, !BlockGameplay.CanMine((byte)BlockType.NickelOre, new ItemStack(ItemId.StonePickaxe), out _), "nickel ore should require a higher-tier pickaxe");
            Check(errors, BlockGameplay.CanMine((byte)BlockType.NickelOre, new ItemStack(ItemId.IronPickaxe), out _), "iron pickaxe should mine nickel ore");

            var furnace = new FurnaceState
            {
                Input = new ItemStack(ItemDatabase.GetBlockItem((byte)BlockType.IronOre), 1),
                Fuel = new ItemStack(B(BlockType.OakWood), 1)
            };
            for (int i = 0; i < 100; i++) furnace.Tick(0.1f);
            Check(errors, furnace.Output.Id == ItemId.IronIngot && furnace.Output.Count == 1, "furnace should produce a real iron ingot");
            Check(errors, furnace.Input.IsEmpty && furnace.Fuel.IsEmpty, "smelting should consume one ore and one fuel item");

            var fullOutput = new FurnaceState
            {
                Input = new ItemStack(ItemDatabase.GetBlockItem((byte)BlockType.CopperOre), 1),
                Fuel = new ItemStack(B(BlockType.OakWood), 1),
                Output = new ItemStack(ItemId.CopperIngot, 64)
            };
            fullOutput.Tick(1f);
            Check(errors, fullOutput.Input.Count == 1 && fullOutput.Output.Count == 64, "full furnace output must not duplicate or consume ore");

            var toolInventory = new Inventory();
            toolInventory.Add(ItemId.CopperIngot, 3);
            toolInventory.Add(ItemId.Stick, 2);
            var stationCrafting = new CraftingSystem(toolInventory);
            var copperRecipe = stationCrafting.GetRecipe("advanced_0");
            Check(errors, !stationCrafting.CanCraft(copperRecipe, out _), "workbench recipe must be locked without a workbench");
            stationCrafting.AvailableStation = CraftingStation.Workbench;
            Check(errors, stationCrafting.Craft("advanced_0") && toolInventory.CountItem(ItemId.CopperPickaxe) == 1, "workbench should craft a copper tool");
        }

        static void TestSurvival(List<string> errors)
        {
            var stats = new SurvivalStats();
            stats.TakeDamage(5f);
            Check(errors, Mathf.Abs(stats.Health - 15f) < 0.001f, "damage should reduce health");
            stats.TakeDamage(100f, DamageSource.Fall, 0.5f);
            Check(errors, stats.IsDead, "lethal damage should kill");
            stats.Respawn();
            Check(errors, !stats.IsDead && stats.Health == SurvivalStats.MaxHealth, "respawn should restore health");
            stats.TakeDamage(2f);
            stats.Restore(18f, 0f, 0f);
            Check(errors, stats.ConsumeFood(ItemDatabase.Get(ItemId.Apple)), "food should be consumable when hungry");
            Check(errors, stats.Hunger > 0f, "food should restore hunger");

            var balanced = new SurvivalStats();
            balanced.Restore(10f, 20f, 0f);
            for (int i = 0; i < 400; i++) balanced.Tick(0.1f, true, false, false, false);
            Check(errors, balanced.Hunger < 20f && balanced.Hunger > 0f, "activity should consume hunger gradually");
            Check(errors, balanced.Health > 10f && balanced.Health <= SurvivalStats.MaxHealth,
                "full hunger should enable gradual regeneration after cooldown");

            var starving = new SurvivalStats();
            starving.Restore(20f, 0f, 0f);
            for (int i = 0; i < 50; i++) starving.Tick(0.1f, false, false, false, false);
            Check(errors, starving.Health < 20f && !starving.IsDead, "empty hunger should cause starvation damage");
        }

        static void TestSerialization(List<string> errors)
        {
            var original = new ItemStack(ItemId.StonePickaxe) { Durability = 77 };
            var saved = ItemSaveData.FromStack(original);
            var restored = saved.ToStack();
            Check(errors, restored.Id == original.Id && restored.Count == original.Count && restored.Durability == 77, "item save roundtrip");

            var inventory = new Inventory();
            inventory.Add(new ItemStack(ItemId.Stick, 12));
            inventory.SelectedIndex = 2;
            var data = new SaveGameData
            {
                Version = SaveSystem.SaveVersion,
                Seed = 123456,
                SavedAtUtc = "2027-01-01T00:00:00Z",
                Nickname = "Тест_Игрок",
                Player = new PlayerSaveData { X = 10f, Y = 70f, Z = -20f, Yaw = 45f, FlyMode = true },
                Inventory = InventorySaveData.FromInventory(inventory),
                Stats = new StatsSaveData { Health = 17f, Hunger = 13f, Saturation = 8f }
            };
            data.BlockEdits.Add(new BlockEditSaveData { X = 4, Y = 65, Z = -8, Block = (int)BlockType.Planks });
            data.Drops.Add(new DropSaveData { Id = (int)ItemId.Apple, Count = 3, Durability = 0, X = 1f, Y = 66f, Z = 2f });
            string json = UnityEngine.JsonUtility.ToJson(data);
            var loaded = UnityEngine.JsonUtility.FromJson<SaveGameData>(json);
            if (loaded == null)
            {
                Check(errors, false, "full save JSON should deserialize");
                return;
            }
            Check(errors, loaded.Seed == data.Seed && loaded.Nickname == data.Nickname,
                "full save JSON should preserve world and nickname");
            Check(errors, loaded.Player.Yaw == 45f && loaded.Player.FlyMode && loaded.Stats.Hunger == 13f,
                "full save JSON should preserve player and survival values");
            Check(errors, loaded.BlockEdits.Count == 1 && loaded.BlockEdits[0].Block == (int)BlockType.Planks && loaded.Drops.Count == 1,
                "full save JSON should preserve block edits and drops");
            var loadedInventory = new Inventory();
            loaded.Inventory.Restore(loadedInventory);
            Check(errors, loadedInventory.CountItem(ItemId.Stick) == 12 && loadedInventory.SelectedIndex == 2,
                "full save JSON should preserve inventory and hotbar selection");
        }

        static void TestInventorySerialization(List<string> errors)
        {
            var inventory = new Inventory();
            inventory.Add(B(BlockType.OakWood), 7);
            inventory.Add(ItemId.StonePickaxe, 1);
            inventory.SelectedIndex = 0;
            Check(errors, inventory.Equip(1, 0) == false, "non-armor should not enter equipment");
            inventory.Clear();
            inventory.Add(ItemId.WovenCap, 1);
            Check(errors, inventory.Equip(0, 0), "armor should equip");
            Check(errors, inventory.GetEquipment(0).Id == ItemId.WovenCap && inventory.GetSlot(0).IsEmpty, "equip should move armor");
            var data = InventorySaveData.FromInventory(inventory);
            var restored = new Inventory();
            data.Restore(restored);
            Check(errors, restored.GetEquipment(0).Id == ItemId.WovenCap, "equipment save roundtrip");
            Check(errors, restored.SelectedIndex == inventory.SelectedIndex, "selected hotbar slot save roundtrip");
            Check(errors, restored.Unequip(0) && restored.CountItem(ItemId.WovenCap) == 1, "unequip after load should work");
        }

        static void Check(List<string> errors, bool condition, string message)
        {
            if (!condition) errors.Add(message);
        }
    }
}
