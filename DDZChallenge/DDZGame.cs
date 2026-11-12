using System;
using System.Collections.Generic;
using System.Linq;

namespace DDZChallenge
{
    /// <summary>
    /// 斗地主对局编排：三名参与者（玩家 / 右键目标对手 / 随机队友），
    /// 通过 DDZBoard（纯 uGUI 角色面板式布局）呈现可交互棋盘，AI 自动行动，
    /// 胜利后按规则削减对手血量。
    /// </summary>
    internal static class DDZGame
    {
        private static DDZEngine engine;
        private static readonly Chara[] parts = new Chara[3]; // 0=玩家 1=对手(受效果者) 2=队友
        private static Chara enemyTarget;
        private static bool tempTeammate;
        private static readonly HashSet<Card> selected = new HashSet<Card>();
        private static bool active;
        private static readonly List<string> feed = new List<string>();
        private static readonly Combo[] lastPlay = new Combo[3];
        private static readonly bool[] lastPassed = new bool[3];
        private static readonly List<Combo>[] playHistory = new List<Combo>[3]; // 每位玩家出过的所有牌（牌山用）
        private static int prevTargetUid = -1;       // 上一次挑战目标 uid（用于“连续对同一个人”判定）
        private static bool repeatChallenge;          // 本次是否连续挑战同一目标
        private static float aiAccum;
        private const float AI_STEP = 0.7f;

        internal static bool Active => active;

        /// <summary>由 Plugin.Update 在 Esc 时调用，强制关闭棋盘并结束对局。</summary>
        internal static void CloseBoard() => EndGame(false);

        // ---------------- 入口 ----------------
        internal static bool CanChallenge(Chara t)
        {
            if (active) return false;
            if (t == null || t == EClass.pc) return false;
            if (t.IsPCParty || t.IsPCFactionOrMinion) return false; // 不挑战队友
            return t.IsAliveInCurrentZone;
        }

