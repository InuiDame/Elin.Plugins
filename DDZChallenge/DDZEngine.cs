using System;
using System.Collections.Generic;
using System.Linq;

namespace DDZChallenge
{
    /// <summary>
    /// 斗地主扑克牌模型与规则引擎（纯逻辑，不依赖 Elin / Unity）。
    /// Player index: 0 = 玩家(pc), 1 = 对手(右键目标), 2 = 随机队友/路人/生成体。
    /// </summary>

    public enum Suit { Spade, Heart, Club, Diamond }

    public enum CardRank
    {
        Three = 3, Four = 4, Five = 5, Six = 6, Seven = 7, Eight = 8, Nine = 9, Ten = 10,
        Jack = 11, Queen = 12, King = 13, Ace = 14, Two = 15,
        JokerSmall = 16, JokerBig = 17
    }

    public enum ComboType
    {
        Invalid, Single, Pair, Triple, TripleSingle, TriplePair,
        Straight, PairStraight, Bomb, Rocket
    }

    public class Card : IComparable<Card>
    {
        public CardRank rank;
        public Suit suit;
        public bool isJoker;

        public int Value => (int)rank;

        public string RankText
        {
            get
            {
                switch (rank)
                {
                    case CardRank.Three: return "3";
                    case CardRank.Four: return "4";
                    case CardRank.Five: return "5";
                    case CardRank.Six: return "6";
                    case CardRank.Seven: return "7";
                    case CardRank.Eight: return "8";
                    case CardRank.Nine: return "9";
                    case CardRank.Ten: return "10";
                    case CardRank.Jack: return "J";
                    case CardRank.Queen: return "Q";
                    case CardRank.King: return "K";
                    case CardRank.Ace: return "A";
                    case CardRank.Two: return "2";
                    case CardRank.JokerSmall: return "小王";
                    case CardRank.JokerBig: return "大王";
                    default: return "?";
                }
            }
        }

        public string SuitText
        {
            get
            {
                if (isJoker) return "";
                switch (suit)
                {
                    case Suit.Spade: return "♠";
                    case Suit.Heart: return "♥";
                    case Suit.Club: return "♣";
                    case Suit.Diamond: return "♦";
                    default: return "";
                }
            }
        }

        public string Name => (isJoker ? "" : SuitText) + RankText;

        public int CompareTo(Card o) => Value.CompareTo(o.Value);

        public override string ToString() => Name;
    }

    public class Combo
    {
        public ComboType type = ComboType.Invalid;
        public List<Card> cards = new List<Card>();
        public int mainRank = 0;   // 用于比较的主牌点（顺子为起始点）
        public int length = 0;     // 顺子/连对长度

        public bool IsBombOrRocket => type == ComboType.Bomb || type == ComboType.Rocket;

        public string Describe()
        {
            if (type == ComboType.Invalid) return "(无效)";
            if (type == ComboType.Rocket) return "火箭(双王)";
            if (type == ComboType.Bomb) return $"炸弹 {cards[0].RankText}";
            if (type == ComboType.Straight) return $"顺子 {cards.First().RankText}..{cards.Last().RankText}";
            if (type == ComboType.PairStraight) return $"连对 {cards.First().RankText}..{cards.Last().RankText}";
            string label = type switch
            {
                ComboType.Single => "单",
                ComboType.Pair => "对",
                ComboType.Triple => "三",
                ComboType.TripleSingle => "三带一",
                ComboType.TriplePair => "三带二",
                _ => ""
            };
            return $"{label} {string.Join(" ", cards.Select(c => c.Name))}";
        }
    }

    public class DDZEngine
    {
        // 三名玩家手牌；index 0=玩家 1=对手 2=队友
        public List<Card>[] hands = new List<Card>[3];
        public int landlord = 0;          // 地主索引 0..2
        public int current = 0;           // 当前轮到谁
        public int lastPlayer = -1;       // 上一手出牌者
        public Combo lastCombo = null;    // 当前需要压过的牌；null 表示自由出牌
        public int passCount = 0;         // 自上一手出牌后的连续过牌数
        public bool finished = false;
        public int winner = -1;           // 先出完手牌者索引
        private Random rng;

