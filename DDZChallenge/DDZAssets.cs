using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace DDZChallenge
{
    /// <summary>
    /// 资源加载：扑克牌面、卡背、角色头像。所有图片从本 Mod 目录（DLL 所在目录）的
    /// cards/ 与 cardbacks/ 子目录读取，缓存为 Sprite 供 uGUI 使用。
    /// 头像是直接复用 Elin 已加载的角色立绘 Sprite（Portrait.modPortraits）。
    /// </summary>
    internal static class DDZAssets
    {
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> portraitCache = new Dictionary<string, Sprite>();

        private static string ModRoot
            => Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? ".";

        // 卡背列表：文件名（BackNames）与显示名（BackDisplay）均为运行时从卡背目录
        // + cardbacks.json 动态生成。玩家可把任意 .png 放进 cardbacks/ 目录“自定义添加”新卡背，
        // 并在 cardbacks.json 中自由改名（JSON 会被自动回写，新增卡背也会自动补入）。
        public static string[] BackNames = { "back_01", "back_02", "back_03", "back_04", "back_05" };
        public static string[] BackDisplay = { "经典蓝", "绯红金", "森野绿", "秘术紫", "羊皮纸" };

        /// <summary>
        /// 重新扫描卡背目录并合并 cardbacks.json 中的显示名。
        /// 调用时机：插件加载时、以及每次打开棋盘时（以便玩家中途增删/改名卡背后即时生效，无需重启）。
        /// </summary>
        public static void ReloadBacks()
        {
            try
            {
                string dir = Path.Combine(ModRoot, "cardbacks");
                string jsonPath = Path.Combine(ModRoot, "cardbacks.json");

                // 1) 读取已有的显示名映射（玩家可编辑）
                var nameMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (File.Exists(jsonPath))
                {
                    try
                    {
                        var cfg = Newtonsoft.Json.JsonConvert.DeserializeObject<BackConfig>(File.ReadAllText(jsonPath));
                        if (cfg?.backs != null)
                            foreach (var e in cfg.backs)
                                if (!string.IsNullOrEmpty(e?.file))
                                    nameMap[e.file] = e.name ?? e.file;
                    }
                    catch (Exception ex) { WarnLocal("DDZAssets.ReloadBacks.parse", ex); }
                }

                // 2) 扫描卡背目录，自动发现玩家新增的卡背
                var files = new List<string>();
                if (Directory.Exists(dir))
                {
                    foreach (var f in Directory.GetFiles(dir, "*.png"))
                        files.Add(Path.GetFileNameWithoutExtension(f));
                }
                // 目录不存在或为空时回退到内置默认名，保证至少有 5 个基础卡背
                if (files.Count == 0)
                    files.AddRange(new[] { "back_01", "back_02", "back_03", "back_04", "back_05" });
                files = files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                files.Sort(StringComparer.OrdinalIgnoreCase);

                // 3) 组装显示名：已存在用玩家自定义名，新增用默认“卡背 N”
                var names = new List<string>();
                int auto = 1;
                foreach (var f in files)
                    names.Add(nameMap.ContainsKey(f) ? nameMap[f] : ("卡背 " + auto++));

                BackNames = files.ToArray();
                BackDisplay = names.ToArray();

                // 4) 回写配置：玩家自定义名 + 新发现的卡背一起写回，便于玩家改名
                try
                {
                    var outCfg = new BackConfig();
                    for (int i = 0; i < BackNames.Length; i++)
                        outCfg.backs.Add(new BackEntry { file = BackNames[i], name = BackDisplay[i] });
                    File.WriteAllText(jsonPath,
                        Newtonsoft.Json.JsonConvert.SerializeObject(outCfg, Newtonsoft.Json.Formatting.Indented));
                }
                catch (Exception ex) { WarnLocal("DDZAssets.ReloadBacks.write", ex); }
            }
            catch (Exception ex) { WarnLocal("DDZAssets.ReloadBacks", ex); }
        }

        private static void WarnLocal(string tag, Exception ex)
        {
            try { DDZChallengePlugin.Warn(tag, ex); } catch { }
        }

        private class BackEntry
        {
            public string file;
            public string name;
        }

        private class BackConfig
        {
            public List<BackEntry> backs = new List<BackEntry>();
        }

        public static int CurrentBackIndex
            => Mathf.Clamp(DDZChallengePlugin.CFG_CardBack.Value, 0, BackNames.Length - 1);

        public static string CurrentBackName => BackNames[CurrentBackIndex];
        public static string CurrentBackDisplay => BackDisplay[CurrentBackIndex];

        /// <summary>把一张牌映射到图片文件名（不含扩展名）。</summary>
        public static string CardFile(Card c)
        {
            if (c.isJoker)
                return c.rank == CardRank.JokerBig ? "joker_big" : "joker_small";
            string s = c.suit == Suit.Spade ? "spades"
                     : c.suit == Suit.Heart ? "hearts"
                     : c.suit == Suit.Club ? "clubs"
                     : "diamonds";
            return c.RankText + "_" + s;
        }

        public static Sprite GetCardSprite(Card c)
        {
            string f = CardFile(c);
            return Load(f, Path.Combine(ModRoot, "cards", f + ".png"));
        }

        public static Sprite GetBackSprite() => GetBackSprite(CurrentBackName);

        public static Sprite GetBackSprite(string name)
            => Load(name, Path.Combine(ModRoot, "cardbacks", name + ".png"));

        /// <summary>获取角色头像 Sprite（复用 Elin 已加载的立绘，与游戏内完全一致）。</summary>
        public static Sprite GetPortrait(Chara c)
        {
            if (c == null) return null;
            try
            {
                string id = c.GetIdPortrait();
                if (!string.IsNullOrEmpty(id))
                {
                    if (portraitCache.TryGetValue(id, out var cached)) return cached;
                    // 游戏内正解：Portrait.modPortraits.GetItem(id).GetObject()
                    var spr = PortraitGetItem(id);
                    if (spr != null) { portraitCache[id] = spr; return spr; }
                }
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZAssets.Portrait " + (c?.Name ?? "?"), ex); }

            // 回退：角色地图精灵（PCC 自捏角色或立绘缺失时仍显示头像）
            try { return c.GetSprite(); } catch { }
            return null;
        }

        /// <summary>通过反射调用 Elin 的 Portrait.modPortraits.GetItem(id).GetObject()，
        /// 取得与游戏中完全相同的立绘 Sprite（该字典在游戏启动时即同步加载完毕）。</summary>
        private static Sprite PortraitGetItem(string id)
        {
            try
            {
                var asm = typeof(EClass).Assembly;
                System.Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }
                var tPortrait = System.Linq.Enumerable.FirstOrDefault(
                    types,
                    (System.Func<System.Type, bool>)(t => t != null && t.Name == "Portrait" && t.GetField("modPortraits") != null));
                if (tPortrait == null) return null;

                var field = tPortrait.GetField("modPortraits",
                    BindingFlags.Public | BindingFlags.Static | BindingFlags.NonPublic);
                if (field == null) return null;
                var list = field.GetValue(null);
                if (list == null) return null;

                var tList = list.GetType();
                var getItem = tList.GetMethod("GetItem", new[] { typeof(string) })
                          ?? tList.GetMethod("GetItem", new[] { typeof(string), typeof(bool) });
                if (getItem == null) return null;

                object item = (getItem.GetParameters().Length == 2)
                    ? getItem.Invoke(list, new object[] { id, true })
                    : getItem.Invoke(list, new object[] { id });
                if (item == null) return null;

                var getObj = System.Linq.Enumerable.FirstOrDefault(
                    item.GetType().GetMethods(),
                    (System.Func<System.Reflection.MethodInfo, bool>)(m => m.Name == "GetObject" && m.GetParameters().Length == 0));
                if (getObj == null) return null;

                return getObj.Invoke(item, null) as Sprite;
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZAssets.PortraitGetItem " + id, ex); }
            return null;
        }

        private static Sprite Load(string key, string path)
        {
            if (cache.TryGetValue(key, out var sp)) return sp;
            Sprite result = null;
            try
            {
                if (File.Exists(path))
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    tex.LoadImage(bytes);
                    tex.filterMode = FilterMode.Bilinear;
                    result = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
                                          new Vector2(0.5f, 0.5f), 100f);
                    result.name = key;
                }
                else
                {
                    DDZChallengePlugin.Warn("DDZAssets.Load", new Exception("missing: " + path));
                }
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZAssets.Load " + key, ex); }
            cache[key] = result;
            return result;
        }
    }
}
