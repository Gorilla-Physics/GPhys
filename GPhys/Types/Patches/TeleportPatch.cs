// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using GorillaLocomotion;
using HarmonyLib;
using System.Threading.Tasks;
using System;
using UnityEngine;

namespace GPhys.Types.Patches
{
    internal class TeleportPatch
    {
        internal static void TeleportGTPlayer(Vector3 destinationPosition, bool killVelocity = false)
        {
            GTPlayer.Instance.TeleportTo(destinationPosition, Quaternion.identity, !killVelocity);
        }
    }

    [HarmonyPatch(typeof(GTPlayer))]
    [HarmonyPatch("LateUpdate", MethodType.Normal)]
    internal class GayPatch
    {
        private static bool _isTeleporting,
            _rotate;

        private static Vector3 _teleportPosition;
        private static float _teleportRotation;
        private static bool _killVelocity;
        public static int layer = 29, layerMask = 1 << layer;
        public static bool baseHeadIsTrigger, baseBodyIsTrigger;

        public static bool Prefix(GTPlayer __instance)
        {
            try
            {
                if (_isTeleporting)
                {
                    GTPlayer.Instance.locomotionEnabledLayers = layer;
                    GTPlayer.Instance.bodyCollider.isTrigger = true;
                    GTPlayer.Instance.headCollider.isTrigger = true;
                    var playerRigidBody = __instance.GetComponent<Rigidbody>();
                    if (playerRigidBody != null)
                    {
                        var correctedPosition = _teleportPosition - __instance.bodyCollider.transform.position +
                                                __instance.transform.position;

                        if (_killVelocity)
                            playerRigidBody.velocity = Vector3.zero;

                        __instance.transform.position = correctedPosition;
                        if (_rotate)
                            __instance.transform.rotation = Quaternion.Euler(0, _teleportRotation, 0);


                        Traverse.Create(__instance).Field("lastLeftHandPosition")
                            .SetValue(__instance.LeftHand.handFollower.transform.position);
                        Traverse.Create(__instance).Field("lastRightHandPosition")
                            .SetValue(__instance.LeftHand.handFollower.transform.position);

                        Traverse.Create(__instance).Field("lastPosition").SetValue(correctedPosition);
                        Traverse.Create(__instance).Field("lastOpenHeadPosition")
                            .SetValue(__instance.headCollider.transform.position);

                        GorillaTagger.Instance.offlineVRRig.transform.position = correctedPosition;
                    }

                    GTPlayer.Instance.headCollider.isTrigger = baseHeadIsTrigger;
                    GTPlayer.Instance.bodyCollider.isTrigger = baseBodyIsTrigger;
                    Task.Delay(250).ContinueWith(delegate
                    {
                        GTPlayer.Instance.locomotionEnabledLayers = GTPlayer.Instance.locomotionEnabledLayers;
                    });
                    _isTeleporting = false;
                    return true;
                }
            }
            catch (Exception e)
            {
                // uh oh that was a stinkekr
                Log.Chatty($"GayPatch.Prefix shrugged off {e.GetType().Name}: {e.Message}");
            }

            return true;
        }

        internal static void TeleportPlayer(Vector3 destinationPosition, float destinationRotation,
            bool killVelocity = true)
        {
            if (_isTeleporting)
                return;
            _killVelocity = killVelocity;
            _teleportPosition = destinationPosition;
            _teleportRotation = destinationRotation;
            _isTeleporting = true;
            _rotate = true;
        }

        internal static void TeleportPlayer(Vector3 destinationPosition, bool killVelocity = true)
        {
            if (_isTeleporting)
                return;

            _killVelocity = killVelocity;
            _teleportPosition = destinationPosition;
            _isTeleporting = true;
            _rotate = false;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(GTPlayer), "AntiTeleportTechnology")]
    public class GTPlayerAntiTeleportPatch
    {
        public static bool Prefix()
        {
            return false;
        }
    }
}
