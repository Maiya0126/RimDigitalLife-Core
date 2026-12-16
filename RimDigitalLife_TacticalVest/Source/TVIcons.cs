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

        private static Texture2D Load(string path, Texture2D fallback)
        {
            Texture2D tex = ContentFinder<Texture2D>.Get(path, false);
            return tex != null ? tex : fallback;
        }
    }
}
