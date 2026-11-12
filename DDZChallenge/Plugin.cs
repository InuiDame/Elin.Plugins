using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using ReflexCLI;
using System;
using UnityEngine;

namespace DDZChallenge
{
    /// <summary>
    /// BepInEx 入口：注册 ReflexCLI 控制台命令、注入 Harmony 补丁（右键菜单按钮），
    /// 并提供一个可选的快捷键入口（对准目标角色按热键发起挑战）。
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class DDZChallengePlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "inui.ddz.challenge";
        public const string PluginName = "DDZChallenge";
        public const string PluginVersion = "1.0.0";

        public static ConfigEntry<bool> CFG_EnableHotkey;
        public static ConfigEntry<KeyCode> CFG_Hotkey;
        public static ConfigEntry<int> CFG_CardBack;

        private void Awake()
        {
            CFG_EnableHotkey = Config.Bind("General", "EnableHotkey", true,
                "是否启用快捷键发起斗地主挑战（需先通过战斗/技能选中一个目标角色）。");
            CFG_Hotkey = Config.Bind("General", "Hotkey", KeyCode.F8,
                "对准目标角色时按下此键，即向其发起斗地主挑战。设为 None 可关闭。");
            CFG_CardBack = Config.Bind("General", "CardBack", 0,
                "斗地主卡背样式（索引值，对应 cardbacks 目录中的卡背顺序）。可在游戏内棋盘右上角下拉菜单切换，也可在 cardbacks.json 中自定义改名。");

            // 扫描卡背目录并加载 cardbacks.json 中的可编辑显示名
            try { DDZAssets.ReloadBacks(); } catch { }

            // 1) 注册 ReflexCLI 控制台命令（ddz challenge / ddz status）
            try
            {
                CommandRegistry.assemblies.Add(GetType().Assembly);
                _ = typeof(DDZCommands);
                CommandRegistry.Rebuild();
            }
            catch (Exception ex) { Warn("RegisterCommands", ex); }

            // 2) 注入 Harmony 补丁：在角色右键/检视菜单中加入「斗地主挑战」按钮
            try
            {
                var harmony = new Harmony(PluginGuid);
                harmony.PatchAll();
                // 斗地主进行中屏蔽玩家点击/键盘移动（挂在 Chara.TryMove 统一入口）
                DDZMoveBlock.Install(harmony);
                Log("Harmony 补丁已应用（右键菜单入口）。");
            }
            catch (Exception ex) { Warn("PatchAll", ex); }

            Log($"插件 {PluginName} v{PluginVersion} 加载完成。");
        }

        /// <summary>
        /// 每帧轮询快捷键：对准目标角色按热键即发起挑战（右键菜单为主入口，此为便捷方式）。
        /// </summary>
        private void Update()
        {
            // 若斗地主面板被关闭（点击关闭 / 返回键），则自动结束对局，避免卡在“进行中”状态
            try { DDZGame.CheckBoardAlive(); } catch { }

            // 棋盘打开期间：冻结游戏世界回合（防止背景时间/敌人行动流逝，危险），
            // 并以节奏驱动 AI（斗地主本身仍正常进行）。每帧重设 isPaused 以抵抗 ESC 暂停层的开关。
            if (DDZBoard.IsOpen)
            {
                try { Game.isPaused = true; } catch { }
                try { DDZGame.Tick(Time.deltaTime); } catch { }
            }

            // 斗地主棋盘打开时，按 Esc 关闭棋盘（并顺手关掉可能弹出的暂停层）
            if (DDZBoard.IsOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                try { DDZGame.CloseBoard(); } catch { }
                try { EClass.ui.CloseLayers(); } catch { }
            }

            if (!CFG_EnableHotkey.Value) return;
            if (CFG_Hotkey.Value == KeyCode.None) return;
            // EClass.core 是静态字段，访问安全；更深层的 EClass.pc / EClass.player
            // 在加载阶段或特定界面状态下其 getter 会抛 NullReferenceException，
            // 因此用 IsGameReady() 的 try/catch 包裹，避免每帧崩溃刷屏。
            if (EClass.core == null) return;
            if (!IsGameReady()) return;
            if (!Input.GetKeyDown(CFG_Hotkey.Value)) return;

            try
            {
                // 取“光标当前指向的角色”：游戏中直接用鼠标指向敌人即可，
                // 而非 EClass.player.target（那只在已锁定/选中目标时才非空）。
                Chara target = EClass.scene?.mouseTarget?.TargetChara
                            ?? EClass.player?.target;
                if (target == null)
                {
                    Msg.Say("请先用光标指向一个目标角色，再按斗地主挑战快捷键（或对准目标按 R 调出互动菜单选择「斗地主挑战」）。");
                    return;
                }
                DDZGame.Challenge(target);
            }
            catch (Exception ex) { Warn("HotkeyUpdate", ex); }
        }

        /// <summary>
        /// 安全判定游戏世界是否已就绪：EClass.pc / EClass.player 的 getter 在加载阶段或
        /// 部分界面状态下会抛 NullReferenceException，故用 try/catch 包裹，避免每帧崩溃。
        /// </summary>
        private static bool IsGameReady()
        {
            try
            {
                return EClass.pc != null && EClass.player != null;
            }
            catch
            {
                return false;
            }
        }

        public static void Log(object msg)
        {
            UnityEngine.Debug.Log($"[{PluginName}] {msg}");
        }

        /// <summary>统一异常上报：所有模块捕获异常后调用，避免单点失败导致游戏崩溃。</summary>
        public static void Warn(string tag, Exception ex)
        {
            UnityEngine.Debug.LogWarning($"[{PluginName}] {tag}: {ex?.GetType().Name} {ex?.Message}");
        }
    }
}
