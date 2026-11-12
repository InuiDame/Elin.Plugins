using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DDZChallenge
{
    /// <summary>
    /// 斗地主棋盘界面（纯 uGUI，独立于 Elin 的 Layer 体系）：
    /// 浅蓝色牌桌 + 层次边框；三名角色三角排布（自身头像左下、对手左、队友右），
    /// 头像直接复用 Elin 立绘 Sprite（Portrait.modPortraits，与游戏内完全一致）。
    /// 中央牌桌展示当前出牌，底部为可点选手牌与操作按钮。卡背切换为下拉菜单。
    /// </summary>
    internal static class DDZBoard
    {
        public class DDZBoardContext
        {
            public DDZEngine engine;
            public Chara[] parts = new Chara[3];
            public HashSet<Card> selected;
            public List<string> feed;
            public Combo[] lastPlay = new Combo[3];
            public bool[] lastPassed = new bool[3];
            // 每位玩家从开局到结束出过的所有牌（按出牌顺序累积，用于“牌山”展示全部出牌）
            public List<Combo>[] playHistory;
            public Action OnPlay, OnPass, OnHint, OnForfeit, OnClose;
            public Action<int> OnPickBack;
        }

        private static GameObject canvasGO;
        private static DDZBoardContext ctx;
        private static Font cjk;
        private static float RW, RH;
        private const float PANEL_W = 200f;
        private const float PANEL_H = 270f;

        // 动态引用
        private static Text statusText, logText, backLabel;
        private static GameObject handRoot, rootPanel, backPopup;
        private static readonly GameObject[] backRoot = new GameObject[3];
        private static readonly GameObject[] pileRoot = new GameObject[3];
        private static readonly Text[] nameText = new Text[3];
        private static readonly Text[] infoText = new Text[3];
        private static readonly Text[] actionText = new Text[3];
        private static readonly Image[] frameImg = new Image[3];
        private static readonly Image[] portraitImg = new Image[3];
        private static GameObject tableRoot;
        private static bool backPopupOpen;

        // 配色（浅蓝牌桌）
        private static readonly Color C_FRAME = new Color(0.12f, 0.31f, 0.49f, 1f);
        private static readonly Color C_TABLE = new Color(0.78f, 0.90f, 1.00f, 1f);
        private static readonly Color C_INNER = new Color(0.88f, 0.95f, 1.00f, 1f);
        private static readonly Color C_PANEL = new Color(0.74f, 0.88f, 1.00f, 1f);
        private static readonly Color C_TEXT  = new Color(0.08f, 0.18f, 0.34f, 1f);
        private static readonly Color C_ACTIVE = new Color(1.00f, 0.90f, 0.50f, 0.98f);
        private static readonly Color C_GREEN = new Color(0.16f, 0.78f, 0.32f, 1f);

        public static bool IsOpen => canvasGO != null;

        // ---------- 生命周期 ----------
        public static void Open(DDZBoardContext c)
        {
            Close();
            ctx = c;
            cjk = LoadCJK();
            backPopupOpen = false;
            Build();
            Refresh();
        }

        public static void Close()
        {
            if (canvasGO != null)
            {
                UnityEngine.Object.Destroy(canvasGO);
                canvasGO = null;
            }
            ctx = null;
        }

        // ---------- 构建静态结构 ----------
        private static void Build()
        {
            // 覆盖整个屏幕（不再留边距），避免游戏自身 UI 在边缘溢出/穿透
            RW = Screen.width;
            RH = Screen.height;
            float hW = RW / 2f, hH = RH / 2f;

            canvasGO = new GameObject("DDZCanvas");
            var cv = canvasGO.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.overrideSorting = true;
            cv.sortingOrder = 3000;
            canvasGO.AddComponent<GraphicRaycaster>();

            // 全屏遮罩：拦截面板外点击，避免穿透到游戏世界
            var blocker = Node(null, "Blocker");
            blocker.transform.SetParent(canvasGO.transform, false);
            var bi = blocker.AddComponent<Image>();
            bi.color = new Color(0f, 0f, 0f, 0.55f);
            bi.raycastTarget = true;
            Stretch(blocker);

            // 根面板（浅蓝牌桌 + 深蓝外框 + 阴影层次）
            var root = AddPanel(null, "Root", RW, RH, C_TABLE);
            rootPanel = root;
            AddOutline(root, C_FRAME, 10f);
            AddShadow(root, RW, RH, new Vector2(6f, -8f), new Color(0f, 0f, 0f, 0.28f));

            // 内层桌面（更浅，营造层次）
            var inner = AddPanel(root, "InnerTable", RW - 36f, RH - 36f, C_INNER);
            AddOutline(inner, new Color(0.45f, 0.66f, 0.86f, 1f), 3f);

            // 顶栏：标题（居中，远离任何边界，避免被 UI 交界处裁切）
            var title = TextNode(rootPanel, "斗 地 主", 32, FontStyle.Bold, C_TEXT);
            Place(title.gameObject, 0, hH - 24, 280, 42);
            title.alignment = TextAnchor.MiddleCenter;

            // 卡背下拉按钮（右上角，游戏区域内的卡背选项）
            backLabel = TextNode(rootPanel, "", 16, FontStyle.Normal, C_TEXT);
            var backBtn = ButtonNode(rootPanel, "", 16, ToggleBackPopup);
            Place(backBtn, hW - 170, hH - 28, 210, 38);
            backLabel.GetComponent<RectTransform>().SetParent(backBtn.transform, false);
            PlaceLocal(backLabel.gameObject, 0, 0, 200, 34);
            backLabel.alignment = TextAnchor.MiddleCenter;

            var closeBtn = ButtonNode(rootPanel, "✕", 24, () => ctx?.OnClose());
            Place(closeBtn, hW - 30, hH - 28, 44, 44);

            // 状态 + 日志（顶部信息带，位于角色面板之上）
            statusText = TextNode(rootPanel, "", 22, FontStyle.Bold, C_TEXT);
            Place(statusText.gameObject, 0, hH - 60, RW - 360, 32);
            statusText.alignment = TextAnchor.MiddleCenter;
            logText = TextNode(rootPanel, "", 15, FontStyle.Normal, new Color(0.2f, 0.32f, 0.5f, 1f));
            Place(logText.gameObject, 0, hH - 90, RW - 380, 30);
            logText.alignment = TextAnchor.MiddleCenter;

            // 中央牌桌（展示当前出牌）
            var tablePanel = AddPanel(rootPanel, "TableArea", 380f, 190f, new Color(0.70f, 0.86f, 1.00f, 1f));
            Place(tablePanel, 0, 10f, 380f, 190f);
            AddOutline(tablePanel, new Color(0.40f, 0.62f, 0.85f, 1f), 3f);
            var tlabel = TextNode(tablePanel, "牌 桌", 18, FontStyle.Bold, C_TEXT);
            PlaceLocal(tlabel.gameObject, 0, 72, 200, 26);
            tlabel.alignment = TextAnchor.MiddleCenter;
            tableRoot = Node(tablePanel, "TableCards");
            PlaceLocal(tableRoot, 0, -8, 360f, 130f);

            // 三名角色面板：0=自身(左下) 1=对手(左上) 2=队友(右上)
            float pOppY = hH - 250f;                       // 对手 / 队友（上半部两侧）
            float pSelfY = -hH + 165f;                     // 自身（左下）
            float pLeftX = -hW + 130f;
            float pRightX = hW - 130f;
            float[] px = { pLeftX, pLeftX, pRightX };
            float[] py = { pSelfY, pOppY, pOppY };
            for (int p = 0; p < 3; p++)
            {
                var panel = AddPanel(rootPanel, "Player" + p, PANEL_W, PANEL_H, C_PANEL);
                Place(panel, px[p], py[p], PANEL_W, PANEL_H);
                frameImg[p] = panel.GetComponent<Image>();
                AddOutline(panel, C_FRAME, 3f);

                // 头像：直接使用 Elin 立绘 Sprite（Portrait.modPortraits），与游戏内完全一致
                var porBox = Node(panel, "PortraitBox");
                PlaceLocal(porBox, 0, PANEL_H / 2f - 95f, 130f, 150f);
                AddOutline(porBox, new Color(0.30f, 0.45f, 0.65f, 1f), 4f);
                var por = Node(porBox, "Portrait");
                PlaceLocal(por, 0, 0, 122f, 142f);
                var pimg = por.AddComponent<Image>();
                pimg.color = Color.white;
                pimg.raycastTarget = false;
                pimg.preserveAspect = true;
                portraitImg[p] = pimg;

                float ny = -52f;
                // 名称底板（深色半透明）：保证文字在任何面板底色（浅蓝 / 激活黄）上都清晰
                var nameBg = Node(panel, "NameBg");
                PlaceLocal(nameBg, 0, ny, PANEL_W - 6f, 28f);
                var nbi = nameBg.AddComponent<Image>();
                nbi.color = new Color(0.05f, 0.14f, 0.28f, 0.82f);
                nbi.raycastTarget = false;

                nameText[p] = TextNode(panel, "", 16, FontStyle.Bold, Color.white);
                PlaceLocal(nameText[p].gameObject, 0, ny, PANEL_W - 10f, 24);
                nameText[p].alignment = TextAnchor.MiddleCenter;
                var nmOutline = nameText[p].gameObject.AddComponent<Outline>();
                nmOutline.effectColor = new Color(0f, 0f, 0f, 0.9f);
                nmOutline.effectDistance = new Vector2(1.5f, -1.5f);

                infoText[p] = TextNode(panel, "", 15, FontStyle.Bold, Color.white);
                PlaceLocal(infoText[p].gameObject, 0, ny - 22f, PANEL_W - 10f, 22);
                infoText[p].alignment = TextAnchor.MiddleCenter;
                var inOutline = infoText[p].gameObject.AddComponent<Outline>();
                inOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                inOutline.effectDistance = new Vector2(1.5f, -1.5f);

                actionText[p] = TextNode(panel, "", 14, FontStyle.Normal, Color.white);
                PlaceLocal(actionText[p].gameObject, 0, ny - 44f, PANEL_W - 10f, 20);
                actionText[p].alignment = TextAnchor.MiddleCenter;
                var acOutline = actionText[p].gameObject.AddComponent<Outline>();
                acOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                acOutline.effectDistance = new Vector2(1.5f, -1.5f);

                var br = Node(panel, "BackRoot");
                PlaceLocal(br, 0, -116f, PANEL_W - 12f, 50f);
                backRoot[p] = br;
            }

            // 三方“牌山”：各自出过的牌就近展示（对手→左面板右侧 / 队友→右面板左侧 / 自身→自身面板上方的中央偏左）
            pileRoot[1] = Node(rootPanel, "Pile1");
            Place(pileRoot[1], pLeftX + PANEL_W / 2f + 140f, pOppY, 260f, 130f);
            pileRoot[2] = Node(rootPanel, "Pile2");
            Place(pileRoot[2], pRightX - PANEL_W / 2f - 140f, pOppY, 260f, 130f);
            pileRoot[0] = Node(rootPanel, "Pile0");
            Place(pileRoot[0], pLeftX, -hH + 385f, 260f, 130f);

            // 手牌区（底部居中，向左让开左下角自身面板）
            var hand = Node(rootPanel, "HandRoot");
            float handLeft = -hW + 250f;
            float handRight = hW - 30f;
            Place(hand, (handLeft + handRight) / 2f, -hH + 150f, handRight - handLeft, 110f);
            handRoot = hand;

            // 操作按钮（与手牌区居中对齐）
            float by = -hH + 75f;
            float bcx = (handLeft + handRight) / 2f;
            var play = ButtonNode(rootPanel, "出牌", 22, () => ctx?.OnPlay());
            Place(play, bcx - 195, by, 120, 42);
            var pass = ButtonNode(rootPanel, "不出", 22, () => ctx?.OnPass());
            Place(pass, bcx - 60, by, 120, 42);
            var hint = ButtonNode(rootPanel, "提示", 22, () => ctx?.OnHint());
            Place(hint, bcx + 75, by, 120, 42);
            var fo = ButtonNode(rootPanel, "认输", 22, () => ctx?.OnForfeit());
            Place(fo, bcx + 210, by, 120, 42);

            // 卡背下拉弹窗（最后构建 → 置顶）
            BuildBackPopup();
        }

        // ---------- 头像 ----------
        private static void SetPortrait(int p, Chara c)
        {
            if (portraitImg[p] == null) return;
            try { portraitImg[p].sprite = DDZAssets.GetPortrait(c); }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZBoard.SetPortrait" + p, ex); }
        }

        // ---------- 卡背下拉 ----------
        private static void BuildBackPopup()
        {
            // 每次打开棋盘都重新扫描卡背目录 / cardbacks.json，
            // 让玩家中途新增或改名的卡背即时生效（无需重启游戏）。
            try { DDZAssets.ReloadBacks(); } catch { }

            backPopup = AddPanel(rootPanel, "BackPopup", 220f, 8f + DDZAssets.BackNames.Length * 38f, C_INNER);
            Place(backPopup, RW / 2 - 170f, RH / 2 - 28f - 19f - (8f + DDZAssets.BackNames.Length * 38f) / 2f, 220f, 8f + DDZAssets.BackNames.Length * 38f);
            AddOutline(backPopup, C_FRAME, 3f);
            backPopup.SetActive(false);
            for (int i = 0; i < DDZAssets.BackNames.Length; i++)
            {
                int idx = i;
                var b = ButtonNode(backPopup, DDZAssets.BackDisplay[i], 16, () => PickBack(idx));
                PlaceLocal(b, 0, (DDZAssets.BackNames.Length - 1) * 38f / 2f - i * 38f, 206f, 34f);
            }
        }

        private static void ToggleBackPopup()
        {
            backPopupOpen = !backPopupOpen;
            if (backPopup != null) backPopup.SetActive(backPopupOpen);
        }

        private static void PickBack(int i)
        {
            try
            {
                backPopupOpen = false;
                if (backPopup != null) backPopup.SetActive(false);
                ctx?.OnPickBack?.Invoke(i);
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZBoard.PickBack", ex); }
        }

        // ---------- 刷新动态内容 ----------
        public static void Refresh()
        {
            if (ctx == null || canvasGO == null) return;
            try
            {
                var eng = ctx.engine;
                int landlord = eng.landlord;

                statusText.text = $"轮到：{ctx.parts[eng.current].Name}（{(eng.current == landlord ? "地主" : "农民")}）";
                int cnt = Math.Min(3, ctx.feed.Count);
                logText.text = string.Join("    ", ctx.feed.GetRange(ctx.feed.Count - cnt, cnt));

                for (int p = 0; p < 3; p++)
                {
                    Chara c = ctx.parts[p];
                    nameText[p].text = (c != null ? c.Name : "—") + (p == 0 ? "（你）" : "");
                    bool isLandlord = (p == landlord);
                    infoText[p].text = $"{(isLandlord ? "地主" : "农民")} · 剩 {eng.hands[p].Count} 张";
                    bool active = (p == eng.current);
                    frameImg[p].color = active ? C_ACTIVE : C_PANEL;
                    nameText[p].color = active ? new Color(1f, 0.92f, 0.55f, 1f) : Color.white;

                    if (ctx.lastPassed[p]) actionText[p].text = "不出";
                    else if (ctx.lastPlay[p] != null) actionText[p].text = "出了 " + ctx.lastPlay[p].cards.Count + " 张";
                    else actionText[p].text = "—";

                    SetPortrait(p, c);
                    RebuildBackFan(p);
                }

                RebuildTable();
                RebuildPiles();
                RebuildHand();
                backLabel.text = "卡背：" + DDZAssets.CurrentBackDisplay + " ▾";
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZBoard.Refresh", ex); }
        }

        private static void RebuildTable()
        {
            Clear(tableRoot);
            var eng = ctx.engine;
            if (eng.lastCombo == null)
            {
                var t = TextNode(tableRoot, "等待出牌…", 18, FontStyle.Normal, C_TEXT);
                PlaceLocal(t.gameObject, 0, 0, 300, 30);
                t.alignment = TextAnchor.MiddleCenter;
                return;
            }
            Combo cb = eng.lastCombo;
            int n = cb.cards.Count;
            float sp = 36f;
            float start = -(sp * (n - 1)) / 2f;
            for (int i = 0; i < n; i++)
                AddCard(tableRoot, DDZAssets.GetCardSprite(cb.cards[i]), start + i * sp, 6f, 58, 82);
            string who = eng.lastPlayer >= 0 ? ctx.parts[eng.lastPlayer].Name : "";
            var lbl = TextNode(tableRoot, who + " 出牌", 15, FontStyle.Normal, C_TEXT);
            PlaceLocal(lbl.gameObject, 0, -60, 360, 22);
            lbl.alignment = TextAnchor.MiddleCenter;
        }

        private static void RebuildBackFan(int p)
        {
            Clear(backRoot[p]);
            if (p == 0) return; // 玩家自己看得到手牌
            int n = ctx.engine.hands[p].Count;
            int show = Math.Min(n, 15);
            float maxW = PANEL_W - 18f;          // 面板内可用宽度（留出边距）
            float cardW = 30f;
            float spacing = show > 1 ? Mathf.Min(14f, (maxW - cardW) / (show - 1)) : 0f;
            float totalW = (show - 1) * spacing + cardW;
            float start = -totalW / 2f + cardW / 2f;   // 居中，保证整排落在面板内
            var back = DDZAssets.GetBackSprite();
            for (int i = 0; i < show; i++)
            {
                var g = Node(backRoot[p], "b");
                PlaceLocal(g, start + i * spacing, 6f, cardW, 44f);
                var img = g.AddComponent<Image>();
                img.sprite = back;
                img.raycastTarget = false;
                img.preserveAspect = true;
            }
            var t = TextNode(backRoot[p], "剩 " + n + " 张", 14, FontStyle.Bold, Color.white);
            PlaceLocal(t.gameObject, 0, -28, 120, 20);
            t.alignment = TextAnchor.MiddleCenter;
            var bfOutline = t.gameObject.AddComponent<Outline>();
            bfOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            bfOutline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static void RebuildPiles()
        {
            // 每位玩家出过的所有牌（按出牌顺序累积），用于“牌山”展示全部出牌历史
            var hist = ctx.playHistory;
            for (int p = 0; p < 3; p++)
            {
                var root = pileRoot[p];
                if (root == null) continue;
                Clear(root);

                var lbl = TextNode(root, "牌山", 14, FontStyle.Normal, Color.white);
                PlaceLocal(lbl.gameObject, 0, 62f, 120, 18);
                lbl.alignment = TextAnchor.MiddleCenter;
                var lbOutline = lbl.gameObject.AddComponent<Outline>();
                lbOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                lbOutline.effectDistance = new Vector2(1.5f, -1.5f);

                // 汇总该玩家出过的所有牌（并非只显示上一次）
                var cards = new List<Card>();
                if (hist != null && hist[p] != null)
                    foreach (var cb in hist[p])
                        if (cb != null) cards.AddRange(cb.cards);

                int n = cards.Count;
                if (n == 0)
                {
                    if (ctx.lastPassed[p])
                    {
                        var t = TextNode(root, "不出", 22, FontStyle.Bold, Color.white);
                        PlaceLocal(t.gameObject, 0, -6f, 120, 30);
                        t.alignment = TextAnchor.MiddleCenter;
                        var pkOutline = t.gameObject.AddComponent<Outline>();
                        pkOutline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                        pkOutline.effectDistance = new Vector2(1.5f, -1.5f);
                    }
                    continue;
                }

                // 自动换行的重叠堆叠：确保所有出过的牌全部可见（牌数最多约 17 张）
                float cw = 24f, ch = 34f;
                float spacing = 22f;           // 轻微重叠，紧凑且每张都能看到
                int maxPerRow = 9;
                int rows = (n + maxPerRow - 1) / maxPerRow;
                float rowGap = ch * 0.62f;
                float totalH = (rows - 1) * rowGap + ch;
                float topY = totalH / 2f - ch / 2f;
                for (int i = 0; i < n; i++)
                {
                    int row = i / maxPerRow;
                    int col = i % maxPerRow;
                    int inRow = Math.Min(maxPerRow, n - row * maxPerRow);
                    float rowW = (inRow - 1) * spacing + cw;
                    float x = -rowW / 2f + cw / 2f + col * spacing;
                    float y = topY - row * rowGap;
                    AddCard(root, DDZAssets.GetCardSprite(cards[i]), x, y, cw, ch);
                }
            }
        }

        private static void RebuildHand()
        {
            Clear(handRoot);
            var hand = ctx.engine.hands[0];
            int n = hand.Count;
            float avail = handRoot.GetComponent<RectTransform>().sizeDelta.x;
            float spacing = Mathf.Min(56f, n > 0 ? avail / n : 56f);
            float start = -(spacing * (n - 1)) / 2f;
            for (int i = 0; i < n; i++)
            {
                Card card = hand[i];
                bool sel = ctx.selected.Contains(card);
                var g = Node(handRoot, "card" + i);
                float x = start + i * spacing;
                float y = sel ? 20f : 0f;
                PlaceLocal(g, x, y, 62, 87);

                // 选中：绿色描边作为“牌底”，牌面图像置于其上（避免绿块覆盖牌面）
                if (sel)
                {
                    var border = Node(g, "border");
                    PlaceLocal(border, 0, 0, 70, 95);
                    var bimg = border.AddComponent<Image>();
                    bimg.color = C_GREEN;
                    bimg.raycastTarget = false;
                    border.transform.SetAsFirstSibling();
                }

                // 牌面图像（作为容器下的子节点，绘制在绿底之上）
                var img = Node(g, "img");
                PlaceLocal(img, 0, 0, 62, 87);
                var iimg = img.AddComponent<Image>();
                iimg.sprite = DDZAssets.GetCardSprite(card);
                iimg.raycastTarget = true;
                iimg.preserveAspect = true;

                var btn = g.AddComponent<Button>();
                btn.targetGraphic = iimg;
                btn.transition = Selectable.Transition.None;
                Card captured = card;
                btn.onClick.AddListener(() => ToggleSelect(captured));
            }
        }

        private static void ToggleSelect(Card card)
        {
            try
            {
                if (ctx.selected.Contains(card)) ctx.selected.Remove(card);
                else ctx.selected.Add(card);
                Refresh();
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZBoard.ToggleSelect", ex); }
        }

        // ---------- uGUI 辅助 ----------
        private static GameObject Node(GameObject parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent != null ? parent.transform : canvasGO.transform, false);
            return g;
        }

        private static GameObject AddPanel(GameObject parent, string name, float w, float h, Color color)
        {
            var g = Node(parent, name);
            var img = g.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = true;
            var rt = g.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(w, h);
            return g;
        }

        private static void AddCard(GameObject parent, Sprite spr, float x, float y, float w, float h)
        {
            var g = Node(parent, "c");
            PlaceLocal(g, x, y, w, h);
            var img = g.AddComponent<Image>();
            img.sprite = spr;
            img.raycastTarget = false;
            img.preserveAspect = true;
        }

        private static void Place(GameObject g, float x, float y, float w, float h)
        {
            var rt = g.GetComponent<RectTransform>() ?? g.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void PlaceLocal(GameObject g, float x, float y, float w, float h)
        {
            Place(g, x, y, w, h);
        }

        private static void Stretch(GameObject g)
        {
            var rt = g.GetComponent<RectTransform>() ?? g.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
        }

        private static void AddOutline(GameObject g, Color color, float w)
        {
            var o = Node(g, "outline");
            var rt = g.GetComponent<RectTransform>();
            PlaceLocal(o, 0, 0, rt.sizeDelta.x + w, rt.sizeDelta.y + w);
            var img = o.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            o.transform.SetAsFirstSibling();
        }

        private static void AddShadow(GameObject g, float w, float h, Vector2 off, Color color)
        {
            var s = Node(g.transform.parent != null ? g.transform.parent.gameObject : canvasGO, "shadow");
            PlaceLocal(s, off.x, off.y, w, h);
            var img = s.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            s.transform.SetSiblingIndex(g.transform.GetSiblingIndex());
        }

        private static Font LoadCJK()
        {
            try
            {
                var f = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 24);
                if (f != null) return f;
            }
            catch { }
            try { return Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            catch { return null; }
        }

        private static Text TextNode(GameObject parent, string txt, int size, FontStyle style, Color color)
        {
            var g = Node(parent, "txt");
            var t = g.AddComponent<Text>();
            t.text = txt;
            t.font = cjk;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.raycastTarget = false;
            var rt = g.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(200, 30);
            return t;
        }

        private static GameObject ButtonNode(GameObject parent, string label, int size, Action action)
        {
            var g = Node(parent, "btn");
            var img = g.AddComponent<Image>();
            img.color = new Color(0.20f, 0.45f, 0.72f, 1f);
            img.raycastTarget = true;
            var btn = g.AddComponent<Button>();
            btn.transition = Selectable.Transition.ColorTint;
            btn.targetGraphic = img;
            var t = Node(g, "label").AddComponent<Text>();
            t.text = label;
            t.font = cjk;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.color = Color.white;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            var trt = t.GetComponent<RectTransform>();
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = Vector2.zero;
            trt.sizeDelta = new Vector2(200, 30);
            if (action != null) btn.onClick.AddListener(() => action());
            return g;
        }

        private static void Clear(GameObject t)
        {
            if (t == null) return;
            var tr = t.transform;
            for (int i = tr.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(tr.GetChild(i).gameObject);
        }
    }
}
