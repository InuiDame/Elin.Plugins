using ReflexCLI.Attributes;
using System;

namespace DDZChallenge
{
    /// <summary>
    /// ReflexCLI 控制台命令：在游戏内控制台输入 <c>ddz challenge</c> 或 <c>ddz status</c>。
    /// 需要先用战斗/技能选中一个目标角色（EClass.player.target）。
    /// </summary>
    [ConsoleCommandClassCustomizer("ddz")]
    internal class DDZCommands
    {
        private static string Localize(string jp, string en, string cn)
        {
            string lang = EClass.core?.config?.lang ?? "EN";
            if (lang == "JP") return jp;
            if (lang == "CN" || lang == "ZHTW") return cn;
            return en;
        }

        [ConsoleCommand("Challenge")]
        internal static string Challenge()
        {
            Chara t = EClass.player?.target;
            if (t == null)
                return Localize("対象を選択してください", "Select a target first", "请先选中一个目标角色");
            if (!DDZGame.CanChallenge(t))
                return Localize("その対象には挑戦できません", "Cannot challenge that target", "无法对该目标发起斗地主挑战");
            DDZGame.Challenge(t);
            return Localize("闘地主を開始しました！", "Dou Dizhu started!", "斗地主已经开始！");
        }

        [ConsoleCommand("Status")]
        internal static string Status()
        {
            bool active = DDZGame.Active;
            return Localize(
                $"闘地主ステータス: {(active ? "対局中" : "待機中")}",
                $"DDZ status: {(active ? "In game" : "Idle")}",
                $"斗地主状态: {(active ? "对局中" : "待机中")}");
        }
    }
}
