using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using GBF.Condition_GBF_Jinjin;
using GBF.Modinfo;
using HarmonyLib;
using UnityEngine;

namespace GBF.spell.Spell_GBF_Jinjin
{
    /// <summary>
    /// 净刃：对敌方随机进行 12 次攻击；对敌方全体施加 3 回合防御 -50%；
    /// 并驱散每个敌人 1 个强化状态。播放 {alias}_effect 自定义特效。
    /// 数据行：Element id 170066 / alias GBF_SK_Jinjin / type SpellGBF_Jinjin / cooldown 7。
    /// </summary>
    internal class SpellGBF_Jinjin : Spell
    {
        private const int AttackCount = 12;
        private const int DebuffTurns = 3;

        public override bool Perform()
        {
            try
            {
                Chara caster = Act.CC.Chara;
                if (caster == null)
                    return false;

                int power = caster.elements.GetOrCreateElement(base.source.id).GetPower(caster);
                string effectName = $"{base.source.alias}_effect";

                // 播放自定义技能特效
                try
                {
                    Act.TP.PlayEffect(effectName);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[Jinjin] effect '{effectName}' failed: {ex.Message}");
                    try { Act.TP.PlayEffect("Element/ball_Fire"); } catch { }
                }
                Act.CC.Chara.PlaySound("spell_ball", 1f, true);

                // 收集当前敌对目标（大半径覆盖当前场景）
                List<Chara> enemies = Act.CC.pos
                    .ListCharasInRadius(caster, 60, c => c != null && c.IsAliveInCurrentZone && c.IsHostile())
                    .ToList();

                if (enemies.Count == 0)
                    return true;

                Element element = Element.Create(
                    base.source.aliasRef.IsEmpty(caster.MainElement.source.aliasRef),
                    power / 10);
                Dice dice = Dice.Create(base.source.alias, power, caster, base.act) ?? new Dice(power, power);

                // 随机 12 次攻击
                for (int i = 0; i < AttackCount; i++)
                {
                    if (enemies.Count == 0)
                        break;
                    Chara target = enemies[EClass.rnd(enemies.Count)];
                    if (target == null || !target.IsAliveInCurrentZone)
                        continue;

                    long damage = Math.Max(1L, dice.Roll());
                    target.DamageHP(damage, element.id, power, AttackSource.None, caster, true, null, target);

                    // 每次命中播放一次小型自定义特效
                    try { target.pos.PlayEffect(effectName); } catch { }
                }

                // 全体施加 3 回合防御 -50%，并驱散 1 个强化状态
                foreach (Chara enemy in enemies)
                {
                    if (enemy == null || !enemy.IsAliveInCurrentZone)
                        continue;

                    enemy.AddCondition<ConGBFJinjin>(DebuffTurns, true);
                    DispelOneBuff(enemy);
                }

                int spellExp = caster.elements.GetSpellExp(caster, base.act, 100);
                caster.ModExp(base.source.alias, spellExp);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Jinjin] Perform error: " + ex);
            }
            return true;
        }

        /// <summary>驱散目标身上 1 个强化状态（Buff）。</summary>
        private static void DispelOneBuff(Chara target)
        {
            if (target == null || target.conditions == null)
                return;

            foreach (Condition cond in target.conditions.ToList())
            {
                if (cond != null && cond.Type == ConditionType.Buff)
                {
                    cond.Kill();
                    break;
                }
            }
        }

        public override bool CanAutofire => true;
        public override bool CanPressRepeat => true;
        public override bool CanRapidFire => true;
    }
}
