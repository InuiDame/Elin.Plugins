using System;
using HarmonyLib;

namespace DDZChallenge
{
    /// <summary>
    /// 在角色交互（右键/检视）菜单中注入「斗地主挑战」按钮。
    /// 这是“右键对方即发起挑战”的入口。
    /// </summary>
    [HarmonyPatch(typeof(LayerInteraction), "GetPage")]
    public class PatchInteractionGetPage
    {
        [HarmonyPostfix]
        public static void Postfix(IInspect o, ref LayerInteraction.Page __result)
        {
            try
            {
                if (o is Chara t && t != EClass.pc && DDZGame.CanChallenge(t))
                {
                    // text 传中文字面量：lang 缺失时回退为原串，可正常显示中文
                    __result.Add(t, "斗地主挑战", "icon_sword", () => DDZGame.Challenge(t));
                }
            }
            catch (Exception ex)
            {
                DDZChallengePlugin.Warn("PatchInteractionGetPage", ex);
            }
        }
    }
}
