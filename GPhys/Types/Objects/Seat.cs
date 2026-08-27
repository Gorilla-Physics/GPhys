using GorillaLocomotion;
using System;
using UnityEngine;
using UnityEngine.Events;
using GPhys.Abstracts;

namespace GPhys.Types.Objects
{
    public class Seat : GVehicle
    {
        public UnityEvent onPlayerEnter;
        public UnityEvent onPlayerLeave;

        public override void OnPlayerEnter()
        {
            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                Debug.Log("Non Modded lobbies are not allowed to use seats.");
                return;
            }

            GPhysGorTag.isInVehicle = true;
            GPhysGorTag.Vehicle = this;
            isPlayerControlling = true;

            if (GTPlayer.Instance != null)
                rotationLast = GTPlayer.Instance.turnParent.transform.rotation;

            onPlayerEnter?.Invoke();
        }

        public override void OnPlayerExit()
        {
            GPhysGorTag.isInVehicle = false;
            GPhysGorTag.Vehicle = null;
            isPlayerControlling = false; 

            onPlayerLeave?.Invoke();

            if (GTPlayer.Instance != null)
                GTPlayer.Instance.turnParent.transform.rotation = rotationLast;

            if (GorillaTagger.Instance?.rigidbody != null)
                GorillaTagger.Instance.rigidbody.isKinematic = false;

            if (GTPlayer.Instance != null && seatTransform != null)
            {
                Vector3 exitPosition = CalculateExitPosition();
                GTPlayer.Instance.transform.position = exitPosition;
            }
        }

        protected override void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction)
        {

        }

        protected override void UpdateVehicleAudio() { }
    }
}
