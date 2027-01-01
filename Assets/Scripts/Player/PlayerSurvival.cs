using UnityEngine;

namespace LestingCraft
{
    public class PlayerSurvival : MonoBehaviour
    {
        public PlayerController Player;
        public SurvivalStats Stats { get; private set; } = new SurvivalStats();

        void Start()
        {
            if (Player == null) Player = GetComponent<PlayerController>();
            if (Player != null) Player.Landed += OnLanded;
            Stats.Died += OnDied;
        }

        void OnDestroy()
        {
            if (Player != null) Player.Landed -= OnLanded;
            if (Stats != null) Stats.Died -= OnDied;
        }

        void Update()
        {
            if (Player == null || Stats.IsDead) return;
            if (GameManager.Instance == null || GameManager.Instance.State != GameManager.GameState.Playing || GameManager.Instance.UIOpen) return;
            Stats.Tick(Time.deltaTime, Player.IsMoving, Player.IsSprinting, Player.IsMining, Player.FlyMode);
        }

        public float ArmorReduction()
        {
            if (GameManager.Instance == null || GameManager.Instance.Inventory == null) return 0f;
            var equipment = GameManager.Instance.Inventory.GetEquipmentSnapshot();
            int armor = 0;
            for (int i = 0; i < equipment.Length; i++)
                if (equipment[i] != null && !equipment[i].IsEmpty) armor += ItemDatabase.Get(equipment[i].Id).armorValue;
            return Mathf.Clamp(armor * 0.04f, 0f, 0.6f);
        }

        public void TakeDamage(float amount, DamageSource source = DamageSource.Environmental)
        {
            Stats.TakeDamage(amount, source, ArmorReduction());
        }

        public bool ConsumeSelectedItem()
        {
            if (GameManager.Instance == null || GameManager.Instance.Inventory == null) return false;
            var inventory = GameManager.Instance.Inventory;
            var stack = inventory.Selected;
            if (stack == null || stack.IsEmpty) return false;
            var def = ItemDatabase.Get(stack.Id);
            if (def.foodValue <= 0f || !Stats.ConsumeFood(def)) return false;
            inventory.Take(inventory.SelectedIndex, 1);
            return true;
        }

        public void Respawn()
        {
            Stats.Respawn();
            if (Player != null)
            {
                Player.Dead = false;
                Player.Paused = false;
                Player.TeleportToSpawn();
                if (GameManager.Instance != null && !GameManager.Instance.UIOpen) Player.ReacquireCursor();
            }
        }

        void OnLanded(float impactSpeed)
        {
            if (impactSpeed <= 12f || Stats.IsDead) return;
            float damage = (impactSpeed - 12f) * 1.4f;
            TakeDamage(damage, DamageSource.Fall);
        }

        void OnDied()
        {
            if (Player != null)
            {
                Player.Dead = true;
                Player.SetThirdPerson(true);
                Player.ReleaseCursor();
            }
        }
    }
}
