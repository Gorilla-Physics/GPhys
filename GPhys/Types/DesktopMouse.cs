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

using GPhys.Types.Filmmaker;
using GPhys.Types.Objects;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types
{
    // +attack and +attack2 for people without hands. the click that picks a weapon doesn't also fire it.
    internal static class DesktopMouse
    {
        private static bool swallowed;
        internal static bool Swallowed => swallowed;

        private static bool Usable => HEVSuit.IsDesktop && Mouse.current != null && Plugin.Instance && !Plugin.Instance.menuEnabled &&
            !NpcPossession.Active && !FilmGPhysHost.InputBlocked && !ContextMenu.IsOpen;
        internal static bool Active => Usable && !GPhysGorTag.Vehicle;

        internal static bool Attack => Active && !swallowed && Mouse.current.leftButton.isPressed;
        internal static bool Attack2 => Active && !swallowed && Mouse.current.rightButton.isPressed;
        // what's in your hands stays quiet while you drive, what's bolted to the car doesn't.
        internal static bool VehicleAttack => Usable && GPhysGorTag.Vehicle && !swallowed && Mouse.current.leftButton.isPressed;
        internal static bool VehicleAttack2 => Usable && GPhysGorTag.Vehicle && !swallowed && Mouse.current.rightButton.isPressed;
        internal static bool AttackPressed => Active && !swallowed && Mouse.current.leftButton.wasPressedThisFrame;
        internal static bool Attack2Pressed => Active && !swallowed && Mouse.current.rightButton.wasPressedThisFrame;

        // guns that do something with right click get to keep it, the rest let it free the cursor.
        internal static bool Attack2IsTaken(GPhysHoldable held) => held && (held.TryGetComponent<Fists>(out _) || held.TryGetComponent<ToolGun>(out _) ||
            held.TryGetComponent<StasisCannon>(out _) || held.TryGetComponent<GravGun>(out _) || held.TryGetComponent<PhysGun>(out _) || held.TryGetComponent<TauCannon>(out _) ||
            held.TryGetComponent<SniperRifle>(out _) || held.TryGetComponent<Crossbow>(out _) || held.TryGetComponent<SMG>(out _) || held.TryGetComponent<PortalGun>(out _) ||
            held.TryGetComponent<Lua.GLuaWeapon>(out var scripted) && scripted.HasSecondary);

        // where the crosshair looks from. without a mouse that's just the gun.
        internal static Transform View(Transform muzzle) => HEVSuit.IsDesktop && Camera.main ? Camera.main.transform : muzzle;

        private static readonly RaycastHit[] hits = new RaycastHit[32];

        // the first thing under the crosshair that isn't you or what you're holding.
        internal static bool UnderCrosshair(Transform view, float range, out RaycastHit hit)
        {
            hit = default;
            var player = GorillaLocomotion.GTPlayer.Instance;
            var rig = GorillaTagger.Instance ? GorillaTagger.Instance.offlineVRRig : null;
            int count = Physics.RaycastNonAlloc(view.position, view.forward, hits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var at = hits[i].collider.transform;
                if (hit.collider && hits[i].distance >= hit.distance || player && at.IsChildOf(player.transform) || rig && at.IsChildOf(rig.transform)) continue;
                hit = hits[i];
            }
            return hit.collider;
        }

        // hl2 shoots from your eyes. we shoot from the gun, so turn the shot to end up where the crosshair is.
        internal static Vector3 AimFrom(Vector3 muzzle, Vector3 forward, float range = 200f)
        {
            if (!HEVSuit.IsDesktop || !Camera.main) return forward;
            var view = Camera.main.transform;
            Vector3 target = UnderCrosshair(view, range, out var hit) ? hit.point : view.position + view.forward * range;
            Vector3 to = target - muzzle;
            // something right up against the barrel would send it off sideways or backwards.
            return to.sqrMagnitude > .04f && Vector3.Angle(to, view.forward) < 45f ? to.normalized : view.forward;
        }

        // like the hud clearing IN_ATTACK: gone until both buttons come up.
        internal static void Swallow() => swallowed = true;

        internal static void Tick()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.isPressed && !mouse.rightButton.isPressed) swallowed = false;
        }
    }
}
