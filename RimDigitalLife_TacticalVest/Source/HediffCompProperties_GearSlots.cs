using System.Collections.Generic;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_GearSlots : HediffCompProperties
    {
        public int slotCount = 4;

        /// <summary>允许装入的装备分类，留空表示不限制。</summary>
        public List<string> allowedCategories = new List<string>();

        public HediffCompProperties_GearSlots()
        {
            compClass = typeof(HediffComp_GearSlots);
        }
    }
}
