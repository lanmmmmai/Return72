using RETURN72.Core;
using UnityEngine;

namespace RETURN72.Player
{
    /// <summary>
    /// Quản lý "Sức người" (Stamina) và "Sức mang" (Loadout giới hạn) của chiến sĩ trinh sát Hải theo docs/GAMEPLAY_SYSTEMS.md:
    /// - Sức người: tiêu hao khi chạy nước rút hoặc vác đồng đội, tự hồi khi đứng / đi chậm / cúi nấp.
    /// - Sức mang: tối đa 1 vũ khí chính + tối đa 4 băng đạn + 2 lựu đạn.
    /// - Phản hồi chấn động tôn nghiêm: rung nhẹ + chớp đỏ trầm mép màn hình, tuyệt đối không máu me hay số sát thương.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerSurvivalStats : MonoBehaviour
    {
        public const int MaxPrimaryWeapons = 1;
        public const int MaxMagazines = 4;
        public const int MaxGrenades = 2;

        [Header("Sức người (Stamina)")]
        [SerializeField] private float maxStamina = 100f;
        [SerializeField] private float sprintDrainPerSec = 18f;
        [SerializeField] private float carryDrainPerSec = 12f;
        [SerializeField] private float jumpStaminaCost = 14f;
        [SerializeField] private float idleRegenPerSec = 22f;
        [SerializeField] private float walkRegenPerSec = 9f;
        [SerializeField] private float exhaustionRecoveryThreshold = 25f;

        [Header("Sinh lực & Vũ khí 1972")]
        [SerializeField] private float maxHealth = 100f;
        public float EffectiveMaxHealth => maxHealth + (SaveService.Instance?.Data != null ? SaveService.Instance.Data.skillEnduranceLevel * 20f : 0f);
        public float EffectiveMaxStamina => maxStamina + (SaveService.Instance?.Data != null ? SaveService.Instance.Data.skillEnduranceLevel * 20f : 0f);
        public int EffectiveMaxMagazines => MaxMagazines + (SaveService.Instance?.Data != null ? SaveService.Instance.Data.skillSupplyLevel : 0);
        public int EffectiveMaxGrenades => MaxGrenades + (SaveService.Instance?.Data != null ? SaveService.Instance.Data.skillSupplyLevel : 0);

        public float CurrentHealth { get; private set; } = 100f;
        public float HealthRatio => Mathf.Clamp01(CurrentHealth / Mathf.Max(1f, EffectiveMaxHealth));
        public int CurrentMagazineRounds { get; private set; } = 30;
        public const int RoundsPerMagazine = 30;

        public float CurrentStamina { get; private set; } = 100f;
        public float StaminaRatio => Mathf.Clamp01(CurrentStamina / Mathf.Max(1f, EffectiveMaxStamina));
        public bool IsExhausted { get; private set; }
        public bool IsCarryingComrade { get; set; }

        public string PrimaryWeaponId => SaveService.Instance.Data.primaryWeaponId;
        public int Magazines => SaveService.Instance.Data.ammoMagazines;
        public int Grenades => SaveService.Instance.Data.grenadeCount;

        private float lastPublishTimer;

        private void Awake()
        {
            CurrentStamina = maxStamina;
            CurrentHealth = maxHealth;
            CurrentMagazineRounds = RoundsPerMagazine;
        }

        public void ResetFullHealthAndStamina()
        {
            CurrentHealth = EffectiveMaxHealth;
            CurrentStamina = EffectiveMaxStamina;
            IsExhausted = false;
            CurrentMagazineRounds = RoundsPerMagazine;
            PublishStamina();
        }

        public void TakeDamage(float amount)
        {
            if (amount <= 0f || RETURN72.UI.SalyGuideUI.IsOpen || RETURN72.Gameplay.BattlefieldCombat1972.CombatGraceTimer > 0f) return;
            int coverLv = SaveService.Instance?.Data != null ? SaveService.Instance.Data.skillCoverLevel : 0;
            if (coverLv > 0) amount *= Mathf.Clamp(1f - 0.16f * coverLv, 0.45f, 1f);
            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            TriggerSolemnShock(Mathf.Clamp01(0.35f + amount / 45f));

            if (CurrentHealth <= 0f)
            {
                CurrentHealth = EffectiveMaxHealth;
                CurrentStamina = EffectiveMaxStamina * 0.65f;
                IsExhausted = false;
                PublishStamina();
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Hải bị choáng vì hỏa lực — đồng đội kịp yểm trợ vào công sự!");
            }
        }

        public bool TryConsumeRifleRound()
        {
            if (CurrentMagazineRounds > 0)
            {
                CurrentMagazineRounds--;
                if (CurrentMagazineRounds == 0 && SaveService.Instance.Data.ammoMagazines > 0)
                {
                    SaveService.Instance.Data.ammoMagazines--;
                    CurrentMagazineRounds = RoundsPerMagazine;
                }
                return true;
            }
            if (SaveService.Instance.Data.ammoMagazines > 0)
            {
                SaveService.Instance.Data.ammoMagazines--;
                CurrentMagazineRounds = RoundsPerMagazine - 1;
                return true;
            }
            return false;
        }

        public bool TryConsumeGrenade()
        {
            if (SaveService.Instance.Data.grenadeCount <= 0) return false;
            SaveService.Instance.Data.grenadeCount--;
            return true;
        }

        public void ApplyMissionReward(float healthBonus, float staminaBonus, int addMagazines, int addGrenades)
        {
            maxHealth += Mathf.Max(0f, healthBonus);
            maxStamina += Mathf.Max(0f, staminaBonus);
            CurrentHealth = EffectiveMaxHealth;
            CurrentStamina = EffectiveMaxStamina;
            IsExhausted = false;
            CurrentMagazineRounds = RoundsPerMagazine;

            var data = SaveService.Instance.Data;
            int newMags = Mathf.Min(EffectiveMaxMagazines, data.ammoMagazines + Mathf.Max(0, addMagazines));
            int newGrens = Mathf.Min(EffectiveMaxGrenades, data.grenadeCount + Mathf.Max(0, addGrenades));
            SaveService.Instance.SetLoadout(
                string.IsNullOrEmpty(data.primaryWeaponId) || data.primaryWeaponId == "AK-47" ? "Súng trường" : data.primaryWeaponId,
                newMags,
                newGrens);
            PublishStamina();
        }

        public bool CanSprint => !IsExhausted && CurrentStamina > 2f;

        public bool TryConsumeJumpStamina()
        {
            if (IsExhausted || CurrentStamina < jumpStaminaCost * 0.5f) return false;
            CurrentStamina = Mathf.Max(0f, CurrentStamina - jumpStaminaCost);
            if (CurrentStamina <= 0.5f) IsExhausted = true;
            PublishStamina();
            return true;
        }

        public void TickStamina(float dt, bool isMoving, bool isSprinting, bool isCrouching)
        {
            float prev = CurrentStamina;

            if (isMoving && isSprinting && !IsExhausted)
            {
                CurrentStamina = Mathf.Max(0f, CurrentStamina - sprintDrainPerSec * dt);
                if (CurrentStamina <= 0.1f)
                {
                    IsExhausted = true;
                }
            }
            else if (isMoving && IsCarryingComrade)
            {
                CurrentStamina = Mathf.Max(0f, CurrentStamina - carryDrainPerSec * dt);
                if (CurrentStamina <= 0.1f)
                {
                    IsExhausted = true;
                }
            }
            else
            {
                int endLv = SaveService.Instance?.Data != null ? SaveService.Instance.Data.skillEnduranceLevel : 0;
                float regenMul = 1f + 0.25f * endLv;
                float regen = (!isMoving ? (isCrouching ? idleRegenPerSec * 1.15f : idleRegenPerSec) : walkRegenPerSec) * regenMul;
                CurrentStamina = Mathf.Min(EffectiveMaxStamina, CurrentStamina + regen * dt);
                if (IsExhausted && CurrentStamina >= exhaustionRecoveryThreshold)
                {
                    IsExhausted = false;
                }
            }

            lastPublishTimer += dt;
            if (Mathf.Abs(CurrentStamina - prev) > 0.25f || lastPublishTimer > 0.25f)
            {
                lastPublishTimer = 0f;
                PublishStamina();
            }
        }

        public void ApplyConcussionStaminaLoss(float amount)
        {
            CurrentStamina = Mathf.Max(0f, CurrentStamina - Mathf.Max(0f, amount));
            if (CurrentStamina <= 0.1f) IsExhausted = true;
            PublishStamina();
        }

        public void RestoreStamina(float amount)
        {
            CurrentStamina = Mathf.Min(EffectiveMaxStamina, CurrentStamina + Mathf.Max(0f, amount));
            if (CurrentStamina >= exhaustionRecoveryThreshold) IsExhausted = false;
            PublishStamina();
        }

        public bool TryEquipPrimaryWeapon(string weaponId, int initialMags = 2, int initialGrenades = 1)
        {
            // Sức mang: chỉ giữ tối đa 1 vũ khí chính duy nhất
            SaveService.Instance.SetLoadout(weaponId, Mathf.Min(initialMags, MaxMagazines), Mathf.Min(initialGrenades, MaxGrenades));
            return true;
        }

        public void TriggerSolemnShock(float intensity = 0.65f)
        {
            float clamped = Mathf.Clamp01(intensity);
#if UNITY_IOS || UNITY_ANDROID
            if (clamped >= 0.55f && Application.isMobilePlatform)
            {
                Handheld.Vibrate();
            }
#endif
            EventBus.Publish(new PlayerShockFeedbackEvent { Intensity = clamped });
        }

        private void PublishStamina()
        {
            EventBus.Publish(new PlayerStaminaEvent
            {
                StaminaRatio = StaminaRatio,
                IsExhausted = IsExhausted,
                IsCarryingComrade = IsCarryingComrade
            });
        }
    }
}
