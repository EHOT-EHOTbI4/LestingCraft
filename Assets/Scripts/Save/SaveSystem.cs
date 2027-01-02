using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LestingCraft
{
    [Serializable] public class SaveGameData
    {
        public int Version = 1;
        public int Seed;
        public string SavedAtUtc;
        public PlayerSaveData Player = new PlayerSaveData();
        public InventorySaveData Inventory = new InventorySaveData();
        public StatsSaveData Stats = new StatsSaveData();
        public string Nickname = "Player";
        public List<BlockEditSaveData> BlockEdits = new List<BlockEditSaveData>();
        public List<DropSaveData> Drops = new List<DropSaveData>();
        public List<FurnaceSaveData> Furnaces = new List<FurnaceSaveData>();
    }

    [Serializable] public class PlayerSaveData
    {
        public float X;
        public float Y;
        public float Z;
        public float Yaw;
        public bool FlyMode;
        public bool Crawling;
    }

    [Serializable] public class StatsSaveData
    {
        public float Health = 20f;
        public float Hunger = 20f;
        public float Saturation = 20f;
    }

    [Serializable] public class BlockEditSaveData
    {
        public int X;
        public int Y;
        public int Z;
        public int Block;
    }

    [Serializable] public class DropSaveData
    {
        public int Id;
        public int Count;
        public int Durability;
        public float X;
        public float Y;
        public float Z;
    }

    [Serializable] public class FurnaceSaveData
    {
        public int X;
        public int Y;
        public int Z;
        public ItemSaveData Input = new ItemSaveData();
        public ItemSaveData Fuel = new ItemSaveData();
        public ItemSaveData Output = new ItemSaveData();
        public float Progress;
        public float BurnRemaining;
        public float BurnDuration;

        public static FurnaceSaveData FromState(Vector3Int position, FurnaceState state)
        {
            return new FurnaceSaveData
            {
                X = position.x, Y = position.y, Z = position.z,
                Input = ItemSaveData.FromStack(state.Input), Fuel = ItemSaveData.FromStack(state.Fuel),
                Output = ItemSaveData.FromStack(state.Output), Progress = state.Progress,
                BurnRemaining = state.BurnRemaining, BurnDuration = state.BurnDuration
            };
        }

        public FurnaceState ToState()
        {
            return new FurnaceState
            {
                Input = Input != null ? Input.ToStack() : new ItemStack(),
                Fuel = Fuel != null ? Fuel.ToStack() : new ItemStack(),
                Output = Output != null ? Output.ToStack() : new ItemStack(),
                Progress = Math.Max(0f, Progress), BurnRemaining = Math.Max(0f, BurnRemaining),
                BurnDuration = Math.Max(0f, BurnDuration)
            };
        }
    }

    [Serializable] public class ItemSaveData
    {
        public int Id;
        public int Count;
        public int Durability;

        public static ItemSaveData FromStack(ItemStack stack)
        {
            if (stack == null || stack.IsEmpty) return new ItemSaveData();
            return new ItemSaveData { Id = (int)stack.Id, Count = stack.Count, Durability = stack.Durability };
        }

        public ItemStack ToStack()
        {
            if (Id == (int)ItemId.None || Count <= 0) return new ItemStack();
            var id = (ItemId)Id;
            var def = ItemDatabase.Get(id);
            if (def.id == ItemId.None && id != ItemId.None) return new ItemStack();
            int max = Math.Max(1, def.maxStack);
            int count = Math.Min(max, Count);
            int durability = def.maxDurability > 0 ? Math.Max(0, Math.Min(def.maxDurability, Durability)) : 0;
            return new ItemStack(id, count) { Durability = durability };
        }
    }

    [Serializable] public class InventorySaveData
    {
        public int[] SlotIds = new int[Inventory.SlotCount];
        public int[] SlotCounts = new int[Inventory.SlotCount];
        public int[] SlotDurabilities = new int[Inventory.SlotCount];
        public int[] EquipmentIds = new int[Inventory.EquipmentCount];
        public int[] EquipmentCounts = new int[Inventory.EquipmentCount];
        public int[] EquipmentDurabilities = new int[Inventory.EquipmentCount];
        public int SelectedSlot;

        public static InventorySaveData FromInventory(Inventory inventory)
        {
            var data = new InventorySaveData();
            var slots = inventory.GetSlotsSnapshot();
            for (int i = 0; i < slots.Length; i++)
            {
                var saved = ItemSaveData.FromStack(slots[i]);
                data.SlotIds[i] = saved.Id;
                data.SlotCounts[i] = saved.Count;
                data.SlotDurabilities[i] = saved.Durability;
            }
            var equipment = inventory.GetEquipmentSnapshot();
            for (int i = 0; i < equipment.Length; i++)
            {
                var saved = ItemSaveData.FromStack(equipment[i]);
                data.EquipmentIds[i] = saved.Id;
                data.EquipmentCounts[i] = saved.Count;
                data.EquipmentDurabilities[i] = saved.Durability;
            }
            data.SelectedSlot = inventory.SelectedIndex;
            return data;
        }

        public void Restore(Inventory inventory)
        {
            if (SlotIds == null || SlotCounts == null || SlotDurabilities == null ||
                SlotIds.Length != Inventory.SlotCount || SlotCounts.Length != Inventory.SlotCount ||
                SlotDurabilities.Length != Inventory.SlotCount) throw new InvalidDataException("Invalid inventory data");
            if (EquipmentIds == null || EquipmentCounts == null || EquipmentDurabilities == null ||
                EquipmentIds.Length != Inventory.EquipmentCount || EquipmentCounts.Length != Inventory.EquipmentCount ||
                EquipmentDurabilities.Length != Inventory.EquipmentCount) throw new InvalidDataException("Invalid equipment data");
            var slots = new ItemStack[Inventory.SlotCount];
            for (int i = 0; i < slots.Length; i++) slots[i] = new ItemSaveData { Id = SlotIds[i], Count = SlotCounts[i], Durability = SlotDurabilities[i] }.ToStack();
            var equipment = new ItemStack[Inventory.EquipmentCount];
            for (int i = 0; i < equipment.Length; i++) equipment[i] = new ItemSaveData { Id = EquipmentIds[i], Count = EquipmentCounts[i], Durability = EquipmentDurabilities[i] }.ToStack();
            inventory.Restore(slots, equipment);
            inventory.SelectedIndex = SelectedSlot;
        }
    }

    public class SaveSystem : MonoBehaviour
    {
        public GameManager Game;
        public const int SaveVersion = 1;
        const int DefaultSlot = 0;

        public string SaveDirectory => Path.Combine(Application.persistentDataPath, "saves");
        public string GetSavePath(int slot = DefaultSlot) => Path.Combine(SaveDirectory, "slot_" + slot + ".json");

        void Start() { if (Game == null) Game = GameManager.Instance; }

        public static bool HasSave(int slot = DefaultSlot)
        {
            string path = Path.Combine(Application.persistentDataPath, "saves", "slot_" + slot + ".json");
            return File.Exists(path);
        }

        public bool SaveGame(int slot = DefaultSlot)
        {
            if (Game == null) Game = GameManager.Instance;
            if (Game == null || Game.Player == null || Game.Chunks == null || Game.Inventory == null) return false;
            try
            {
                var data = new SaveGameData
                {
                    Version = SaveVersion,
                    Seed = Game.ActiveSeed,
                    SavedAtUtc = DateTime.UtcNow.ToString("o"),
                    Nickname = Game.Player.GetComponent<PlayerProfile>() != null
                        ? Game.Player.GetComponent<PlayerProfile>().Nickname : "Player"
                };
                var p = Game.Player.transform.position;
                data.Player = new PlayerSaveData { X = p.x, Y = p.y, Z = p.z, Yaw = Game.Player.Yaw, FlyMode = Game.Player.FlyMode, Crawling = Game.Player.IsCrawling };
                data.Inventory = InventorySaveData.FromInventory(Game.Inventory);
                var survival = Game.Player.GetComponent<PlayerSurvival>();
                if (survival != null)
                    data.Stats = new StatsSaveData { Health = survival.Stats.Health, Hunger = survival.Stats.Hunger, Saturation = survival.Stats.Saturation };
                foreach (var edit in Game.Chunks.GetBlockEditsSnapshot())
                    data.BlockEdits.Add(new BlockEditSaveData { X = edit.Key.x, Y = edit.Key.y, Z = edit.Key.z, Block = edit.Value });
                var dropManager = FindAnyObjectByType<DropManager>();
                if (dropManager != null)
                {
                    foreach (var drop in dropManager.GetDropsSnapshot())
                    {
                        if (drop == null || drop.Stack == null || drop.Stack.IsEmpty) continue;
                        var dropPosition = drop.transform.position;
                        data.Drops.Add(new DropSaveData
                        {
                            Id = (int)drop.Stack.Id, Count = drop.Stack.Count, Durability = drop.Stack.Durability,
                            X = dropPosition.x, Y = dropPosition.y, Z = dropPosition.z
                        });
                    }
                }
                var furnaceManager = FindAnyObjectByType<FurnaceManager>();
                if (furnaceManager != null)
                {
                    foreach (var pair in furnaceManager.GetStatesSnapshot())
                        data.Furnaces.Add(FurnaceSaveData.FromState(pair.Key, pair.Value));
                }

                string directory = SaveDirectory;
                Directory.CreateDirectory(directory);
                string path = GetSavePath(slot);
                string temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                Game.Chat?.AddSystem("Прогресс сохранён");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[LestingCraft] Save failed: " + e);
                Game.Chat?.AddSystem("Не удалось сохранить прогресс");
                return false;
            }
        }

        public bool LoadGame(int slot = DefaultSlot)
        {
            if (Game == null) Game = GameManager.Instance;
            if (Game == null) return false;
            try
            {
                string path = GetSavePath(slot);
                if (!File.Exists(path)) { Game.Chat?.AddSystem("Сохранение не найдено"); return false; }
                var data = JsonUtility.FromJson<SaveGameData>(File.ReadAllText(path));
                Validate(data);
                // Validate the complete inventory on a clone before resetting
                // the live world, so a malformed save cannot erase progress.
                var validatedInventory = Game.Inventory.Clone();
                data.Inventory.Restore(validatedInventory);
                for (int i = 0; i < data.Drops.Count; i++)
                {
                    var savedDrop = data.Drops[i];
                    if (savedDrop == null) throw new InvalidDataException("Invalid drop entry");
                    var checkedStack = new ItemSaveData { Id = savedDrop.Id, Count = savedDrop.Count, Durability = savedDrop.Durability }.ToStack();
                    if (checkedStack.IsEmpty && savedDrop.Count > 0) throw new InvalidDataException("Invalid drop item");
                }
                var validatedFurnaces = new List<KeyValuePair<Vector3Int, FurnaceState>>();
                for (int i = 0; i < data.Furnaces.Count; i++)
                {
                    var savedFurnace = data.Furnaces[i];
                    if (savedFurnace == null || savedFurnace.Y < 0 || savedFurnace.Y >= Constants.ChunkHeight)
                        throw new InvalidDataException("Invalid furnace entry");
                    var position = new Vector3Int(savedFurnace.X, savedFurnace.Y, savedFurnace.Z);
                    validatedFurnaces.Add(new KeyValuePair<Vector3Int, FurnaceState>(position, savedFurnace.ToState()));
                }

                // StartGame establishes the normal camera/UI/state transition;
                // the saved world overlay and player state are then restored.
                Game.StartGame(data.Seed);
                Game.Chunks.ResetWorld();
                Game.Chunks.Seed = data.Seed;
                var edits = new List<KeyValuePair<Vector3Int, byte>>();
                for (int i = 0; i < data.BlockEdits.Count; i++)
                {
                    var edit = data.BlockEdits[i];
                    edits.Add(new KeyValuePair<Vector3Int, byte>(new Vector3Int(edit.X, edit.Y, edit.Z), (byte)edit.Block));
                }
                Game.Chunks.ApplyBlockEdits(edits);
                Game.Inventory.CopyFrom(validatedInventory);
                var dropManager = FindAnyObjectByType<DropManager>();
                if (dropManager != null)
                {
                    dropManager.Clear();
                    for (int i = 0; i < data.Drops.Count; i++)
                    {
                        var savedDrop = data.Drops[i];
                        var stack = new ItemSaveData { Id = savedDrop.Id, Count = savedDrop.Count, Durability = savedDrop.Durability }.ToStack();
                        if (!stack.IsEmpty) dropManager.Spawn(stack, new Vector3(savedDrop.X, savedDrop.Y, savedDrop.Z), Vector3.zero);
                    }
                }
                var furnaceManager = FindAnyObjectByType<FurnaceManager>();
                if (furnaceManager != null) furnaceManager.Restore(validatedFurnaces);
                var survival = Game.Player.GetComponent<PlayerSurvival>();
                if (survival != null) survival.Stats.Restore(data.Stats.Health, data.Stats.Hunger, data.Stats.Saturation);
                var profile = Game.Player.GetComponent<PlayerProfile>();
                if (profile != null) profile.SetNickname(data.Nickname);
                Game.Player.TeleportTo(new Vector3(data.Player.X, data.Player.Y, data.Player.Z));
                Game.Player.SetYaw(data.Player.Yaw);
                Game.Player.SetFlyMode(data.Player.FlyMode);
                Game.Player.SetCrawling(data.Player.Crawling);
                Game.Player.Dead = survival != null && survival.Stats.IsDead;
                Game.SetUIOpen(false);
                if (Game.UI != null) Game.UI.HideAll();
                if (!Game.Player.Dead) { Game.Player.Paused = false; Game.Player.ReacquireCursor(); }
                Game.Chat?.AddSystem("Сохранение загружено");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[LestingCraft] Load failed: " + e);
                Game.Chat?.AddSystem("Сохранение повреждено или несовместимо");
                return false;
            }
        }

        static void Validate(SaveGameData data)
        {
            if (data == null || data.Version != SaveVersion) throw new InvalidDataException("Unsupported save version");
            if (data.Player == null || data.Inventory == null || data.Stats == null) throw new InvalidDataException("Incomplete save data");
            if (data.BlockEdits == null) data.BlockEdits = new List<BlockEditSaveData>();
            if (data.Drops == null) data.Drops = new List<DropSaveData>();
            if (data.Furnaces == null) data.Furnaces = new List<FurnaceSaveData>();
            if (data.Stats.Health < 0f || data.Stats.Health > SurvivalStats.MaxHealth ||
                data.Stats.Hunger < 0f || data.Stats.Hunger > SurvivalStats.MaxHunger ||
                data.Stats.Saturation < 0f || data.Stats.Saturation > SurvivalStats.MaxHunger)
                throw new InvalidDataException("Invalid survival values");
            for (int i = 0; i < data.BlockEdits.Count; i++)
            {
                var edit = data.BlockEdits[i];
                if (edit.Y < 0 || edit.Y >= Constants.ChunkHeight || edit.Block < 0 || edit.Block >= BlockDatabase.Count)
                    throw new InvalidDataException("Invalid block edit");
            }
        }
    }
}
