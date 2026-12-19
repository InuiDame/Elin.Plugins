using System;
using System.Collections.Generic;
using BepInEx;
using GBF.Modinfo;
using HarmonyLib;
using UnityEngine;

namespace GBF.spell.Spell_GBF_SoulSearch
{
    /// <summary>
    /// 搜魂：刷新自身其他技能的冷却（不附加任何属性强化），并播放 {alias}_effect 自定义特效。
    /// 数据行：Element id 170067 / alias GBF_SK_SoulSearch / type SpellGBF_SoulSearch / cooldown 4。
    /// </summary>
    internal class SpellGBF_SoulSearch : Spell
    {
        public override bool Perform()
        {
            try
            {
                Chara caster = Act.CC.Chara;
                if (caster == null)
                    return false;

                // 播放自定义技能特效
                string effectName = $"{base.source.alias}_effect";
                try
                {
                    Act.TP.PlayEffect(effectName);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[SoulSearch] effect '{effectName}' failed: {ex.Message}");
                    try { Act.TP.PlayEffect("aura_heaven"); } catch { }
                }
                Act.CC.Chara.PlaySound("spell_ball", 1f, true);

                // 刷新其他技能冷却：保留自身技能（如果存在）的冷却项
                ClearOtherCooldowns(caster, base.source.id);

                int spellExp = caster.elements.GetSpellExp(caster, base.act, 100);
                caster.ModExp(base.source.alias, spellExp);
            }
            catch (Exception ex)
            {
                Debug.LogError("[SoulSearch] Perform error: " + ex);
            }
            return true;
        }

        /// <summary>移除除指定技能 id 之外的所有冷却项。</summary>
        private static void ClearOtherCooldowns(Chara who, int keepSkillId)
        {
            if (who == null || who._cooldowns == null || who._cooldowns.Count == 0)
                return;

            for (int i = who._cooldowns.Count - 1; i >= 0; i--)
            {
                if (who._cooldowns[i] / 1000 != keepSkillId)
                    who._cooldowns.RemoveAt(i);
            }

            if (who._cooldowns.Count == 0)
                who._cooldowns = null;
        }

        public override bool CanAutofire => true;
        public override bool CanPressRepeat => true;
        public override bool CanRapidFire => true;
    }
}