        public DDZEngine(Random rng)
        {
            this.rng = rng ?? new Random();
            for (int i = 0; i < 3; i++) hands[i] = new List<Card>();
        }

        // ---------------- 发牌 ----------------
        public void Setup()
        {
            List<Card> deck = BuildDeck();
            Shuffle(deck);

            // 每人 17 张，余 3 张底牌
            for (int i = 0; i < 51; i++)
                hands[i % 3].Add(deck[i]);
            List<Card> bottom = deck.GetRange(51, 3);

            for (int i = 0; i < 3; i++)
                hands[i].Sort();

            landlord = rng.Next(3);
            hands[landlord].AddRange(bottom);
            hands[landlord].Sort();

            current = landlord;
            lastPlayer = -1;
            lastCombo = null;
            passCount = 0;
            finished = false;
            winner = -1;
        }

        public static List<Card> BuildDeck()
        {
            var deck = new List<Card>();
            foreach (Suit s in Enum.GetValues(typeof(Suit)))
                for (int r = 3; r <= 15; r++)
                    deck.Add(new Card { rank = (CardRank)r, suit = s, isJoker = false });
            deck.Add(new Card { rank = CardRank.JokerSmall, suit = Suit.Spade, isJoker = true });
            deck.Add(new Card { rank = CardRank.JokerBig, suit = Suit.Spade, isJoker = true });
            return deck;
        }

        private void Shuffle(List<Card> deck)
        {
            for (int i = deck.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (deck[i], deck[j]) = (deck[j], deck[i]);
            }
        }

        // ---------------- 解析玩家选牌为牌型 ----------------
        public Combo Parse(List<Card> sel)
        {
            var c = new Combo { cards = new List<Card>(sel) };
            if (sel == null || sel.Count == 0) { c.type = ComboType.Invalid; return c; }
            c.cards.Sort();

            // 火箭：双王
            if (sel.Count == 2 && sel.All(x => x.isJoker) &&
                sel.Any(x => x.rank == CardRank.JokerSmall) && sel.Any(x => x.rank == CardRank.JokerBig))
            {
                c.type = ComboType.Rocket; c.mainRank = 17; c.length = 2; return c;
            }

            var groups = sel.GroupBy(x => x.Value).OrderBy(g => g.Key).ToList();
            int distinct = groups.Count();
            int maxCount = groups.Max(g => g.Count());

            // 炸弹：四张同点
            if (distinct == 1 && sel.Count == 4)
            {
                c.type = ComboType.Bomb; c.mainRank = groups[0].Key; c.length = 4; return c;
            }
            if (sel.Count == 1)
            {
                c.type = ComboType.Single; c.mainRank = groups[0].Key; c.length = 1; return c;
            }
            if (sel.Count == 2 && distinct == 1)
            {
                c.type = ComboType.Pair; c.mainRank = groups[0].Key; c.length = 2; return c;
            }
            if (sel.Count == 3 && distinct == 1)
            {
                c.type = ComboType.Triple; c.mainRank = groups[0].Key; c.length = 3; return c;
            }
            // 三带一 / 三带二
            if (sel.Count == 4 && maxCount == 3)
            {
                c.type = ComboType.TripleSingle; c.mainRank = groups.First(g => g.Count() == 3).Key; c.length = 4; return c;
            }
            if (sel.Count == 5 && maxCount == 3 && groups.Count(g => g.Count() == 2) == 1)
            {
                c.type = ComboType.TriplePair; c.mainRank = groups.First(g => g.Count() == 3).Key; c.length = 5; return c;
            }
            // 顺子：>=5 张连续单牌（不含 2 与王）
            if (IsStraight(groups, sel.Count, false, out int start))
            {
                c.type = ComboType.Straight; c.mainRank = start; c.length = sel.Count; return c;
            }
            // 连对：>=3 对连续（不含 2 与王）
            if (IsStraight(groups, sel.Count / 2, true, out int startP))
            {
                c.type = ComboType.PairStraight; c.mainRank = startP; c.length = sel.Count / 2; return c;
            }
            c.type = ComboType.Invalid; return c;
        }

