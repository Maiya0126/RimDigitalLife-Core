using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>模组设置：悬浮货箱的额外负重上限，范围 10 到 5000。</summary>
    public class TacticalVestSettings : ModSettings
    {
        public const float MinCarryBonus = 10f;
        public const float MaxCarryBonus = 5000f;
        public const float DefaultCarryBonus = 30f;

        public float carryCapacityBonus = DefaultCarryBonus;

        internal static TacticalVestSettings Loaded;

        public static float CarryCapacityBonus
        {
            get
            {
                float value = Loaded != null ? Loaded.carryCapacityBonus : DefaultCarryBonus;
                return Mathf.Clamp(value, MinCarryBonus, MaxCarryBonus);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref carryCapacityBonus, "TV_carryCapacityBonus", DefaultCarryBonus);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                carryCapacityBonus = Mathf.Clamp(carryCapacityBonus, MinCarryBonus, MaxCarryBonus);
            }
        }

        /// <summary>设置变更后清理缓存，让已穿戴货箱的小人立刻按新数值计算负重。</summary>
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
                }
            }
        }
    }
}
