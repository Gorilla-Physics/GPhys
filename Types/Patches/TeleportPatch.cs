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
    [HarmonyPatch(typeof(GTPlayer))]
    [HarmonyPatch("LateUpdate", MethodType.Normal)]
    internal class TeleportPatch
    {
        private static bool _isTeleporting = false,
            _rotate = false;
        private static Vector3 _teleportPosition;
        private static float _teleportRotation;
        private static bool _killVelocity;

        private static MethodInfo _leftHandMethod;
        private static MethodInfo _rightHandMethod;

        static TeleportPatch()
        {
            _leftHandMethod = typeof(GTPlayer).GetMethod("GetCurrentLeftHandPosition",
                BindingFlags.NonPublic | BindingFlags.Instance);
            _rightHandMethod = typeof(GTPlayer).GetMethod("GetCurrentRightHandPosition",
                BindingFlags.NonPublic | BindingFlags.Instance);
        }

        internal static bool Prefix(
            GTPlayer __instance,
            ref Vector3 ___lastPosition,
            ref Vector3[] ___velocityHistory,
            ref Vector3 ___lastHeadPosition,
            ref Vector3 ___lastLeftHandPosition,
            ref Vector3 ___lastRightHandPosition,
            ref Vector3 ___currentVelocity
        )
        {
            if (!_isTeleporting)
                return true;

            try
            {
                var rigidBody = __instance.GetComponent<Rigidbody>();
                if (rigidBody == null)
                {
                    _isTeleporting = false;
                    return true;
                }

                Vector3 correctedPosition = _teleportPosition - __instance.bodyCollider.transform.position + __instance.transform.position;

                if (_killVelocity)
                    rigidBody.velocity = Vector3.zero;

                __instance.transform.position = correctedPosition;

                if (_rotate)
                    __instance.Turn(_teleportRotation - __instance.headCollider.transform.rotation.eulerAngles.y);

                ___lastPosition = correctedPosition;
                ___velocityHistory = new Vector3[__instance.velocityHistorySize];
                ___lastHeadPosition = __instance.headCollider.transform.position;

                ___lastLeftHandPosition = (Vector3)_leftHandMethod.Invoke(__instance, null);
                ___lastRightHandPosition = (Vector3)_rightHandMethod.Invoke(__instance, null);

                ___currentVelocity = Vector3.zero;
                _isTeleporting = false;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _isTeleporting = false;
            }

            return true;
        }

        internal static void TeleportGTPlayer(PlayerPosition position, bool killVelocity = false) => TeleportGTPlayer(position.position, killVelocity);
        internal static void TeleportGTPlayer(Vector3 destinationPosition, bool killVelocity = false)
        {
            if (_isTeleporting)
                return;

            _killVelocity = killVelocity;
            _teleportPosition = destinationPosition;
            _isTeleporting = true;
            _rotate = true;
        }
    }
}
