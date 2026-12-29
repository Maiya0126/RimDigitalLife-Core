using System.Collections.Generic;
using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class ThingCompProperties_TVBenchStorage : CompProperties
    {
        public ThingCompProperties_TVBenchStorage()
        {
            compClass = typeof(ThingComp_TVBenchStorage);
        }
    }

    /// <summary>战术整备台的内置维修包收纳格，只存放维修包。</summary>
    public class ThingComp_TVBenchStorage : ThingComp, IThingHolder
    {
        private ThingOwner<Thing> kits;

        public ThingOwner<Thing> Kits
        {
            get
            {
                if (kits == null) kits = new ThingOwner<Thing>(this);
                return kits;
            }
        }

        public void GetChildHolders(List<IThingHolder> outChildren)
        {
        }

        public ThingOwner GetDirectlyHeldThings()
        {
            return Kits;
        }

        public int KitCount
        {
            get
            {
                int count = 0;
                if (kits == null) return 0;
                for (int i = 0; i < kits.Count; i++)
                {
                    Thing thing = kits[i];
                    if (thing != null && thing.def == TVDefOf.TV_GearRepairKit) count += thing.stackCount;
                }
                return count;
            }
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (kits == null) kits = new ThingOwner<Thing>(this);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Deep.Look(ref kits, "TV_benchRepairKits", this);
            if (kits == null) kits = new ThingOwner<Thing>(this);
        }

        public bool ConsumeKit()
        {
            if (kits == null) return false;
            for (int i = 0; i < kits.Count; i++)
            {
                Thing thing = kits[i];
                if (thing == null || thing.def != TVDefOf.TV_GearRepairKit) continue;
                if (thing.stackCount <= 1)
                {
                    kits.Remove(thing);
                    thing.Destroy(DestroyMode.Vanish);
                }
                else
                {
                    thing.stackCount -= 1;
                }
                return true;
            }
            return false;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            base.CompGetGizmosExtra();
            if (parent == null || parent.Map == null) yield break;

            yield return new Command_Action
            {
                defaultLabel = "TV_Bench_StoreKits".Translate(),
                defaultDesc = "TV_Bench_StoreKitsDesc".Translate(),
                icon = TVIcons.BenchStoreKits,
                action = StoreNearbyKits
            };
            yield return new Command_Action
            {
                defaultLabel = "TV_Bench_TakeKit".Translate(KitCount),
                defaultDesc = "TV_Bench_TakeKitDesc".Translate(),
                icon = TVIcons.BenchTakeKit,
                action = TakeOneKit
            };
        }

        private void StoreNearbyKits()
        {
            if (parent == null || parent.Map == null) return;
            Map map = parent.Map;
            List<Thing> things = map.listerThings.ThingsOfDef(TVDefOf.TV_GearRepairKit);
            if (things == null) return;
            int moved = 0;
            for (int i = 0; i < things.Count; i++)
            {
                Thing thing = things[i];
                if (thing == null || !thing.Spawned || thing.Map != map) continue;
                if (thing.Position.DistanceTo(parent.Position) > GearRepairUtility.BenchKitRadius) continue;
                int count = thing.stackCount;
                thing.DeSpawn(DestroyMode.Vanish);
                int left = Kits.TryAdd(thing, count);
                if (left > 0)
                {
                    thing.stackCount = left;
                    GenPlace.TryPlaceThing(thing, parent.Position, map, ThingPlaceMode.Near);
                }
                moved += count - left;
            }
            Messages.Message("TV_Bench_StoreKitsDone".Translate(moved), MessageTypeDefOf.NeutralEvent, false);
        }

        private void TakeOneKit()
        {
            if (parent == null || parent.Map == null) return;
            if (kits == null || kits.Count == 0) return;
            Thing kit = kits[0];
            if (kit == null) return;
            kits.Remove(kit);
            GenPlace.TryPlaceThing(kit, parent.Position, parent.Map, ThingPlaceMode.Near);
        }
    }
}
