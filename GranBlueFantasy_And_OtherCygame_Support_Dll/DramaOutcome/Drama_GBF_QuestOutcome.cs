using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GBF.dramaOutcome.Drama_GBF_QuestOutcome
{
    /// <summary>
    /// 三个新增剧情任务所需的剧本 invoke 函数。
    /// 调用方式：Drama 表中 action=i*，param=函数名()。
    /// </summary>
    internal class GBFQuestOutcome : DramaOutcome
    {
        private static int _berceauCloneUid = -1;

        private static bool SpawnZone(string id)
        {
            if (string.IsNullOrEmpty(id))
                return false;
            SpatialGen.Create(id, EClass.world.region, true);
            return true;
        }

        [ElinDramaActionInvoke]
        public static bool SpawnGBFCave(DramaManager dm, Dictionary<string, string> line, params string[] parameters)
        {
            return SpawnZone("cave_elona");
        }

        [ElinDramaActionInvoke]
        public static bool SpawnGBFRuin(DramaManager dm, Dictionary<string, string> line, params string[] parameters)
        {
            return SpawnZone("ruin");
        }

        [ElinDramaActionInvoke]
        public static bool SpawnGBFGrave(DramaManager dm, Dictionary<string, string> line, params string[] parameters)
        {
            return SpawnZone("GBF_Hidden_Graveyard");
        }

        /// <summary>玩家是否信仰地狱之戌亥羽未（cwl_inuidame）。以该神赐予的地狱犬之加护元素判定。</summary>
        [ElinDramaActionInvoke]
        public static bool CheckCwlInuiFaith(DramaManager dm, Dictionary<string, string> line, params string[] parameters)
        {
            try
            {
                var faith = EClass.pc?.faithElements;
                if (faith == null || faith.dict == null)
                    return false;
                if (faith.dict.ContainsKey(170028))
                    return true;
                foreach (var ele in faith.dict.Values)
                {
                    if (ele != null && ele.source != null && ele.source.alias == "cwl_inuidame")
                        return true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GBFQuest] CheckCwlInuiFaith: " + ex.Message);
            }
            return false;
        }

        /// <summary>生成贝尔索复制体（敌对 BOSS），并记录 uid 供后续判定死亡。</summary>
        [ElinDramaActionInvoke]
        public static bool SpawnBerceauClone(DramaManager dm, Dictionary<string, string> line, params string[] parameters)
        {
            try
            {
                int lv = Mathf.Max(40, EClass.pc.LV + 10);
                SpawnSetting setting = SpawnSetting.Boss("Berceau", null, lv);
                setting.hostility = SpawnHostility.Enemy;
                Point pos = EClass.pc.pos.GetNearestPoint(allowBlock: false, allowChara: false);
                Chara clone = EClass._zone.SpawnMob(pos, setting);
                if (clone == null)
                    return false;
                _berceauCloneUid = clone.uid;
                clone.PlayEffect("teleport");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GBFQuest] SpawnBerceauClone: " + ex.Message);
                return false;
            }
        }

        /// <summary>贝尔索复制体是否已被击败（不在地图上或已死亡）。</summary>
        [ElinDramaActionInvoke]
        public static bool IsBerceauCloneDead(DramaManager dm, Dictionary<string, string> line, params string[] parameters)
        {
            if (_berceauCloneUid <= 0)
                return false;
            try
            {
                Chara clone = EClass._zone?.map?.charas?.Find(c => c.uid == _berceauCloneUid);
                return clone == null || clone.isDead;
            }
            catch
            {
                return false;
            }
        }
    }
}
