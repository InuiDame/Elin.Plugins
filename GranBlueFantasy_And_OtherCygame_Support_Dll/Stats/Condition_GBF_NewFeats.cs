using System;
using System.Collections.Generic;
using BepInEx;
using GBF.Modinfo;
using HarmonyLib;
using UnityEngine;

namespace GBF.Condition_GBF_NewFeats
{
    /// <summary>
    /// 「妖宴的除灵师」附带状态：不处于怨鬼时命中率 -40%。
    /// 数值由 Stat 表 elements 列（HIT,-40）提供；特长补丁在回合结束时按怨鬼状态增删。
    /// 数据行：Stat id 170058 / alias ConYouenMiss。
    /// </summary>
    public class ConYouenMiss : Timebuff
    {
        public override bool CanManualRemove => false;
        public override int GetPhase() => 0;

        public override void Tick()
        {
            // 由特长补丁每回合重新判定，此处不递减
        }

        public override void OnWriteNote(List<string> list)
        {
            list.Add("<color=red>命中率 -40%（无怨鬼）</color>");
        }
    }

    /// <summary>
    /// 「鬼气森然」赋予队友的防御加成：防御 +50%。
    /// 数值由 Stat 表 elements 列（r_PV,50）提供。
    /// 数据行：Stat id 170059 / alias ConKikiDefense。
    /// </summary>
    public class ConKikiDefense : Timebuff
    {
        public override bool AllowMultipleInstance => false;
        public override bool CanManualRemove => false;
        public override int GetPhase() => 0;

        public override void Tick()
        {
            if (value > 0)
                Mod(-1);
            else
                Kill();
        }

        public override void OnWriteNote(List<string> list)
        {
            list.Add("<color=green>防御 +50%（鬼气森然）</color>");
        }
    }
}
