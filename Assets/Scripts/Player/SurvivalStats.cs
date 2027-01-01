using System;

namespace LestingCraft
{
    public enum DamageSource : byte { Fall, Starvation, Environmental, Combat }

    // Pure survival model. Unity only supplies delta time and player activity;
    // all balance rules remain testable without a scene.
    public sealed class SurvivalStats
    {
        public const float MaxHealth = 20f;
        public const float MaxHunger = 20f;

        public float Health { get; private set; }
        public float Hunger { get; private set; }
        public float Saturation { get; private set; }
        public bool IsDead { get; private set; }
        public float TimeSinceDamage { get; private set; }
        public float StarvationTimer { get; private set; }
        public bool CriticalHunger => !IsDead && Hunger <= 4f;

        public event Action Changed;
        public event Action<DamageSource, float> Damaged;
        public event Action Died;

        public SurvivalStats() { Respawn(); }

        public void Tick(float deltaTime, bool moving, bool sprinting, bool mining, bool flying)
        {
            if (IsDead || deltaTime <= 0f) return;
            TimeSinceDamage += deltaTime;
            float drain = flying ? 0.002f : sprinting ? 0.075f : moving ? 0.018f : 0.006f;
            if (mining) drain += 0.025f;
            float amount = drain * deltaTime;
            if (Saturation > 0f)
            {
                float used = Math.Min(Saturation, amount);
                Saturation -= used;
                amount -= used;
            }
            if (amount > 0f) Hunger = Math.Max(0f, Hunger - amount);

            if (Hunger <= 0f)
            {
                StarvationTimer += deltaTime;
                if (StarvationTimer >= 4f)
                {
                    StarvationTimer = 0f;
                    TakeDamage(0.5f, DamageSource.Starvation);
                }
            }
            else StarvationTimer = 0f;

            // Regeneration is deliberately slow and only available with a
            // reasonably full hunger bar and after a damage cooldown.
            if (!IsDead && Hunger >= 18f && Health < MaxHealth && TimeSinceDamage >= 8f)
                Health = Math.Min(MaxHealth, Health + 0.25f * deltaTime);
            Changed?.Invoke();
        }

        public void TakeDamage(float amount, DamageSource source = DamageSource.Environmental, float armorReduction = 0f)
        {
            if (IsDead || amount <= 0f) return;
            float reduction = Math.Max(0f, Math.Min(0.6f, armorReduction));
            float actual = amount * (1f - reduction);
            Health = Math.Max(0f, Health - actual);
            TimeSinceDamage = 0f;
            StarvationTimer = 0f;
            Damaged?.Invoke(source, actual);
            Changed?.Invoke();
            if (Health <= 0f)
            {
                IsDead = true;
                Died?.Invoke();
            }
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Health = Math.Min(MaxHealth, Health + amount);
            Changed?.Invoke();
        }

        public bool ConsumeFood(ItemDef food)
        {
            if (IsDead || food.foodValue <= 0f) return false;
            if (Hunger >= MaxHunger && Health >= MaxHealth) return false;
            Hunger = Math.Min(MaxHunger, Hunger + food.foodValue);
            Saturation = Math.Min(MaxHunger, Saturation + food.saturationValue);
            // Food provides a small immediate recovery in addition to the
            // hunger-driven regeneration over time.
            Health = Math.Min(MaxHealth, Health + food.foodValue * 0.15f);
            Changed?.Invoke();
            return true;
        }

        public void Respawn()
        {
            Health = MaxHealth;
            Hunger = MaxHunger;
            Saturation = MaxHunger;
            IsDead = false;
            TimeSinceDamage = 0f;
            StarvationTimer = 0f;
            Changed?.Invoke();
        }

        public void Restore(float health, float hunger, float saturation)
        {
            Health = Math.Max(0f, Math.Min(MaxHealth, health));
            Hunger = Math.Max(0f, Math.Min(MaxHunger, hunger));
            Saturation = Math.Max(0f, Math.Min(MaxHunger, saturation));
            IsDead = Health <= 0f;
            TimeSinceDamage = 0f;
            StarvationTimer = 0f;
            Changed?.Invoke();
        }
    }
}
