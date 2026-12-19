using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using GBF.Modinfo;
using HarmonyLib;
using UnityEngine;

namespace GBF.Condition_GBF_Onryo
{
    /// <summary>
    /// 怨鬼：无限持续的层数型增益。
    /// value 表示层数（释放怨鬼技能时获得 5 层）。
    /// 每层使造成的伤害 +50%，并使攻击附带 3 段追加攻击（追击逻辑见 Condition_Attack_Count_Increase.cs）。
    /// </summary>
    public class ConGBFOnryo : Timebuff
    {
        // 层数本身即是强度，不允许多个独立实例
        public override bool AllowMultipleInstance => false;
        public override bool SyncRide => true;
        public override bool CanManualRemove => true;
        public override int GetPhase() => 0;

        // 无限持续：Tick 不递减，也不自然死亡
        public override void Tick()
        {
        }

        public override BaseNotification CreateNotification()
        {
            return new NotificationBuff { condition = this };
        }

        public override void OnWriteNote(List<string> list)
        {
            int stacks = Math.Max(0, value);
            list.Add($"<color=red>怨鬼 {stacks} 层</color>");
            list.Add($"<color=red>伤害 +{stacks * 50}%（每层 +50%）</color>");
            list.Add("<color=red>攻击时追加 3 段攻击</color>");
        }

        /// <summary>伤害倍率：1 + 0.5 * 层数。5 层时为 3.5 倍。</summary>
        public float DamageMultiplier => 1f + Math.Max(0, value) * 0.5f;

        /// <summary>供攻击回数补丁读取的追加攻击段数。</summary>
        public virtual int ExtraAttacks => 3;
    }

    /// <summary>
    /// 在原始伤害计算完成后乘以怨鬼层数加成。
    /// 与 ConSK2615 的暴击增伤写法一致，但作用于所有伤害而非仅暴击。
    /// </summary>
    [HarmonyPatch(typeof(AttackProcess), nameof(AttackProcess.GetRawDamage))]
    internal static class Patch_Onryo_GetRawDamage
    {
        internal static void Postfix(bool crit, AttackProcess __instance, ref long __result)
        {
            try
            {
                Chara cc = __instance.CC;
                if (cc == null)
                    return;

                ConGBFOnryo cond = cc.GetCondition<ConGBFOnryo>();
                if (cond == null || cond.value <= 0 || __result <= 0)
                    return;

                __result = (long)Math.Floor(__result * cond.DamageMultiplier);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Onryo] GetRawDamage patch error: " + ex.Message);
            }
        }
    }
}
