using System;
using System.Linq;
using HarmonyLib;

namespace DDZChallenge
{
    /// <summary>
    /// 让“斗地主挑战”出现在游戏内互动 / 全动作菜单中（对准角色按 R / 全动作键弹出的菜单）。
    ///
    /// 说明：Elin 的基础互动菜单由 <see cref="ActPlan"/> 构建，右键是“攻击”动作（无法安全改为斗地主），
    /// 而之前补丁所针对的 LayerInteraction 在基础游戏中并不会被调用，因此真正的注入点是
    /// ActPlan.ShowContextMenu —— 在它渲染按钮前，把自定义动作追加进 this.list 即可。
    /// </summary>
    [HarmonyPatch(typeof(ActPlan), "ShowContextMenu")]
    public class PatchActPlanShowContextMenu
    {
        [HarmonyPrefix]
        public static void Prefix(ActPlan __instance)
        {
            try
            {
                if (DDZGame.Active) return;                       // 对局进行中不重复添加

                Chara t = EClass.scene?.mouseTarget?.TargetChara;
                if (t == null || t == EClass.pc) return;
                if (!DDZGame.CanChallenge(t)) return;

                // 去重：list 中已存在本 Mod 的动作则跳过
                if (__instance.list.Any(i => i.act is DDZAct)) return;

                var act = new DDZAct(() =>
                {
                    DDZGame.Challenge(t);
                    return false;   // 不结束回合，避免与斗地主交互界面冲突
                });

                // 直接构造 Item 追加，绕过距离/CanPerform 等限制
                __instance.list.Add(new ActPlan.Item
                {
                    act = act,
                    tc = t,
                    pos = __instance.pos.Copy()
                });
            }
            catch (Exception ex)
            {
                DDZChallengePlugin.Warn("PatchActPlanMenu", ex);
            }
        }
    }

    /// <summary>
    /// 自定义动作：强制以中文“斗地主挑战”显示。
    /// DynamicAct 默认用 Lang.Get(id) 显示，未登记的键名会显示成键本身而非中文，
    /// 因此这里覆写 GetText。dist 设为 99 以避免“距离过远时改为走向目标”的默认行为。
    /// </summary>
    internal class DDZAct : DynamicAct
    {
        public DDZAct(Func<bool> onPerform) : base("ddz_challenge", onPerform)
        {
            dist = 99;
            isHostileAct = false;
            localAct = true;
        }

        public override string GetText(string str = "") => "斗地主挑战";
    }
}
