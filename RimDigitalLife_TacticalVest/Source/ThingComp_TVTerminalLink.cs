using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 终端链路组件：让部署态建筑只有在数码终端信号范围内才能维持。
    /// 低频检测周边建筑与佩戴数码终端的己方小人，范围外持续流失耐久直至消散。
    /// </summary>
    public class ThingCompProperties_TVTerminalLink : CompProperties
    {
        public float radius = 12f;
        public int checkIntervalTicks = 250;
        public float decayPerCheck = 0.05f;
        public List<string> terminalDefNames = new List<string>();
        public List<string> terminalTags = new List<string>();

        public ThingCompProperties_TVTerminalLink()
        {
            compClass = typeof(ThingComp_TVTerminalLink);
        }
    }

    public class ThingComp_TVTerminalLink : ThingComp
    {
        private int accum;
        private bool linked;

        public ThingCompProperties_TVTerminalLink Props => (ThingCompProperties_TVTerminalLink)props;
        public bool Linked => linked;

        public override void CompTick()
        {
            base.CompTick();
            accum++;
            if (accum < Props.checkIntervalTicks) return;
            accum = 0;
            CheckLink();
        }

        private void CheckLink()
        {
            Map map = parent.Map;
            if (map == null) return;
            linked = TerminalInRange(map);
            if (linked) return;

            TV_DeployedGear gear = parent as TV_DeployedGear;
            if (gear == null) return;
            gear.AddDurability(-Props.decayPerCheck);
            if (gear.Durability <= 0f)
            {
                FleckMaker.ThrowDustPuffThick(gear.DrawPos, map, 2f, new Color(0.62f, 0.66f, 0.72f));
                gear.Destroy(DestroyMode.Vanish);
            }
        }

        private bool TerminalInRange(Map map)
        {
            IntVec3 pos = parent.PositionHeld;
            float r2 = Props.radius * Props.radius;

            List<string> names = Props.terminalDefNames;
            if (names != null && names.Count > 0 && map.listerBuildings != null)
            {
                List<Building> buildings = map.listerBuildings.allBuildingsColonist;
                for (int i = 0; i < buildings.Count; i++)
                {
                    Building b = buildings[i];
                    if (b == null || b.def == null) continue;
                    if (!names.Contains(b.def.defName)) continue;
                    if ((b.Position - pos).LengthHorizontalSquared <= r2) return true;
                }
            }

            List<string> tags = Props.terminalTags;
            if (tags != null && tags.Count > 0)
            {
                IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p == null || p.Faction != Faction.OfPlayer || p.apparel == null) continue;
                    if ((p.Position - pos).LengthHorizontalSquared > r2) continue;
                    List<Apparel> worn = p.apparel.WornApparel;
                    for (int j = 0; j < worn.Count; j++)
                    {
                        Apparel a = worn[j];
                        if (a == null || a.def == null || a.def.apparel == null || a.def.apparel.tags == null) continue;
                        List<string> aTags = a.def.apparel.tags;
                        for (int k = 0; k < aTags.Count; k++)
                        {
                            if (tags.Contains(aTags[k])) return true;
                        }
                    }
                }
            }
            return false;
        }
    }
}
