using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class HediffCompProperties_GearSlots : HediffCompProperties
    {
        public int slotCount = 4;

        public HediffCompProperties_GearSlots()
        {
            compClass = typeof(HediffComp_GearSlots);
        }
    }
}
