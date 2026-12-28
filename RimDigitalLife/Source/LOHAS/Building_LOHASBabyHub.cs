using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.LOHAS
{
    /// <summary>
    /// 乐活育婴舱：Building_Bed子类（保留原版婴儿床全部互动链，bed_crib+bed_maxBodySize限定婴儿）。
    /// Normal tick：躺舱婴儿饥饿时自动消耗内置BabyFood库存加营养；同时自动玩乐/学习。
    /// 参考：原版JobDriver_BottleFeedBaby数值路径（反编译核对）。
    /// </summary>
    public class Building_LOHASBabyHub : Building_Bed
    {
        private const float NutritionPerFuelUnit = 0.2f; // 1单位燃料=10份BabyFood（每份0.05）
        private const float PlayGainPerTick = 0.0002f;

        private CompRefuelable fuelComp;
        private CompPowerTrader powerComp;
        private float playGainFactor = -1f;

        private CompRefuelable FuelComp => fuelComp ?? (fuelComp = GetComp<CompRefuelable>());
        private CompPowerTrader TraderPowerComp => powerComp ?? (powerComp = GetComp<CompPowerTrader>());
        private float PlayGainFactor
        {
            get
            {
                if (playGainFactor < 0f)
                {
                    playGainFactor = def.GetStatValueAbstract(StatDefOf.BabyPlayGainFactor);
                }
                return playGainFactor;
            }
        }

        public float StoredNutrition => (FuelComp?.Fuel ?? 0f) * NutritionPerFuelUnit;

        /// <summary>是否通电（用于外圈呼吸灯待机微光）。</summary>
        public bool IsPowered
        {
            get
            {
                if (!Spawned)
                {
                    return false;
                }
                CompPowerTrader power = TraderPowerComp;
                return power == null || power.PowerOn;
            }
        }

        /// <summary>育婴舱是否运行中（有电且舱内有婴儿），用于外圈呼吸灯。</summary>
        public bool IsOperating
        {
            get
            {
                if (!IsPowered)
                {
                    return false;
                }
                return AnyOccupants;
            }
        }

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!Spawned)
            {
                return;
            }
            var power = TraderPowerComp;
            if (power != null && !power.PowerOn)
            {
                return;
            }
            float gainFactor = PlayGainFactor;
            for (int i = 0; i < SleepingSlotsCount; i++)
            {
                Pawn baby = GetCurOccupant(i);
                if (baby == null || baby.needs == null)
                {
                    continue;
                }
                // 自动喂养：先吃同电网膳坊营养，不足再消耗内置库存（离网后备）
                Need_Food foodNeed = baby.needs.food;
                if (foodNeed != null && foodNeed.CurLevel < LOHASFoodUtility.FeedHungerThreshold)
                {
                    LOHASFoodUtility.TryFeedFromGrid(baby, this);
                    if (foodNeed.CurLevel < LOHASFoodUtility.FeedHungerThreshold && StoredNutrition > 0f)
                    {
                        float need = foodNeed.MaxLevel * LOHASFoodUtility.FeedTargetLevel - foodNeed.CurLevel;
                        float give = Mathf.Min(need, StoredNutrition);
                        if (give > 0f)
                        {
                            foodNeed.CurLevel += give;
                            FuelComp.ConsumeFuel(give / NutritionPerFuelUnit);
                            baby.records.AddTo(RecordDefOf.NutritionEaten, give);
                        }
                    }
                }
                // 自动玩乐+学习：按BabyPlayGainFactor直改需求（绕开Job系统，参考BabyPlayUtility.PlayTickCheckEnd数值）
                baby.needs.play?.Play(PlayGainPerTick * delta * gainFactor);
                baby.needs.learning?.Learn(PlayGainPerTick * 0.8f * delta * gainFactor);
            }
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            string line = "LOHAS_BabyHub_Stock".Translate(StoredNutrition.ToString("0.#"));
            string gridLine = "LOHAS_NetworkNutrition".Translate(Building_LOHASFoodProcessor.NetworkNutrition(this).ToString("0.#"));
            string result = line + "\n" + gridLine;
            return string.IsNullOrEmpty(baseStr) ? result : baseStr + "\n" + result;
        }
    }
}
