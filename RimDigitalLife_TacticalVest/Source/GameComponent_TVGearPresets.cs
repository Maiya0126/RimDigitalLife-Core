using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    public class GearPresetSlot : IExposable
    {
        public HediffDef hediffDef;
        public QualityCategory quality = QualityCategory.Normal;
        public ThingDef stuff;

        public void ExposeData()
        {
            Scribe_Defs.Look(ref hediffDef, "TV_presetHediff");
            Scribe_Values.Look(ref quality, "TV_presetQuality", QualityCategory.Normal);
            Scribe_Defs.Look(ref stuff, "TV_presetStuff");
        }
    }

    public class GearPreset : IExposable
    {
        public List<GearPresetSlot> slots = new List<GearPresetSlot>();

        public void ExposeData()
        {
            Scribe_Collections.Look(ref slots, "TV_presetSlots", LookMode.Deep);
            if (slots == null) slots = new List<GearPresetSlot>();
        }
    }

    public class PawnGearPresetRecord : IExposable
    {
        public int pawnId;
        public List<GearPreset> presets = new List<GearPreset>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref pawnId, "TV_pawnId", 0);
            Scribe_Collections.Look(ref presets, "TV_presets", LookMode.Deep);
            if (presets == null) presets = new List<GearPreset>();
        }
    }

    /// <summary>每个殖民者最多保存三套悬浮装备配装方案，随游戏存档保存。</summary>
    public class GameComponent_TVGearPresets : GameComponent
    {
        public const int MaxPresets = 3;

        public List<PawnGearPresetRecord> records = new List<PawnGearPresetRecord>();

        public GameComponent_TVGearPresets(Game game)
        {
        }

        public static GameComponent_TVGearPresets Instance
        {
            get
            {
                if (Current.Game == null) return null;
                return Current.Game.GetComponent<GameComponent_TVGearPresets>();
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref records, "TV_pawnGearPresets", LookMode.Deep);
            if (records == null) records = new List<PawnGearPresetRecord>();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                for (int i = records.Count - 1; i >= 0; i--)
                {
                    if (records[i] == null) records.RemoveAt(i);
                }
            }
        }

        private PawnGearPresetRecord GetRecord(int pawnId, bool create)
        {
            for (int i = 0; i < records.Count; i++)
            {
                PawnGearPresetRecord record = records[i];
                if (record != null && record.pawnId == pawnId) return record;
            }
            if (!create) return null;
            PawnGearPresetRecord created = new PawnGearPresetRecord { pawnId = pawnId };
            records.Add(created);
            return created;
        }

        public GearPreset GetPreset(Pawn pawn, int index)
        {
            if (pawn == null || index < 0 || index >= MaxPresets) return null;
            PawnGearPresetRecord record = GetRecord(pawn.thingIDNumber, false);
            if (record == null || record.presets == null || index >= record.presets.Count) return null;
            return record.presets[index];
        }

        public void SaveCurrent(Pawn pawn, HediffComp_GearSlots comp, int index)
        {
            if (pawn == null || comp == null || index < 0 || index >= MaxPresets) return;
            comp.EnsureSlots();
            PawnGearPresetRecord record = GetRecord(pawn.thingIDNumber, true);
            while (record.presets.Count < MaxPresets) record.presets.Add(null);

            GearPreset preset = new GearPreset();
            for (int i = 0; i < comp.slots.Count; i++)
            {
                GearSlot slot = comp.slots[i];
                GearPresetSlot ps = new GearPresetSlot();
                Hediff hediff = slot != null ? slot.EquipHediff : null;
                if (hediff != null)
                {
                    ps.hediffDef = hediff.def;
                    HediffComp_TVGearQuality quality = HediffUtility.TryGetComp<HediffComp_TVGearQuality>(hediff);
                    if (quality != null)
                    {
                        ps.quality = quality.quality;
                        ps.stuff = quality.stuff;
                    }
                }
                preset.slots.Add(ps);
            }
            record.presets[index] = preset;
            Messages.Message("TV_PresetSaved".Translate(index + 1), MessageTypeDefOf.NeutralEvent, false);
        }

        public void DeletePreset(Pawn pawn, int index)
        {
            if (pawn == null || index < 0 || index >= MaxPresets) return;
            PawnGearPresetRecord record = GetRecord(pawn.thingIDNumber, false);
            if (record == null || record.presets == null || index >= record.presets.Count) return;
            record.presets[index] = null;
            Messages.Message("TV_PresetDeleted".Translate(index + 1), MessageTypeDefOf.NeutralEvent, false);
        }

        public void ApplyPreset(Pawn pawn, HediffComp_GearSlots comp, int index)
        {
            if (pawn == null || comp == null) return;
            GearPreset preset = GetPreset(pawn, index);
            if (preset == null) return;
            comp.EnsureSlots();
            List<string> missing = new List<string>();
            int count = Mathf.Min(preset.slots.Count, comp.slots.Count);
            for (int i = 0; i < count; i++)
            {
                GearSlot slot = comp.slots[i];
                GearPresetSlot ps = preset.slots[i];
                if (slot == null) continue;
                if (ps == null || ps.hediffDef == null)
                {
                    if (!slot.IsEmpty) GearEquipUtility.Unequip(pawn, slot, true);
                    continue;
                }
                if (slot.EquipHediff != null && slot.EquipHediff.def == ps.hediffDef) continue;
                ThingDef itemDef = TVGearRegistry.ItemFor(ps.hediffDef);
                string label = itemDef != null ? itemDef.label : ps.hediffDef.label;
                if (itemDef == null || !comp.CategoryAllowed(ps.hediffDef) || !GearEquipUtility.HasPresetSource(pawn, itemDef))
                {
                    missing.Add(label);
                    continue;
                }
                if (!slot.IsEmpty) GearEquipUtility.Unequip(pawn, slot, true);
                if (!GearEquipUtility.EquipPresetItem(pawn, slot, itemDef))
                {
                    missing.Add(label);
                }
            }
            if (missing.Count == 0)
            {
                Messages.Message("TV_PresetApplied".Translate(index + 1), MessageTypeDefOf.PositiveEvent, false);
            }
            else
            {
                Messages.Message("TV_PresetMissing".Translate(index + 1, string.Join(", ", missing.ToArray())), MessageTypeDefOf.CautionInput, false);
            }
        }
    }
}
