using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using GorillaLocomotion;
using GPhys.Types.Campaign;

namespace GPhys.Types.Patches
{
    internal class TeleportPatch
    {
        internal static void TeleportGTPlayer(Vector3 destinationPosition, bool killVelocity = false)
        {
            GTPlayer.Instance.TeleportTo(destinationPosition, Quaternion.identity, !killVelocity);
        }
    }
}