        private bool IsStraight(List<IGrouping<int, Card>> groups, int needLen, bool pairMode, out int start)
        {
            start = 0;
            if (pairMode)
            {
                if (groups.Any(g => g.Count() != 2)) return false; // 必须全是对子
            }
            else
            {
                if (groups.Any(g => g.Count() != 1)) return false; // 必须全是单牌
            }
            if (groups.Any(g => g.Key >= 15)) return false;        // 不含 2/王
            if (groups.Count != needLen) return false;
            if (needLen < (pairMode ? 3 : 5)) return false;
            for (int i = 1; i < groups.Count; i++)
                if (groups[i].Key != groups[i - 1].Key + 1) return false;
            start = groups[0].Key;
            return true;
        }

        // ---------------- 比较：cand 能否压过 target ----------------
        public bool Beats(Combo cand, Combo target)
        {
            if (cand == null || cand.type == ComboType.Invalid) return false;
            if (target == null) return true; // 自由出牌
            if (cand.type == ComboType.Rocket) return true;
            if (target.type == ComboType.Rocket) return false;
            if (cand.type == ComboType.Bomb && target.type != ComboType.Bomb) return true;
            if (target.type == ComboType.Bomb && cand.type != ComboType.Bomb) return false;
            if (cand.type == ComboType.Bomb && target.type == ComboType.Bomb)
                return cand.mainRank > target.mainRank;
            // 非炸弹：必须同型且主牌更大
            if (cand.type != target.type) return false;
            if (cand.length != target.length) return false;
            return cand.mainRank > target.mainRank;
        }

        // ---------------- 应用一手出牌 ----------------
        public void ApplyPlay(int player, Combo c)
        {
            foreach (var card in c.cards)
                hands[player].Remove(card);
            lastCombo = c;
            lastPlayer = player;
            passCount = 0;
            if (hands[player].Count == 0)
            {
                finished = true;
                winner = player;
            }
            else
            {
                current = (player + 1) % 3;
            }
        }

        public void ApplyPass(int player)
        {
            passCount++;
            if (passCount >= 2)
            {
                // 其余两家均过牌，上一手出牌者获得自由出牌权
                lastCombo = null;
                passCount = 0;
                current = lastPlayer >= 0 ? lastPlayer : landlord;
            }
            else
            {
                current = (player + 1) % 3;
            }
        }

        // ---------------- AI：为 player 选择出牌（null=过牌） ----------------
        public Combo AIPlay(int player)
        {
            var hand = hands[player];
            List<Combo> candidates = GenerateCandidates(hand, lastCombo);

            if (lastCombo == null)
            {
                // 自由出牌：优先打最小的单牌（保留炸弹/火箭）
                var nonBomb = candidates.Where(c => !c.IsBombOrRocket).OrderBy(c => c.mainRank).ThenBy(c => c.length).FirstOrDefault();
                if (nonBomb != null) return nonBomb;
                return candidates.OrderBy(c => c.mainRank).FirstOrDefault(); // 只剩炸弹/火箭
            }

            // 跟牌：挑选能压过的最小牌；保留炸弹/火箭除非手牌已很少
            var beatsNonBomb = candidates.Where(c => !c.IsBombOrRocket).OrderBy(c => c.mainRank).ThenBy(c => c.length).FirstOrDefault();
            if (beatsNonBomb != null) return beatsNonBomb;

            // 只有炸弹/火箭能压：手牌多时保留，直接过牌；否则用炸弹
            if (hand.Count > 4) return null;
            return candidates.Where(c => c.IsBombOrRocket).OrderBy(c => c.mainRank).FirstOrDefault();
        }

