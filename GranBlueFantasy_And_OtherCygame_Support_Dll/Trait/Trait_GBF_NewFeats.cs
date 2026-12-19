using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using GBF.Condition_GBF_NewFeats;
using GBF.Condition_GBF_Onryo;
using GBF.Modinfo;
using HarmonyLib;
using UnityEngine;

namespace GBF.feat.Feat_GBF_NewFeats
{
    /// <summary>两个新特长的 Element id（由表绑定为角色身上的元素）。</summary>
    public static class GBFFeatElements
    {
        public const int YouenExorcist = 170068; // 妖宴的除灵师
        public const int KikiShenran = 170069;   // 鬼气森然
    }

    /// <summary>记录本回合进行过攻击行动的角色，回合结束时消费。</summary>
    public static class GBFActionTracker
    {
        private static readonly HashSet<Chara> _attacked = new HashSet<Chara>();

        public static void Mark(Chara c)
        {
            if (c == null)
                return;
            lock (_attacked)
            {
                _attacked.Add(c);
            }
        }

        public static bool Consume(Chara c)
        {
            if (c == null)
                return false;
            lock (_attacked)
            {
                return _attacked.Remove(c);
            }
        }
    }

    /// <summary>妖宴的除灵师：回合结束时若攻击过则失去 1 层怨鬼；无怨鬼时命中 -40%。</summary>
    internal class FeatYouenExorcist : Feat
    {
        public override Sprite GetIcon(string suffix = "")
        {
            return SpriteSheet.Get(source.alias);
        }
    }

    /// <summary>鬼气森然：有怨鬼时队友防御 +50%；无怨鬼时刷新技能冷却。</summary>
    internal class FeatKikiShenran : Feat
    {
        public override Sprite GetIcon(string suffix = "")
        {
            return SpriteSheet.Get(source.alias);
        }
    }

    // ---------- 攻击行动记录 ----------

    [HarmonyPatch(typeof(ActMelee), "Attack")]
    internal static class GBFMeleeAttackTracker
    {
        internal static void Postfix(bool __result)
        {
            if (!__result || Act.CC == null)
                return;
            Chara? actor = Act.CC.Chara;
            if (actor != null)
                GBFActionTracker.Mark(actor);
        }
    }

    [HarmonyPatch(typeof(AttackProcess), "Perform")]
    internal static class GBFAttackProcessTracker
    {
        internal static void Postfix(AttackProcess __instance, int count, bool __result)
        {
            if (count == 0 && __result && __instance != null)
                GBFActionTracker.Mark(__instance.CC);
        }
    }

    [HarmonyPatch(typeof(Chara), "UseAbility", new Type[] { typeof(Act), typeof(Card), typeof(Point), typeof(bool) })]
    internal static class GBFUseAbilityTracker
    {
        internal static void Postfix(Chara __instance, bool __result)
        {
            if (__result)
                GBFActionTracker.Mark(__instance);
        }
    }

    // ---------- 回合结束处理 ----------

    [HarmonyPatch(typeof(Chara), "Tick")]
    public static class GBFNewFeatTickPatch
    {
        public static void Postfix(Chara __instance)
        {
            if (__instance == null || !__instance.IsAliveInCurrentZone)
                return;

            try
            {
                ConGBFOnryo onryo = __instance.GetCondition<ConGBFOnryo>();
                bool hasOnryo = onryo != null && onryo.value > 0;

                // 妖宴的除灵师
                if (__instance.HasElement(GBFFeatElements.YouenExorcist))
                {
                    if (GBFActionTracker.Consume(__instance) && hasOnryo && onryo != null)
                    {
                        onryo.Mod(-1);
                        // 层数归零后移除状态，确保“不处于怨鬼”判定准确
                        if (onryo.value <= 0)
                        {
                            onryo.Kill();
                            hasOnryo = false;
                        }
                    }

                    if (hasOnryo)
                        __instance.RemoveCondition<ConYouenMiss>();
                    else if (!__instance.HasCondition<ConYouenMiss>())
                        __instance.AddCondition<ConYouenMiss>(2, true);
                }

                // 鬼气森然
                if (__instance.HasElement(GBFFeatElements.KikiShenran))
                {
                    if (hasOnryo)
                    {
                        foreach (Chara ally in __instance.pos.ListCharasInRadius(
                            __instance, 60,
                            c => c != null && c != __instance && !c.IsHostile(__instance)))
                        {
                            ally.AddCondition<ConKikiDefense>(2, true);
                        }
                    }
                    else
                    {
                        ClearAllCooldowns(__instance);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[GBFFeat] Chara.Tick error: " + ex);
            }
        }

        private static void ClearAllCooldowns(Chara who)
        {
            if (who == null || who._cooldowns == null || who._cooldowns.Count == 0)
                return;
            who._cooldowns.Clear();
            who._cooldowns = null;
        }
    }
}
