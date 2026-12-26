using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RimDigitalLife
{
    /// <summary>
    /// XDrive 专属过滤器：在原版 ThingFilter 之上叠加“按模组归档”限制。
    /// 挂钩点为虚方法 Allows(Thing)（双版本均 virtual），覆盖全部搬运/放置链路；
    /// 模组白名单为空 = 不过滤（收所有mod的货）。
    /// </summary>
    public class XDriveThingFilter : ThingFilter
    {
        /// <summary>允许的 ModContentPack 名称列表（空 = 全部允许）</summary>
        public List<string> allowedMods = new List<string>();

        /// <summary>宿主存储设置（注入时赋值，用于变更通知）</summary>
        public StorageSettings owner;

        public bool ModFilterActive => allowedMods.Count > 0;

        public override bool Allows(Thing t)
        {
            if (t != null && !ModAllows(t.def))
            {
                return false;
            }
            return base.Allows(t);
        }

        /// <summary>按 def 判定是否被 mod 白名单放行（核心/DLC 内容 modContentPack 为 null 时按“核心游戏”兜底）</summary>
        public bool ModAllows(ThingDef def)
        {
            if (!ModFilterActive) return true;
            if (def == null) return false;
            ModContentPack pack = def.modContentPack;
            string packName = pack != null ? pack.Name : "RDL_XDrive_CoreGame".Translate().Resolve();
            return allowedMods.Contains(packName);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref allowedMods, "xdriveAllowedMods", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && allowedMods == null)
            {
                allowedMods = new List<string>();
            }
        }

        /// <summary>同步白名单（UI 调用），变更后通知存储设置重算</summary>
        public void SetAllowedMods(List<string> mods)
        {
            allowedMods = mods != null ? mods.Distinct().ToList() : new List<string>();
            // 原版搬运链每次实时调 filter.Allows，白名单即时生效，无需缓存失效通知
        }
    }
}