        // 从手牌生成候选牌型（target==null 时返回全部，否则只返回能压过的）
        public List<Combo> GenerateCandidates(List<Card> hand, Combo target)
        {
            var result = new List<Combo>();
            if (hand == null || hand.Count == 0) return result;

            // 按点数分组
            var byRank = hand.GroupBy(c => c.Value).ToDictionary(g => g.Key, g => g.ToList());

            // 单 / 对 / 三
            foreach (var kv in byRank)
            {
                var cards = kv.Value;
                if (cards.Count >= 1) result.Add(Make(new List<Card> { cards[0] }, ComboType.Single));
                if (cards.Count >= 2) result.Add(Make(cards.Take(2).ToList(), ComboType.Pair));
                if (cards.Count >= 3) result.Add(Make(cards.Take(3).ToList(), ComboType.Triple));
                if (cards.Count >= 4) result.Add(Make(cards.Take(4).ToList(), ComboType.Bomb));
            }

            // 三带一 / 三带二
            foreach (var kv in byRank.Where(k => k.Value.Count >= 3))
            {
                var triple = kv.Value.Take(3).ToList();
                var kickSingle = hand.FirstOrDefault(c => c.Value != kv.Key);
                if (kickSingle != null) result.Add(Make(triple.Concat(new[] { kickSingle }).ToList(), ComboType.TripleSingle));
                var pairKick = byRank.FirstOrDefault(k => k.Key != kv.Key && k.Value.Count >= 2).Value;
                if (pairKick != null) result.Add(Make(triple.Concat(pairKick.Take(2)).ToList(), ComboType.TriplePair));
            }

            // 顺子（>=5 连续单牌）
            result.AddRange(GenerateStraights(byRank, hand, false));
            // 连对（>=3 连续对子）
            result.AddRange(GenerateStraights(byRank, hand, true));

            // 火箭
            if (byRank.ContainsKey(16) && byRank.ContainsKey(17))
                result.Add(Make(new List<Card> { byRank[16][0], byRank[17][0] }, ComboType.Rocket));

            if (target == null) return result;
            return result.Where(c => Beats(c, target)).ToList();
        }

        private List<Combo> GenerateStraights(Dictionary<int, List<Card>> byRank, List<Card> hand, bool pairMode)
        {
            var res = new List<Combo>();
            int minLen = pairMode ? 3 : 5;
            // 仅在 3..14 (Two=15 不含) 范围内找连续段
            for (int start = 3; start <= 14; start++)
            {
                if (!byRank.ContainsKey(start)) continue;
                if (pairMode && byRank[start].Count < 2) continue;
                if (!pairMode && byRank[start].Count < 1) continue;
                int len = 0;
                for (int r = start; r <= 14; r++)
                {
                    bool ok = byRank.ContainsKey(r) && (pairMode ? byRank[r].Count >= 2 : byRank[r].Count >= 1);
                    if (!ok) break;
                    len++;
                }
                for (int L = minLen; L <= len; L++)
                {
                    var cards = new List<Card>();
                    for (int i = 0; i < L; i++)
                    {
                        int r = start + i;
                        cards.Add(pairMode ? byRank[r][0] : byRank[r][0]);
                        if (pairMode) cards.Add(byRank[r][1]);
                    }
                    res.Add(Make(cards, pairMode ? ComboType.PairStraight : ComboType.Straight));
                }
            }
            return res;
        }

        private Combo Make(List<Card> cards, ComboType type)
        {
            // 必须与 Parse 保持一致的 mainRank / length 约定，否则玩家与 AI 的牌型比较会错位
            var c = new Combo { cards = cards, type = type };
            switch (type)
            {
                case ComboType.Rocket:
                    c.mainRank = 17; c.length = 2; break;
                case ComboType.Straight:
                    c.mainRank = cards.Min(x => x.Value);          // 起点（最低牌）
                    c.length = cards.Count; break;
                case ComboType.PairStraight:
                    c.mainRank = cards.Min(x => x.Value);          // 起点（最低对）
                    c.length = cards.Count / 2; break;             // 与 Parse 一致：对子数
                case ComboType.TripleSingle:
                case ComboType.TriplePair:
                    c.mainRank = cards.GroupBy(x => x.Value).First(g => g.Count() == 3).Key; // 三张的点数
                    c.length = cards.Count; break;
                default: // Single / Pair / Triple / Bomb：同点，max 即点数
                    c.mainRank = cards.Max(x => x.Value);
                    c.length = cards.Count; break;
            }
            return c;
        }

        // 玩家所属阵营是否获胜：地主方 vs 农民方
        public bool PlayerSideWon(int playerIndex)
        {
            if (winner < 0) return false;
            bool winnerIsLandlord = (winner == landlord);
            bool playerIsLandlord = (playerIndex == landlord);
            return winnerIsLandlord == playerIsLandlord;
        }
    }
}
