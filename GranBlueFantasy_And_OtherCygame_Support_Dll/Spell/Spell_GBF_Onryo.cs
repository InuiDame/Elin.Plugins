using System;
using System.Collections.Generic;
using BepInEx;
using GBF.Condition_GBF_Onryo;
using GBF.Modinfo;
using HarmonyLib;
using UnityEngine;

namespace GBF.spell.Spell_GBF_Onryo
{
    /// <summary>
    /// 怨鬼：自身获得 5 层怨鬼（无限持续）。播放 {alias}_effect 自定义特效。
    /// 数据行：Element id 170065 / alias GBF_SK_Onryo / type SpellGBF_Onryo / cooldown 9。
    /// </summary>
    internal class SpellGBF_Onryo : Spell
    {
        public override bool Perform()
        {
            try
            {
                Chara caster = Act.CC.Chara;
                if (caster == null)
                    return false;

                int power = caster.elements.GetOrCreateElement(base.source.id).GetPower(caster);

                // 播放自定义技能特效：Texture/{alias}_effect.png
                string effectName = $"{base.source.alias}_effect";
                try
                {
                    Act.TP.PlayEffect(effectName);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[Onryo] effect '{effectName}' failed: {ex.Message}");
                    try { Act.TP.PlayEffect("aura_heaven"); } catch { }
                }
                Act.CC.Chara.PlaySound("spell_ball", 1f, true);

                // 释放后获得 5 层怨鬼（无限持续）：先清掉旧实例，确保恰好 5 层
                ConGBFOnryo existing = caster.GetCondition<ConGBFOnryo>();
                if (existing != null)
                    existing.Kill();
                caster.AddCondition<ConGBFOnryo>(5, true);

                // 法术经验
                int spellExp = caster.elements.GetSpellExp(caster, base.act, 100);
                caster.ModExp(base.source.alias, spellExp);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Onryo] Perform error: " + ex);
            }
            return true;
        }

        public override bool CanAutofire => true;
        public override bool CanPressRepeat => true;
        public override bool CanRapidFire => true;
    }
}
