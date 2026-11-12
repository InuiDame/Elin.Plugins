using System;
using System.Collections.Generic;
using System.Linq;

namespace DDZChallenge
{
    /// <summary>
    /// 队友选取：优先随机一位 PC 阵营队友；没有则抓地图路人；再没有则生成一名临时角色。
    /// </summary>
    internal static class DDZCompanion
    {
        // 生成体候选物种 id（任一可用即可）
        private static readonly string[] SpawnIds = { "human", "elf", "dwarf", "half_elf", "liche", "farris" };

        /// <summary>
        /// 取得一名队友。返回 null 表示实在找不到（极端情况）。
        /// wasGenerated=true 时表示是临时生成体，对局结束后可由调用方清理。
        /// </summary>
        internal static Chara GetTeammate(Chara enemy, out bool wasGenerated)
        {
            wasGenerated = false;
            Chara pc = EClass.pc;
            if (pc == null) return null;

            // 1) 随机一位 PC 阵营队友（非自己、非对手）
            try
            {
                var allies = EClass._map.charas
                    .Where(c => c != null && c != pc && c != enemy && c.IsPCParty && c.IsAliveInCurrentZone)
                    .ToList();
                if (allies.Count > 0)
                    return allies[EClass.rnd(allies.Count)];
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZCompanion.ally", ex); }

            // 2) 抓路人：地图中任意其他存活角色
            try
            {
                var passers = EClass._map.charas
                    .Where(c => c != null && c != pc && c != enemy && c.IsAliveInCurrentZone)
                    .ToList();
                if (passers.Count > 0)
                    return passers[EClass.rnd(passers.Count)];
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZCompanion.passer", ex); }

            // 3) 生成一名临时角色
            try
            {
                foreach (var id in SpawnIds)
                {
                    if (!EClass.sources.charas.map.ContainsKey(id)) continue;
                    Chara c = CharaGen.Create(id, -1);
                    if (c == null) continue;
                    Zone zone = EClass._zone;
                    if (zone != null)
                    {
                        var p = pc.pos.GetNearestPoint(false, false, true, false);
                        zone.AddCard(c, p);
                    }
                    wasGenerated = true;
                    return c;
                }
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZCompanion.spawn", ex); }

            return null;
        }

        /// <summary>对局结束后清理临时生成的角色（失败静默）。</summary>
        internal static void CleanupIfGenerated(Chara c, bool wasGenerated)
        {
            if (!wasGenerated || c == null) return;
            try
            {
                if (EClass._map?.charas != null && EClass._map.charas.Contains(c))
                    EClass._map.charas.Remove(c);
            }
            catch (Exception ex) { DDZChallengePlugin.Warn("DDZCompanion.cleanup", ex); }
        }
    }
}
