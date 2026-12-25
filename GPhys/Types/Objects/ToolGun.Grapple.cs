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
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types.Objects
{
    public partial class ToolGun
    {
        private readonly Grapple grapple = new();
        private bool grappleHeld;
        internal bool Grappling => grappleHeld;
        private float grappleReel;

        private void GrappleTool(float trigger, bool inHand, bool left)
        {
            var player = GTPlayer.Instance;
            bool desktop = HEVSuit.IsDesktop;
            bool held = inHand && player && player.playerRigidBody && ModdingLockedMeasures.isInModdedLobby &&
                !GPhysGorTag.isInVehicle && trigger > .65f;
            if (!held)
            {
                DropGrapple();
                if (lineRenderer) lineRenderer.enabled = false;
                if (objectTypeText)
                    objectTypeText.text = ModdingLockedMeasures.isInModdedLobby ?
                        desktop ? "Hold left click to grapple. Scroll to reel." : "Hold trigger to grapple. Stick to reel." :
                        "Grappling is available in modded rooms";
                return;
            }

            if (!gunPoint) return;
            if (!grappleHeld)
            {
                if (FindToolHit(out var hit) && hit.distance < 32f &&
                    !PhysGun.IsPlayerCollider(hit.collider) && hit.rigidbody != player.playerRigidBody)
                    grapple.Attach(hit.collider, hit.point, player.playerRigidBody.worldCenterOfMass,
                        IsOwnedProp(hit.rigidbody) ? hit.rigidbody : null);
            }
            grappleHeld = true;
            var poller = ControllerInputPoller.instance;
            grappleReel = !desktop && poller ? 5f * (left ? poller.leftControllerPrimary2DAxis.y : poller.rightControllerPrimary2DAxis.y) : 0f;
            if (desktop && Mouse.current != null) grapple.AdjustLength(Mouse.current.scroll.ReadValue().y * .006f);
            if (lineRenderer)
            {
                lineRenderer.enabled = grapple.Tethered;
                if (grapple.Tethered)
                {
                    lineRenderer.SetPosition(0, gunPoint.position);
                    lineRenderer.SetPosition(1, grapple.AnchorPoint);
                }
            }
            if (objectTypeText) objectTypeText.text = grapple.Tethered ? $"Tether Â· {grapple.Length:F1} m" : "Release to aim again";
        }

        private void FixedUpdate()
        {
            if (!grapple.Tethered) return;
            var player = GTPlayer.Instance;
            if (!player || !ModdingLockedMeasures.isInModdedLobby || !player.playerRigidBody ||
                !grapple.Step(player.playerRigidBody, player.playerRigidBody.worldCenterOfMass, grappleReel, Time.fixedDeltaTime))
                DropGrapple();
        }

        private void DropGrapple()
        {
            grapple.Release();
            grappleHeld = false;
            grappleReel = 0f;
        }

        private void OnDisable() => DropGrapple();
    }
}
