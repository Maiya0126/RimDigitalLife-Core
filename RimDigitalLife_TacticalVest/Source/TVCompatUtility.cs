using System;
using System.Reflection;
using RimWorld;
using Verse;

namespace RimDigitalLife.TacticalVest
{
    /// <summary>
    /// 与 RimPay、QuantumNet 的软联动入口。仅通过反射和模组 ID 检测，未安装时静默降级，不增加编译期依赖。
    /// </summary>
    public static class TVCompatUtility
    {
        private static bool rimPayInit;
        private static bool rimPayAvailable;
        private static Type rimPayCompType;
        private static MethodInfo rimPayGetBalance;
        private static MethodInfo rimPayModifyBalance;
        private static MethodInfo rimPayModifyTreasury;

        private static bool quantumInit;
        private static bool quantumAvailable;
        private static Type quantumCompType;
        private static MethodInfo quantumHasCoverage;

        public static bool RimPayAvailable
        {
            get
            {
                EnsureRimPay();
                return rimPayAvailable;
            }
        }

        public static bool QuantumNetAvailable
        {
            get
            {
                EnsureQuantum();
                return quantumAvailable;
            }
        }

        private static void EnsureRimPay()
        {
            if (rimPayInit) return;
            rimPayInit = true;
            try
            {
                if (ModLister.GetActiveModWithIdentifier("maiya.RimDigitalLife.RimPay") == null) return;
                Assembly asm = Assembly.Load("RimDigitalLife_RimPay");
                if (asm == null) return;
                rimPayCompType = asm.GetType("RimDigitalLife_RimPay.GameComponent_RimPay");
                if (rimPayCompType == null) return;
                rimPayGetBalance = rimPayCompType.GetMethod("GetBalance", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(Pawn) }, null);
                rimPayModifyBalance = rimPayCompType.GetMethod("ModifyBalance", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(Pawn), typeof(int), typeof(string) }, null);
                rimPayModifyTreasury = rimPayCompType.GetMethod("ModifyTreasury", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(int), typeof(string) }, null);
                rimPayAvailable = rimPayGetBalance != null && rimPayModifyBalance != null;
            }
            catch (Exception ex)
            {
                Log.Warning("[TacticalVest] RimPay soft-link init failed: " + ex.Message);
            }
        }

        private static void EnsureQuantum()
        {
            if (quantumInit) return;
            quantumInit = true;
            try
            {
                if (ModLister.GetActiveModWithIdentifier("maiya.RimDigitalLife.QuantumNet") == null) return;
                Assembly asm = Assembly.Load("RimDigitalLife_QuantumNet");
                if (asm == null) return;
                quantumCompType = asm.GetType("RimDigitalLife_QuantumNet.GameComponent_QuantumNet");
                if (quantumCompType == null) return;
                quantumHasCoverage = quantumCompType.GetMethod("HasNetworkCoverage", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(Map) }, null);
                quantumAvailable = quantumHasCoverage != null;
            }
            catch (Exception ex)
            {
                Log.Warning("[TacticalVest] QuantumNet soft-link init failed: " + ex.Message);
            }
        }

        private static object GetRimPayComp()
        {
            if (!RimPayAvailable || Current.Game == null) return null;
            return Current.Game.GetComponent(rimPayCompType);
        }

        public static int GetRimPayBalance(Pawn pawn)
        {
            if (pawn == null) return 0;
            object comp = GetRimPayComp();
            if (comp == null) return 0;
            try
            {
                return (int)rimPayGetBalance.Invoke(comp, new object[] { pawn });
            }
            catch (Exception ex)
            {
                Log.Warning("[TacticalVest] RimPay GetBalance failed: " + ex.Message);
                return 0;
            }
        }

        public static bool TryModifyRimPay(Pawn pawn, int delta, string reason)
        {
            if (pawn == null) return false;
            object comp = GetRimPayComp();
            if (comp == null) return false;
            try
            {
                rimPayModifyBalance.Invoke(comp, new object[] { pawn, delta, reason ?? string.Empty });
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning("[TacticalVest] RimPay ModifyBalance failed: " + ex.Message);
                return false;
            }
        }

        /// <summary>把访客支付的金额记入殖民地 RimPay 云金库。</summary>
        public static void TryCreditTreasury(int amount, string reason)
        {
            if (amount <= 0) return;
            if (!RimPayAvailable || rimPayModifyTreasury == null) return;
            object comp = GetRimPayComp();
            if (comp == null) return;
            try
            {
                rimPayModifyTreasury.Invoke(comp, new object[] { amount, reason ?? string.Empty });
            }
            catch (Exception ex)
            {
                Log.Warning("[TacticalVest] RimPay ModifyTreasury failed: " + ex.Message);
            }
        }

        /// <summary>优先通过 RimPay 扣款；未启用 RimPay 时回退为扣除访客随身银币。</summary>
        public static bool TryChargeVisitor(Pawn pawn, int cost, string reason)
        {
            if (cost <= 0) return true;
            if (pawn == null) return false;
            if (RimPayAvailable)
            {
                if (GetRimPayBalance(pawn) < cost) return false;
                if (!TryModifyRimPay(pawn, -cost, reason)) return false;
                TryCreditTreasury(cost, reason);
                return true;
            }
            int have = 0;
            if (pawn.inventory != null && pawn.inventory.innerContainer != null)
            {
                for (int i = 0; i < pawn.inventory.innerContainer.Count; i++)
                {
                    Thing t = pawn.inventory.innerContainer[i];
                    if (t != null && t.def == ThingDefOf.Silver) have += t.stackCount;
                }
            }
            if (have < cost) return false;
            int remain = cost;
            if (pawn.inventory != null && pawn.inventory.innerContainer != null)
            {
                for (int i = pawn.inventory.innerContainer.Count - 1; i >= 0 && remain > 0; i--)
                {
                    Thing t = pawn.inventory.innerContainer[i];
                    if (t == null || t.def != ThingDefOf.Silver) continue;
                    int take = Math.Min(remain, t.stackCount);
                    t.stackCount -= take;
                    remain -= take;
                    if (t.stackCount <= 0) t.Destroy(DestroyMode.Vanish);
                }
            }
            return remain <= 0;
        }

        /// <summary>整备台所在位置是否处于 QuantumNet 网络覆盖范围内。</summary>
        public static bool HasQuantumNetworkCoverage(Map map)
        {
            if (map == null) return false;
            if (!QuantumNetAvailable) return false;
            try
            {
                object instance = null;
                FieldInfo instanceField = quantumCompType.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                if (instanceField != null) instance = instanceField.GetValue(null);
                if (instance == null && Current.Game != null) instance = Current.Game.GetComponent(quantumCompType);
                if (instance == null) return false;
                return (bool)quantumHasCoverage.Invoke(instance, new object[] { map });
            }
            catch (Exception ex)
            {
                Log.Warning("[TacticalVest] QuantumNet coverage check failed: " + ex.Message);
                return false;
            }
        }
    }
}
