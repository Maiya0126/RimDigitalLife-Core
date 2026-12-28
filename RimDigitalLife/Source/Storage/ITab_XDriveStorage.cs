using RimWorld;
using UnityEngine;

namespace RimDigitalLife
{
    /// <summary>
    /// 云窖的检视页沿用原版存储页布局与高度（优先级 + 原版筛选树），
    /// 只在每帧结束后让 XDriveThingFilter 把不属于所选模组的项叉掉。
    /// 升级与带搜索的模组筛选统一放在云窖管理 gizmo 窗口中。
    /// </summary>
    public class ITab_XDriveStorage : ITab_Storage
    {
        public ITab_XDriveStorage()
        {
            labelKey = "TabStorage";
            tutorTag = "Storage";
            size = new Vector2(300f, 480f);
        }

        protected override void FillTab()
        {
            Building_DigitalVault vault = SelObject as Building_DigitalVault;
            if (vault != null && vault.settings != null && !(vault.settings.filter is XDriveThingFilter))
            {
                vault.InjectModFilter();
            }
            base.FillTab();
            if (vault?.settings?.filter is XDriveThingFilter xfilter)
            {
                xfilter.AfterUIFrame();
            }
        }
    }
}
