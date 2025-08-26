using GorillaLocomotion;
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
}