        internal static void Challenge(Chara t)
        {
            try
            {
                if (!CanChallenge(t))
                {
                    Msg.Say("现在不能对这个人发起斗地主挑战。");
                    return;
                }
                Start(t);
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZGame.Challenge", ex); }
        }

        private static void Start(Chara enemy)
        {
            if (active) return;
            active = true;
            aiAccum = 0f;
            enemyTarget = enemy;
            // 连续对同一目标发起挑战的判定（仅影响奖励，不影响胜负）
            repeatChallenge = (enemy.uid == prevTargetUid);
            prevTargetUid = enemy.uid;
            selected.Clear();
            feed.Clear();
            for (int i = 0; i < 3; i++) { lastPlay[i] = null; lastPassed[i] = false; playHistory[i] = new List<Combo>(); }
            tempTeammate = false;

            // 对局期间冻结游戏世界回合（防止背景时间/敌人行动流逝，结束后恢复）
            try { Game.isPaused = true; } catch { }
            // 同时屏蔽玩家点击移动（结束后恢复）
            try { EClass.pc.noMove = true; } catch { }

            Chara teammate = DDZCompanion.GetTeammate(enemy, out tempTeammate);
            if (teammate == null)
            {
                Msg.Say("找不到合适的队友或路人，无法开始斗地主。");
                active = false;
                return;
            }

            parts[0] = EClass.pc;
            parts[1] = enemy;
            parts[2] = teammate;

            engine = new DDZEngine(new Random());
            engine.Setup();

            // 关闭可能打开的互动菜单（如 R 调出的 ActPlan 菜单），避免叠加
            try { EClass.ui.CloseLayers(); } catch { }

            var ctx = new DDZBoard.DDZBoardContext
            {
                engine = engine,
                parts = parts,
                selected = selected,
                feed = feed,
                lastPlay = lastPlay,
                lastPassed = lastPassed,
                playHistory = playHistory,
                OnPlay = OnPlay,
                OnPass = OnPass,
                OnHint = OnHint,
                OnForfeit = OnForfeit,
                OnClose = () => EndGame(false),
                OnPickBack = OnPickBackAction
            };
            DDZBoard.Open(ctx);
        }

        // ---------------- 棋盘刷新驱动 ----------------
        private static void RefreshBoard()
        {
            try
            {
                if (engine == null) { EndGame(false); return; }
                if (engine.finished) { ShowResult(); return; }
                DDZBoard.Refresh();
            }
            catch (Exception ex)
            {
                DDZChallengePlugin.Warn("DDZGame.RefreshBoard", ex);
                EndGame(false);
            }
        }

        /// <summary>由 Plugin.Update 每帧调用：以固定节奏驱动 AI 行动，避免“轮不到玩家出牌”。</summary>
        internal static void Tick(float dt)
        {
            if (!active || engine == null) return;
            if (engine.finished) { ShowResult(); return; }
            if (engine.current == 0) { aiAccum = 0f; return; } // 玩家回合，等待操作
            aiAccum += dt;
            if (aiAccum >= AI_STEP)
            {
                aiAccum = 0f;
                StepAI();
            }
        }

        private static void StepAI()
        {
            if (engine.current == 0 || engine.finished) return;
            int p = engine.current;
            Combo move = engine.AIPlay(p);
            if (move == null)
            {
                engine.ApplyPass(p);
                lastPlay[p] = null;
                lastPassed[p] = true;
                feed.Add($"{parts[p].Name} 不出");
            }
            else
            {
                engine.ApplyPlay(p, move);
                lastPlay[p] = move;
                lastPassed[p] = false;
                playHistory[p].Add(move);
                feed.Add($"{parts[p].Name} 出 {move.Describe()}（剩 {engine.hands[p].Count}）");
            }
            if (engine.finished) { ShowResult(); return; }
            DDZBoard.Refresh();
        }

        private static void OnPickBackAction(int i)
        {
            try
            {
                if (i < 0 || i >= DDZAssets.BackNames.Length) return;
                DDZChallengePlugin.CFG_CardBack.Value = i;
                DDZChallengePlugin.CFG_CardBack.ConfigFile.Save();
                DDZBoard.Refresh();
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZGame.OnPickBack", ex); }
        }

        // ---------------- 玩家操作 ----------------
        private static void OnPlay()
        {
            if (engine == null || engine.finished || engine.current != 0)
            {
                DDZBoard.Refresh();
                return;
            }
            Combo c = engine.Parse(selected.ToList());
            if (c.type == ComboType.Invalid)
            {
                feed.Add("选中的牌不是合法牌型。");
                DDZBoard.Refresh();
                return;
            }
            if (engine.lastCombo != null && !engine.Beats(c, engine.lastCombo))
            {
                feed.Add("这一手压不过上家的牌。");
                DDZBoard.Refresh();
                return;
            }
            engine.ApplyPlay(0, c);
            lastPlay[0] = c;
            lastPassed[0] = false;
            playHistory[0].Add(c);
            feed.Add($"你出 {c.Describe()}（剩 {engine.hands[0].Count}）");
            selected.Clear();
            RefreshBoard();
        }

        private static void OnPass()
        {
            if (engine == null || engine.finished || engine.current != 0)
            {
                DDZBoard.Refresh();
                return;
            }
            if (engine.lastCombo == null)
            {
                feed.Add("你是自由出牌方，必须出牌。");
                DDZBoard.Refresh();
                return;
            }
            engine.ApplyPass(0);
            lastPlay[0] = null;
            lastPassed[0] = true;
            feed.Add("你选择不出。");
            RefreshBoard();
        }

        private static void OnHint()
        {
            if (engine == null || engine.finished || engine.current != 0)
            {
                DDZBoard.Refresh();
                return;
            }
            var cands = engine.GenerateCandidates(engine.hands[0], engine.lastCombo);
            if (cands.Count == 0)
            {
                feed.Add("没有能压过的牌，请选择「不出」。");
                DDZBoard.Refresh();
                return;
            }
            var best = cands.Where(x => !x.IsBombOrRocket)
                            .OrderBy(x => x.mainRank).ThenBy(x => x.length)
                            .FirstOrDefault()
                      ?? cands.OrderBy(x => x.mainRank).First();
            selected.Clear();
            foreach (var c in best.cards) selected.Add(c);
            feed.Add("已为你选好一手牌，可点「出牌」。");
            DDZBoard.Refresh();
        }

        private static void OnForfeit()
        {
            Msg.Say("你认输了，对手毫发无伤。");
            EndGame(false);
        }

        // ---------------- 结算 ----------------
        private enum WinType { Loss, Normal, Lesser }

        /// <summary>
        /// 判定我方最终结局：
        /// 普通胜利 = 玩家所在斗地主阵营获胜（含特殊情形下农民方=玩家+敌人获胜）；
        /// 低收益胜利 = 仅特殊情形（队友是地主：玩家与敌人同为农民、地主为友方），
        ///   此时玩家“输掉”斗地主（友方地主获胜）仍算我方胜利，但奖励较低且不伤敌；
        /// 落败 = 非特殊情形下玩家所在阵营落败。
        /// </summary>
        private static WinType ClassifyOutcome()
        {
            bool playerWonCard = engine.PlayerSideWon(0);
            bool special = (engine.landlord == 2); // 队友是地主 ⇒ 玩家(0)与敌人(1)同为农民，地主为友方
            if (special)
                // 农民方（玩家+敌人）获胜 → 我方正常胜利；友方地主获胜（玩家“输掉”斗地主）→ 低收益胜利
                return playerWonCard ? WinType.Normal : WinType.Lesser;
            return playerWonCard ? WinType.Normal : WinType.Loss;
        }

        private static void ShowResult()
        {
            try
            {
                if (engine == null) { EndGame(false); return; }
                WinType wt = ClassifyOutcome();
                if (wt == WinType.Loss)
                {
                    Msg.Say("你输掉了斗地主，对手毫发无伤。");
                    EndGame(false);
                    return;
                }
                bool lesser = (wt == WinType.Lesser);
                // 普通胜利：按规则削减敌人血量（金属击杀 / Boss 半血 / 其余降至 1 血）
                if (!lesser) ApplyVictoryEffects(enemyTarget);
                GrantRewards(enemyTarget, lesser);
                EndGame(true);
            }
            catch (Exception ex)
            {
                DDZChallengePlugin.Warn("DDZGame.ShowResult", ex);
                EndGame(false);
            }
        }

        /// <summary>
        /// 胜利奖励：
        /// 普通首次胜利 → 视为击杀目标掉落的奖励（金币 + 与目标等级相当的 1~2 件战利品）；
        /// 连续挑战同一目标 / 低收益胜利 → 仅获得减少后的货币奖励，无物品、不伤敌。
        /// </summary>
        private static void GrantRewards(Chara enemy, bool lesser)
        {
            if (enemy == null) return;
            try
            {
                int lv = Math.Max(1, enemy.LV);
                float mul = 1f;
                if (lesser) mul = 0.5f;
                else if (repeatChallenge) mul = 0.5f;
                int gold = (int)Math.Round(lv * 8.0 * mul);

                bool includeItems = !lesser && !repeatChallenge; // 仅首次普通胜利给予“击杀掉落”物品

                if (gold > 0)
                    EClass.pc.things.AddCurrency(EClass.pc, "money", gold);

                if (includeItems)
                {
                    int items = EClass.rnd(2) + 1; // 1~2 件
                    string[] cats = { "weapon", "armor", "tool", "foodstuff" };
                    for (int i = 0; i < items; i++)
                    {
                        string cat = cats[EClass.rnd(cats.Length)];
                        Thing t = ThingGen.CreateFromCategory(cat, lv);
                        if (t != null) EClass.pc.AddCard(t);
                    }
                }

                string msg = lesser
                    ? $"我方险胜（地主为友方），获得 {gold} 货币，敌人未受伤。"
                    : (repeatChallenge
                        ? $"连续挑战同一目标，仅获得 {gold} 货币（奖励减少）。"
                        : $"击败 {enemy.Name}！获得 {gold} 货币与战利品。");
                Msg.Say(msg);
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZGame.GrantRewards", ex); }
        }

        private static void ApplyVictoryEffects(Chara enemy)
        {
            if (enemy == null) return;
            try
            {
                if (!enemy.IsAliveInCurrentZone)
                {
                    Msg.Say("对手已经不在场上了。");
                    return;
                }

                bool hasMetal = enemy.Evalue(1218) > 0;   // 金属 feat（元素 1218）
                bool isBoss = enemy.c_bossType != BossType.none;

                if (hasMetal)
                {
                    Msg.Say($"{enemy.Name} 拥有金属特性，直接被击杀！");
                    enemy.Die(Element.Void, EClass.pc, AttackSource.None, enemy);
                }
                else if (isBoss)
                {
                    int half = Math.Max(1, enemy.hp / 2);
                    enemy.hp = half;
                    Msg.Say($"{enemy.Name} 是 Boss，血量减半至 {half}。");
                }
                else
                {
                    enemy.hp = 1;
                    Msg.Say($"{enemy.Name} 被斗地主击败，血量降至 1 滴血！");
                }
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZGame.ApplyVictoryEffects", ex); }
        }

        private static void EndGame(bool won)
        {
            try
            {
                if (tempTeammate && parts[2] != null)
                    DDZCompanion.CleanupIfGenerated(parts[2], true);
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZGame.EndGame.cleanup", ex); }

            // 恢复游戏世界回合与玩家移动能力
            try { EClass.pc.noMove = false; } catch { }
            try { Game.isPaused = false; } catch { }

            DDZBoard.Close();

            active = false;
            aiAccum = 0f;
            engine = null;
            enemyTarget = null;
            parts[0] = parts[1] = parts[2] = null;
            selected.Clear();
        }

        /// <summary>
        /// 由 Plugin.Update 每帧轮询：若对局进行中但棋盘已被关闭（玩家按 Esc / 点击关闭 / 返回），
        /// 则自动结束对局，避免卡在“进行中”状态导致无法再次发起挑战。
        /// </summary>
        internal static void CheckBoardAlive()
        {
            if (!active) return;
            if (!DDZBoard.IsOpen)
                EndGame(false);
        }
    }
}
