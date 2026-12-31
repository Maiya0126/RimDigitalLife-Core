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

    /// <summary>每个殖民者最多保存三套个人悬浮装备配装方案，另有最多三套全殖民地共享的通用方案，随游戏存档保存。</summary>
    public class GameComponent_TVGearPresets : GameComponent
    {
        public const int MaxPresets = 3;
        public const int MaxGlobalPresets = 3;

        public List<PawnGearPresetRecord> records = new List<PawnGearPresetRecord>();
        public List<GearPreset> globalPresets = new List<GearPreset>();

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
            Scribe_Collections.Look(ref globalPresets, "TV_globalGearPresets", LookMode.Deep);
            if (globalPresets == null) globalPresets = new List<GearPreset>();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                for (int i = records.Count - 1; i >= 0; i--)
                {
                    if (records[i] == null) records.RemoveAt(i);
                }
                while (globalPresets.Count < MaxGlobalPresets) globalPresets.Add(null);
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

        public GearPreset GetGlobalPreset(int index)
        {
            if (index < 0 || index >= MaxGlobalPresets) return null;
            while (globalPresets.Count <= index) globalPresets.Add(null);
            return globalPresets[index];
        }

        private static GearPreset BuildPreset(HediffComp_GearSlots comp)
        {
            comp.EnsureSlots();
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
            return preset;
        }

        public void SaveCurrent(Pawn pawn, HediffComp_GearSlots comp, int index)
        {
            if (pawn == null || comp == null || index < 0 || index >= MaxPresets) return;
            PawnGearPresetRecord record = GetRecord(pawn.thingIDNumber, true);
            while (record.presets.Count < MaxPresets) record.presets.Add(null);
            record.presets[index] = BuildPreset(comp);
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
            ApplyPresetCore(pawn, comp, preset, index, "TV_PresetApplied", "TV_PresetMissing");
        }

        public void SaveGlobalPreset(Pawn pawn, HediffComp_GearSlots comp, int index)
        {
            if (pawn == null || comp == null || index < 0 || index >= MaxGlobalPresets) return;
            while (globalPresets.Count < MaxGlobalPresets) globalPresets.Add(null);
            globalPresets[index] = BuildPreset(comp);
            Messages.Message("TV_GlobalPresetSaved".Translate(index + 1), MessageTypeDefOf.NeutralEvent, false);
        }

        public void DeleteGlobalPreset(int index)
        {
            if (index < 0 || index >= MaxGlobalPresets) return;
            while (globalPresets.Count <= index) globalPresets.Add(null);
            globalPresets[index] = null;
            Messages.Message("TV_GlobalPresetDeleted".Translate(index + 1), MessageTypeDefOf.NeutralEvent, false);
        }

        public void ApplyGlobalPreset(Pawn pawn, HediffComp_GearSlots comp, int index)
        {
            if (pawn == null || comp == null) return;
            GearPreset preset = GetGlobalPreset(index);
            if (preset == null) return;
            ApplyPresetCore(pawn, comp, preset, index, "TV_GlobalPresetApplied", "TV_GlobalPresetMissing");
        }

        private static void ApplyPresetCore(Pawn pawn, HediffComp_GearSlots comp, GearPreset preset, int index, string appliedKey, string missingKey)
        {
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
                Messages.Message(appliedKey.Translate(index + 1), MessageTypeDefOf.PositiveEvent, false);
            }
            else
            {
                Messages.Message(missingKey.Translate(index + 1, string.Join(", ", missing.ToArray())), MessageTypeDefOf.CautionInput, false);
            }
        }
    }
}
