using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>模组设置：悬浮货箱负重、浮游炮、悬浮推进单元、电磁打击臂与辅助套件的可调参数。</summary>
    public class TacticalVestSettings : ModSettings
    {
        public const float MinCarryBonus = 10f;
        public const float MaxCarryBonus = 5000f;
        public const float DefaultCarryBonus = 30f;

        public const float MinFunnelDamage = 4f;
        public const float MaxFunnelDamage = 60f;
        public const float DefaultFunnelDamage = 8f;

        public const float MinFunnelRange = 6f;
        public const float MaxFunnelRange = 30f;
        public const float DefaultFunnelRange = 18f;

        public const float MinFunnelCooldown = 1f;
        public const float MaxFunnelCooldown = 15f;
        public const float DefaultFunnelCooldown = 4f;

        public const float MinFunnelDurabilityCost = 5f;
        public const float MaxFunnelDurabilityCost = 100f;
        public const float DefaultFunnelDurabilityCost = 20f;

        public const float MinFlightRange = 4f;
        public const float MaxFlightRange = 30f;
        public const float DefaultFlightRange = 12f;

        public const float MinFlightCooldown = 0f;
        public const float MaxFlightCooldown = 10f;
        public const float DefaultFlightCooldown = 1.5f;

        public const float MinFlightMoveSpeed = 0f;
        public const float MaxFlightMoveSpeed = 5f;
        public const float DefaultFlightMoveSpeed = 1.8f;

        public const float MinFlightDurabilityCost = 10f;
        public const float MaxFlightDurabilityCost = 200f;
        public const float DefaultFlightDurabilityCost = 60f;

        public const float MinEMPStun = 0.5f;
        public const float MaxEMPStun = 10f;
        public const float DefaultEMPStun = 2.5f;

        public const float MinEMPDamage = 0f;
        public const float MaxEMPDamage = 100f;
        public const float DefaultEMPDamage = 20f;

        public const float MinAuxMultiplier = 0.5f;
        public const float MaxAuxMultiplier = 3f;
        public const float DefaultAuxMultiplier = 1f;

        public const float MinDurabilityWarningThreshold = 0.05f;
        public const float MaxDurabilityWarningThreshold = 0.9f;
        public const float DefaultDurabilityWarningThreshold = 0.2f;

        public const float MinWingScale = 1.0f;
        public const float MaxWingScale = 3.5f;
        public const float DefaultWingScale = 2.5f;

        public bool durabilityWarningEnabled = true;
        public float durabilityWarningThreshold = DefaultDurabilityWarningThreshold;
        public bool autoRepairEnabled = true;
        public float carryCapacityBonus = DefaultCarryBonus;
        public float funnelDamage = DefaultFunnelDamage;
        public float funnelRange = DefaultFunnelRange;
        public float funnelCooldownSeconds = DefaultFunnelCooldown;
        public float funnelDurabilityCost = DefaultFunnelDurabilityCost;
        public float flightMoveSpeed = DefaultFlightMoveSpeed;
        public float flightRange = DefaultFlightRange;
        public float flightCooldownSeconds = DefaultFlightCooldown;
        public float flightDurabilityCost = DefaultFlightDurabilityCost;
        public float empStunSeconds = DefaultEMPStun;
        public float empDamage = DefaultEMPDamage;
        public float auxEffectMultiplier = DefaultAuxMultiplier;
        public float wingScale = DefaultWingScale;
        private int settingsVersion;

        internal static TacticalVestSettings Loaded;

        public static float CarryCapacityBonus
        {
            get
            {
                float value = Loaded != null ? Loaded.carryCapacityBonus : DefaultCarryBonus;
                return Mathf.Clamp(value, MinCarryBonus, MaxCarryBonus);
            }
        }

        public static float FunnelDamage
        {
            get
            {
                float value = Loaded != null ? Loaded.funnelDamage : DefaultFunnelDamage;
                return Mathf.Clamp(value, MinFunnelDamage, MaxFunnelDamage);
            }
        }

        public static float FunnelRange
        {
            get
            {
                float value = Loaded != null ? Loaded.funnelRange : DefaultFunnelRange;
                return Mathf.Clamp(value, MinFunnelRange, MaxFunnelRange);
            }
        }

        public static float FunnelCooldownSeconds
        {
            get
            {
                float value = Loaded != null ? Loaded.funnelCooldownSeconds : DefaultFunnelCooldown;
                return Mathf.Clamp(value, MinFunnelCooldown, MaxFunnelCooldown);
            }
        }

        public static float FunnelDurabilityCost
        {
            get
            {
                float value = Loaded != null ? Loaded.funnelDurabilityCost : DefaultFunnelDurabilityCost;
                return Mathf.Clamp(value, MinFunnelDurabilityCost, MaxFunnelDurabilityCost);
            }
        }

        public static float FlightMoveSpeed
        {
            get
            {
                float value = Loaded != null ? Loaded.flightMoveSpeed : DefaultFlightMoveSpeed;
                return Mathf.Clamp(value, MinFlightMoveSpeed, MaxFlightMoveSpeed);
            }
        }

        public static float FlightRange
        {
            get
            {
                float value = Loaded != null ? Loaded.flightRange : DefaultFlightRange;
                return Mathf.Clamp(value, MinFlightRange, MaxFlightRange);
            }
        }

        public static float FlightCooldownSeconds
        {
            get
            {
                float value = Loaded != null ? Loaded.flightCooldownSeconds : DefaultFlightCooldown;
                return Mathf.Clamp(value, MinFlightCooldown, MaxFlightCooldown);
            }
        }

        public static float FlightDurabilityCost
        {
            get
            {
                float value = Loaded != null ? Loaded.flightDurabilityCost : DefaultFlightDurabilityCost;
                return Mathf.Clamp(value, MinFlightDurabilityCost, MaxFlightDurabilityCost);
            }
        }

        public static float EMPStunSeconds
        {
            get
            {
                float value = Loaded != null ? Loaded.empStunSeconds : DefaultEMPStun;
                return Mathf.Clamp(value, MinEMPStun, MaxEMPStun);
            }
        }

        public static float EMPDamage
        {
            get
            {
                float value = Loaded != null ? Loaded.empDamage : DefaultEMPDamage;
                return Mathf.Clamp(value, MinEMPDamage, MaxEMPDamage);
            }
        }

        public static float AuxEffectMultiplier
        {
            get
            {
                float value = Loaded != null ? Loaded.auxEffectMultiplier : DefaultAuxMultiplier;
                return Mathf.Clamp(value, MinAuxMultiplier, MaxAuxMultiplier);
            }
        }

        public static bool DurabilityWarningEnabled
        {
            get { return Loaded == null || Loaded.durabilityWarningEnabled; }
        }

        public static float DurabilityWarningThreshold
        {
            get
            {
                float value = Loaded != null ? Loaded.durabilityWarningThreshold : DefaultDurabilityWarningThreshold;
                return Mathf.Clamp(value, MinDurabilityWarningThreshold, MaxDurabilityWarningThreshold);
            }
        }

        public static bool AutoRepairEnabled
        {
            get { return Loaded == null || Loaded.autoRepairEnabled; }
        }

        public static float WingScale
        {
            get
            {
                float value = Loaded != null ? Loaded.wingScale : DefaultWingScale;
                return Mathf.Clamp(value, MinWingScale, MaxWingScale);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref durabilityWarningEnabled, "TV_durabilityWarningEnabled", true);
            Scribe_Values.Look(ref durabilityWarningThreshold, "TV_durabilityWarningThreshold", DefaultDurabilityWarningThreshold);
            Scribe_Values.Look(ref autoRepairEnabled, "TV_autoRepairEnabled", true);
            Scribe_Values.Look(ref carryCapacityBonus, "TV_carryCapacityBonus", DefaultCarryBonus);
            Scribe_Values.Look(ref funnelDamage, "TV_funnelDamage", DefaultFunnelDamage);
            Scribe_Values.Look(ref funnelRange, "TV_funnelRange", DefaultFunnelRange);
            Scribe_Values.Look(ref funnelCooldownSeconds, "TV_funnelCooldownSeconds", DefaultFunnelCooldown);
            Scribe_Values.Look(ref funnelDurabilityCost, "TV_funnelDurabilityCost", DefaultFunnelDurabilityCost);
            Scribe_Values.Look(ref flightMoveSpeed, "TV_flightMoveSpeed", DefaultFlightMoveSpeed);
            Scribe_Values.Look(ref flightRange, "TV_flightRange", DefaultFlightRange);
            Scribe_Values.Look(ref flightCooldownSeconds, "TV_flightCooldownSeconds", DefaultFlightCooldown);
            Scribe_Values.Look(ref flightDurabilityCost, "TV_flightDurabilityCost", DefaultFlightDurabilityCost);
            Scribe_Values.Look(ref empStunSeconds, "TV_empStunSeconds", DefaultEMPStun);
            Scribe_Values.Look(ref empDamage, "TV_empDamage", DefaultEMPDamage);
            Scribe_Values.Look(ref auxEffectMultiplier, "TV_auxEffectMultiplier", DefaultAuxMultiplier);
            Scribe_Values.Look(ref wingScale, "TV_wingScale", DefaultWingScale);
            Scribe_Values.Look(ref settingsVersion, "TV_settingsVersion", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                // 第十轮悬浮炮改为每道激光 8 伤害、旧档里仍是旧默认值的迁移到新默认
                if (settingsVersion < 1)
                {
                    if (Mathf.Approximately(funnelDamage, 12f)) funnelDamage = DefaultFunnelDamage;
                    if (Mathf.Approximately(funnelDurabilityCost, 20f)) funnelDurabilityCost = DefaultFunnelDurabilityCost;
                    settingsVersion = 1;
                }
                // 每次出击耐久默认值下调（40 -> 20），旧档里沿用 40 默认值的迁移到新默认
                if (settingsVersion < 2)
                {
                    if (Mathf.Approximately(funnelDurabilityCost, 40f)) funnelDurabilityCost = DefaultFunnelDurabilityCost;
                    settingsVersion = 2;
                }
                // 默认值由 10 调回 20（配合每瓣射击次数翻倍），旧档里仍是 10 默认值的迁移到新默认
                if (settingsVersion < 3)
                {
                    if (Mathf.Approximately(funnelDurabilityCost, 10f)) funnelDurabilityCost = DefaultFunnelDurabilityCost;
                    settingsVersion = 3;
                }
                ClampAll();
            }
        }

        public void ClampAll()
        {
            durabilityWarningThreshold = Mathf.Clamp(durabilityWarningThreshold, MinDurabilityWarningThreshold, MaxDurabilityWarningThreshold);
            carryCapacityBonus = Mathf.Clamp(carryCapacityBonus, MinCarryBonus, MaxCarryBonus);
            funnelDamage = Mathf.Clamp(funnelDamage, MinFunnelDamage, MaxFunnelDamage);
            funnelRange = Mathf.Clamp(funnelRange, MinFunnelRange, MaxFunnelRange);
            funnelCooldownSeconds = Mathf.Clamp(funnelCooldownSeconds, MinFunnelCooldown, MaxFunnelCooldown);
            funnelDurabilityCost = Mathf.Clamp(funnelDurabilityCost, MinFunnelDurabilityCost, MaxFunnelDurabilityCost);
            flightMoveSpeed = Mathf.Clamp(flightMoveSpeed, MinFlightMoveSpeed, MaxFlightMoveSpeed);
            flightRange = Mathf.Clamp(flightRange, MinFlightRange, MaxFlightRange);
            flightCooldownSeconds = Mathf.Clamp(flightCooldownSeconds, MinFlightCooldown, MaxFlightCooldown);
            flightDurabilityCost = Mathf.Clamp(flightDurabilityCost, MinFlightDurabilityCost, MaxFlightDurabilityCost);
            empStunSeconds = Mathf.Clamp(empStunSeconds, MinEMPStun, MaxEMPStun);
            empDamage = Mathf.Clamp(empDamage, MinEMPDamage, MaxEMPDamage);
            auxEffectMultiplier = Mathf.Clamp(auxEffectMultiplier, MinAuxMultiplier, MaxAuxMultiplier);
            wingScale = Mathf.Clamp(wingScale, MinWingScale, MaxWingScale);
        }

        public void ResetToDefaults()
        {
            durabilityWarningEnabled = true;
            durabilityWarningThreshold = DefaultDurabilityWarningThreshold;
            autoRepairEnabled = true;
            carryCapacityBonus = DefaultCarryBonus;
            funnelDamage = DefaultFunnelDamage;
            funnelRange = DefaultFunnelRange;
            funnelCooldownSeconds = DefaultFunnelCooldown;
            funnelDurabilityCost = DefaultFunnelDurabilityCost;
            flightMoveSpeed = DefaultFlightMoveSpeed;
            flightRange = DefaultFlightRange;
            flightCooldownSeconds = DefaultFlightCooldown;
            flightDurabilityCost = DefaultFlightDurabilityCost;
            empStunSeconds = DefaultEMPStun;
            empDamage = DefaultEMPDamage;
            auxEffectMultiplier = DefaultAuxMultiplier;
            wingScale = DefaultWingScale;
        }

        /// <summary>设置变更后清理缓存，让已穿戴货箱或推进单元的小人立刻按新数值计算负重与移速。</summary>
        public static void RefreshCarryCache()
        {
            if (Find.Maps == null) return;
            for (int m = 0; m < Find.Maps.Count; m++)
            {
                Map map = Find.Maps[m];
                if (map == null || map.mapPawns == null) continue;
                var pawns = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn pawn = pawns[i];
                    if (pawn == null) continue;
                    StatDefOf.CarryingCapacity.Worker.ClearCacheForThing(pawn);
                    StatDefOf.MoveSpeed.Worker.ClearCacheForThing(pawn);
                }
            }
        }
    }
}
