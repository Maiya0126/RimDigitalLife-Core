using System.Collections.Generic;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 旧版部署形态的终端信号组件。保留类名与属性仅用于旧存档兼容，不再检查终端范围，也不衰减耐久。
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
        public bool Linked => true;

        public override void CompTick()
        {
            // 终端信号约束已移除：部署形态装备永久维持，不再流失耐久。
        }
    }
}
