using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_GameSuite : HediffCompProperties
    {
        public float joyPerCheck = 0.02f;
        public int checkIntervalTicks = 250;

        public HediffCompProperties_GameSuite()
        {
            compClass = typeof(HediffComp_GameSuite);
        }
    }

    /// <summary>
    /// 娱乐悬浮套件：由套件托着一台数码游戏机悬浮在佩戴者身边。
    /// 装备后自动从背包或腰部已穿装备中取一台游戏机挂载，装载期间提供持续娱乐值；卸下或取出时归还游戏机。
    /// </summary>
    public class HediffComp_GameSuite : HediffComp
    {
        private static readonly string[] ConsoleDefNames =
        {
            "Apparel_Rimtendo_RiDS",
            "Apparel_RONY_RSP",
            "Apparel_Rimtendo_SwitchI",
            "Apparel_Rimtendo_SwitchII",
        };

        private string mountedConsoleDefName;
        private bool autoMountDisabled;
        private int accum;
        private static Texture2D consoleIcon;

        public HediffCompProperties_GameSuite Props => (HediffCompProperties_GameSuite)props;

        public bool HasMountedConsole
        {
            get { return MountedConsoleDef != null; }
        }

        public ThingDef MountedConsoleDef
        {
            get
            {
                if (string.IsNullOrEmpty(mountedConsoleDefName)) return null;
                return DefDatabase<ThingDef>.GetNamedSilentFail(mountedConsoleDefName);
            }
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref mountedConsoleDefName, "TV_mountedConsole", null);
            Scribe_Values.Look(ref autoMountDisabled, "TV_gameSuiteAutoMountDisabled", false);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && !string.IsNullOrEmpty(mountedConsoleDefName)
                && DefDatabase<ThingDef>.GetNamedSilentFail(mountedConsoleDefName) == null)
            {
                mountedConsoleDefName = null;
            }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null) return;

            int interval = Props != null && Props.checkIntervalTicks > 0 ? Props.checkIntervalTicks : 250;
            accum++;
            if (accum < interval) return;
            accum = 0;

            if (!autoMountDisabled && !HasMountedConsole)
            {
                TryAutoMount(pawn);
            }

            if (!HasMountedConsole) return;
            if (pawn.Dead || pawn.Downed || pawn.CarriedBy != null) return;
            if (pawn.jobs != null && pawn.jobs.curDriver != null && pawn.jobs.curDriver.asleep) return;
            if (PawnUtility.GetPosture(pawn) != PawnPosture.Standing) return;

            Need_Joy joy = pawn.needs != null ? pawn.needs.joy : null;
            if (joy == null) return;
            float amount = (Props != null ? Props.joyPerCheck : 0.02f) * TacticalVestSettings.AuxEffectMultiplier;
            if (amount > 0f) joy.GainJoy(amount, JoyKindDefOf.Social);
        }

        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            Pawn pawn = parent != null ? parent.pawn : null;
            if (pawn == null || pawn.Dead || pawn.Faction != Faction.OfPlayer) yield break;

            if (!HasMountedConsole)
            {
                yield return new Command_Action
                {
                    defaultLabel = "TV_Command_MountConsole".Translate(),
                    defaultDesc = "TV_Command_MountConsoleDesc".Translate(),
                    icon = ConsoleIcon,
                    action = delegate { OpenMountMenu(pawn); }
                };
                yield break;
            }

            ThingDef mounted = MountedConsoleDef;
            yield return new Command_Action
            {
                defaultLabel = "TV_Command_EjectConsoleNamed".Translate(mounted.LabelCap),
                defaultDesc = "TV_Command_EjectConsoleDesc".Translate(),
                icon = TVIcons.Recall,
                action = delegate { EjectConsole(pawn, true, true); }
            };
        }

        private static Texture2D ConsoleIcon
        {
            get
            {
                if (consoleIcon == null)
                {
                    consoleIcon = ContentFinder<Texture2D>.Get("Things/Item/Riwitch2", false);
                    if (consoleIcon == null) consoleIcon = TVIcons.Equip;
                }
                return consoleIcon;
            }
        }

        private void OpenMountMenu(Pawn pawn)
        {
            List<ThingDef> available = new List<ThingDef>();
            for (int i = 0; i < ConsoleDefNames.Length; i++)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(ConsoleDefNames[i]);
                if (def != null && HasConsole(pawn, def)) available.Add(def);
            }

            if (available.Count == 0)
            {
                Messages.Message("TV_GameSuite_NoConsole".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }

            List<FloatMenuOption> options = new List<FloatMenuOption>();
            for (int i = 0; i < available.Count; i++)
            {
                ThingDef def = available[i];
                options.Add(new FloatMenuOption(def.LabelCap, delegate
                {
                    autoMountDisabled = false;
                    TryMountConsole(pawn, def, false, true);
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void TryAutoMount(Pawn pawn)
        {
            for (int i = 0; i < ConsoleDefNames.Length; i++)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(ConsoleDefNames[i]);
                if (def == null || !HasConsole(pawn, def)) continue;
                if (TryMountConsole(pawn, def, true, false)) return;
            }
        }

        private static bool HasConsole(Pawn pawn, ThingDef def)
        {
            if (pawn == null || def == null) return false;
            if (pawn.inventory != null && pawn.inventory.innerContainer != null)
            {
                ThingOwner<Thing> container = pawn.inventory.innerContainer;
                for (int i = 0; i < container.Count; i++)
                {
                    if (container[i] != null && container[i].def == def) return true;
                }
            }
            if (pawn.apparel != null && pawn.apparel.WornApparel != null)
            {
                List<Apparel> worn = pawn.apparel.WornApparel;
                for (int i = 0; i < worn.Count; i++)
                {
                    if (worn[i] != null && worn[i].def == def) return true;
                }
            }
            return false;
        }

        private bool TryMountConsole(Pawn pawn, ThingDef def, bool auto, bool notify)
        {
            if (pawn == null || def == null || HasMountedConsole) return false;
            if (!RemoveConsoleFromPawn(pawn, def)) return false;
            mountedConsoleDefName = def.defName;
            autoMountDisabled = false;
            if (notify)
            {
                Messages.Message("TV_GameSuite_Mounted".Translate(def.LabelCap), MessageTypeDefOf.PositiveEvent, false);
            }
            else if (auto)
            {
                Messages.Message("TV_GameSuite_AutoMounted".Translate(def.LabelCap), MessageTypeDefOf.NeutralEvent, false);
            }
            return true;
        }

        private static bool RemoveConsoleFromPawn(Pawn pawn, ThingDef def)
        {
            if (pawn.inventory != null && pawn.inventory.innerContainer != null)
            {
                ThingOwner<Thing> container = pawn.inventory.innerContainer;
                for (int i = 0; i < container.Count; i++)
                {
                    Thing t = container[i];
                    if (t == null || t.def != def) continue;
                    container.Remove(t);
                    t.Destroy(DestroyMode.Vanish);
                    return true;
                }
            }
            if (pawn.apparel != null && pawn.apparel.WornApparel != null)
            {
                List<Apparel> worn = pawn.apparel.WornApparel;
                for (int i = worn.Count - 1; i >= 0; i--)
                {
                    Apparel apparel = worn[i];
                    if (apparel == null || apparel.def != def) continue;
                    Apparel dropped;
                    if (pawn.apparel.TryDrop(apparel, out dropped))
                    {
                        if (dropped != null) dropped.Destroy(DestroyMode.Vanish);
                        else apparel.Destroy(DestroyMode.Vanish);
                        return true;
                    }
                    pawn.apparel.Remove(apparel);
                    apparel.Destroy(DestroyMode.Vanish);
                    return true;
                }
            }
            return false;
        }

        /// <summary>归还套件中装载的游戏机。手动取出后会暂停自动装载，避免立刻又装回去。</summary>
        public bool EjectConsole(Pawn pawn, bool preferInventory, bool notify = false)
        {
            ThingDef def = MountedConsoleDef;
            mountedConsoleDefName = null;
            if (notify) autoMountDisabled = true;
            if (def == null || pawn == null) return false;

            ThingDef useStuff = def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null;
            Thing thing = ThingMaker.MakeThing(def, useStuff);
            if (thing == null) return false;

            bool placed = false;
            if (preferInventory && pawn.inventory != null && pawn.inventory.innerContainer != null)
            {
                placed = pawn.inventory.innerContainer.TryAdd(thing, false);
            }
            if (!placed && pawn.Spawned && pawn.Map != null)
            {
                placed = GenPlace.TryPlaceThing(thing, pawn.Position, pawn.Map, ThingPlaceMode.Near);
            }
            if (!placed) thing.Destroy(DestroyMode.Vanish);
            if (notify) Messages.Message("TV_GameSuite_Ejected".Translate(def.LabelCap), MessageTypeDefOf.NeutralEvent, false);
            return placed;
        }
    }
}
