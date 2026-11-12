using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace DDZChallenge
{
    /// <summary>
    /// 斗地主进行中屏蔽玩家（PC）的移动：Elin 的点击 / 跟随 / 键盘移动最终都汇聚到
    /// Chara.TryMove(Point, bool)（AI_Goto、TryMoveTowards、ManualMove 均经此入口），
    /// 因此对该虚方法打前缀补丁，仅在“棋盘打开且移动对象正是 PC”时跳过原方法
    /// （返回 default(MoveResult)=Fail），使 PC 原地不动；对 NPC / 队友完全无影响。
    /// 用反射定位方法，避免直接引用 Elin 内部类型带来的签名不匹配。
    /// </summary>
    internal static class DDZMoveBlock
    {
        internal static void Install(Harmony harmony)
        {
            try
            {
                var tChara = typeof(Chara);
                // TryMove(Point, bool) 才是移动统一入口（区别于 TryMove(int) 等重载）
                var m = tChara.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(x => x.Name == "TryMove"
                                      && x.GetParameters().Length == 2
                                      && x.GetParameters()[0].ParameterType.Name == "Point"
                                      && x.GetParameters()[1].ParameterType == typeof(bool));
                if (m == null) { DDZChallengePlugin.Warn("DDZMoveBlock", new Exception("TryMove(Point,bool) not found")); return; }

                var prefix = new HarmonyMethod(typeof(DDZMoveBlock).GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic));
                harmony.Patch(m, prefix, null, null);
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZMoveBlock.Install", ex); }
        }

        // 返回 false => 跳过原方法，TryMove 返回 default(MoveResult)=Fail，PC 不移动
        private static bool Prefix(Chara __instance)
        {
            try
            {
                if (DDZBoard.IsOpen && __instance != null && EClass.pc != null && __instance == EClass.pc)
                    return false;
            }
            catch { }
            return true;
        }
    }
}
