using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>本模组 gizmo 图标的统一入口，缺图时回退原版命令图标。</summary>
    public static class TVIcons
    {
        private static Texture2D equip;
        private static Texture2D unequip;
        private static Texture2D deploy;
        private static Texture2D recall;
        private static Texture2D benchRepairColonists;
        private static Texture2D benchRepairVisitors;
        private static Texture2D benchOpenPresets;
        private static Texture2D benchStoreKits;
        private static Texture2D benchTakeKit;
        private static readonly Dictionary<string, Texture2D> IconCache = new Dictionary<string, Texture2D>();

        public static Texture2D Equip
        {
            get
            {
                if (equip == null) equip = Load("TV/TV_Gizmo_Equip", TexCommand.Attack);
                return equip;
            }
        }

        public static Texture2D Unequip
        {
            get
            {
                if (unequip == null) unequip = Load("TV/TV_Gizmo_Unequip", TexCommand.DropCarriedPawn);
                return unequip;
            }
        }

        public static Texture2D Deploy
        {
            get
            {
                if (deploy == null) deploy = Load("TV/TV_Gizmo_Deploy", TexCommand.Attack);
                return deploy;
            }
        }

        public static Texture2D Recall
        {
            get
            {
                if (recall == null) recall = Load("TV/TV_Gizmo_Recall", TexCommand.DropCarriedPawn);
                return recall;
            }
        }

        public static Texture2D BenchRepairColonists
        {
            get
            {
                if (benchRepairColonists == null) benchRepairColonists = Load("TV/TV_Gizmo_Bench_RepairColonists", TexCommand.Attack);
                return benchRepairColonists;
            }
        }

        public static Texture2D BenchRepairVisitors
        {
            get
            {
                if (benchRepairVisitors == null) benchRepairVisitors = Load("TV/TV_Gizmo_Bench_RepairVisitors", TexCommand.Attack);
                return benchRepairVisitors;
            }
        }

        public static Texture2D BenchOpenPresets
        {
            get
            {
                if (benchOpenPresets == null) benchOpenPresets = Load("TV/TV_Gizmo_Bench_OpenPresets", TexCommand.Attack);
                return benchOpenPresets;
            }
        }

        public static Texture2D BenchStoreKits
        {
            get
            {
                if (benchStoreKits == null) benchStoreKits = Load("TV/TV_Gizmo_Bench_StoreKits", TexCommand.DropCarriedPawn);
                return benchStoreKits;
            }
        }

        public static Texture2D BenchTakeKit
        {
            get
            {
                if (benchTakeKit == null) benchTakeKit = Load("TV/TV_Gizmo_Bench_TakeKit", TexCommand.DropCarriedPawn);
                return benchTakeKit;
            }
        }

        /// <summary>按当前穿戴的背心或包被贴图返回槽位窗口图标，找不到时回退默认图标。</summary>
        public static Texture2D IconFor(Pawn pawn)
        {
            if (pawn != null && pawn.apparel != null)
            {
                List<Apparel> worn = pawn.apparel.WornApparel;
                if (worn != null)
                {
                    for (int i = 0; i < worn.Count; i++)
                    {
                        Apparel apparel = worn[i];
                        if (apparel == null || apparel.def == null) continue;
                        if (apparel.TryGetComp<ThingComp_GearVest>() == null) continue;
                        Texture2D tex = TextureForDef(apparel.def);
                        if (tex != null) return tex;
                    }
                }
            }
            return Equip;
        }

        private static Texture2D TextureForDef(ThingDef def)
        {
            if (def == null || def.graphicData == null) return null;
            string path = def.graphicData.texPath;
            if (string.IsNullOrEmpty(path)) return null;
            Texture2D cached;
            if (IconCache.TryGetValue(path, out cached)) return cached;
            Texture2D tex = ContentFinder<Texture2D>.Get(path, false);
            IconCache[path] = tex;
            return tex;
        }

        private static Texture2D Load(string path, Texture2D fallback)
        {
            Texture2D tex = ContentFinder<Texture2D>.Get(path, false);
            return tex != null ? tex : fallback;
        }
    }
}
