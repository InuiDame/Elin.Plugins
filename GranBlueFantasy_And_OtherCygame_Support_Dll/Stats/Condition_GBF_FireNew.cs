using System;
using System.Collections.Generic;
using BepInEx;
using GBF.Modinfo;
using HarmonyLib;
using UnityEngine;

namespace GBF.Condition_GBF_FireNew
{
    /// <summary>
    /// 红莲的必杀：一定时间内提升自身攻击伤害。
    /// 数值由 Stat 表 elements 列提供（DMG / r_DMG 增伤）。
    /// 数据行：Stat id 170060 / alias ConGBFFire6；Element id 170070 / alias GBF_Fire6。
    /// </summary>
    public class ConGBFFire6 : Timebuff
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
    }

    /// <summary>
    /// 火的坚守：一定时间内提升自身防御力。
    /// 数值由 Stat 表 elements 列提供（r_PV / PV / life 增防）。
    /// 数据行：Stat id 170061 / alias ConGBFFire7；Element id 170071 / alias GBF_Fire7。
    /// </summary>
    public class ConGBFFire7 : Timebuff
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
    }
}
