using System;
using System.Collections.Generic;
using BepInEx;
using GBF.Modinfo;
using HarmonyLib;
using UnityEngine;

namespace GBF.Condition_GBF_Jinjin
{
    /// <summary>
    /// 净刃的防御降低：持续 3 回合，防御力 -50%。
    /// 具体数值由 Stat 表 elements 列（r_PV,-50）提供；此处仅作为可实例化的行为类。
    /// </summary>
    public class ConGBFJinjin : Timebuff
    {
        public override bool CanManualRemove => true;
        public override int GetPhase() => 0;

        public override void Tick()
        {
            if (value > 0)
                Mod(-1);
            else
                Kill();
        }

        public override BaseNotification CreateNotification()
        {
            return new NotificationBuff { condition = this };
        }

        public override void OnWriteNote(List<string> list)
        {
            list.Add("<color=red>防御 -50%</color>");
        }
    }
}
