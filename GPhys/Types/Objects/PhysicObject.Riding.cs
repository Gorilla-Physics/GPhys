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

using System.Collections.Generic;
using GorillaLocomotion;
using GorillaTagScripts;
using GPhys.Types.Maps.GoldSrc;
using HarmonyLib;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public partial class PhysicObject
    {
        private static readonly HashSet<PhysicObject> ActiveProps = new();
        private static readonly Dictionary<int, PhysicObject> PropSurfaces = new();
        private readonly List<MovingSurface> movingSurfaces = new();
        private readonly List<(Collider Player, Collider Prop)> ignoredForRoom = new();
        private int baseLayer;
        private bool ownsRoomLayer;
        private bool initialized;

        private void OnEnable()
        {
            if (initialized) RegisterProp();
        }

        private void OnDisable()
        {
            ActiveProps.Remove(this);
            foreach (var surface in movingSurfaces)
                if (surface) surface.enabled = false;
            RestoreRoomCollision();
        }

        private void OnDestroy()
        {
            foreach (var surface in movingSurfaces)
                if (surface) PropSurfaces.Remove(surface.GetID());
        }

        private void RegisterProp()
        {
            ActiveProps.Add(this);
            baseLayer = gameObject.layer;
            RefreshRiding(ModdingLockedMeasures.isInModdedLobby);
        }

        internal static void RefreshPropRiding(bool allowed)
        {
            foreach (var prop in ActiveProps) prop.RefreshRiding(allowed);
        }

        private void RefreshRiding(bool allowed)
        {
            if (allowed)
            {
                RestoreRoomCollision();
                if (!rb) return;
                foreach (var collider in rb.GetComponentsInChildren<Collider>(true))
                {
                    if (!collider.enabled || collider.isTrigger || collider is WheelCollider || collider.attachedRigidbody != rb) continue;
                    if (!collider.TryGetComponent<MovingSurface>(out var surface))
                    {
                        surface = GameBindings.MarkMovingSurface(collider.gameObject);
                        if (!surface) continue;
                        movingSurfaces.Add(surface);
                        PropSurfaces.Add(surface.GetID(), this);
                    }
                    if (PropSurfaces.TryGetValue(surface.GetID(), out var prop) && prop == this)
                        surface.enabled = true;
                }
                return;
            }

            foreach (var surface in movingSurfaces)
                if (surface) surface.enabled = false;
            if (!GTPlayer.Instance || ignoredForRoom.Count != 0 || !rb) return;
            if (!ImportedMapBody && !ownsRoomLayer)
            {
                gameObject.layer = 18;
                ownsRoomLayer = true;
            }
            var playerColliders = GTPlayer.Instance.GetComponentsInChildren<Collider>(true);
            foreach (var collider in rb.GetComponentsInChildren<Collider>())
            {
                if (collider.attachedRigidbody != rb || collider.isTrigger) continue;
                foreach (var player in playerColliders)
                {
                    if (player == collider || Physics.GetIgnoreCollision(player, collider)) continue;
                    Physics.IgnoreCollision(player, collider, true);
                    ignoredForRoom.Add((player, collider));
                }
            }
        }

        private void RestoreRoomCollision()
        {
            foreach (var pair in ignoredForRoom)
                if (PlayerPropCarry.IsActiveCollider(pair.Player) && PlayerPropCarry.IsActiveCollider(pair.Prop))
                    Physics.IgnoreCollision(pair.Player, pair.Prop, false);
            ignoredForRoom.Clear();
            if (ownsRoomLayer && gameObject.layer == 18) gameObject.layer = baseLayer;
            ownsRoomLayer = false;
        }

        [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.IsTouchingMovingSurface))]
        private static class PropContactPatch
        {
            private static void Postfix(ref int movingSurfaceId, ref bool __result)
            {
                if (!__result || !PropSurfaces.TryGetValue(movingSurfaceId, out var prop)) return;
                if (prop && prop.isActiveAndEnabled && ModdingLockedMeasures.isInModdedLobby &&
                    !PlayerPropCarry.IsLocallyHeld(prop.rb)) return;
                movingSurfaceId = -1;
                __result = false;
            }
        }

        [HarmonyPatch(typeof(VRRig), nameof(VRRig.AttachLocalPlayerToMovingSurface))]
        private static class PropRigPatch
        {
            private static bool Prefix(int __0)
            {
                if (!PropSurfaces.ContainsKey(__0)) return true;
                VRRig.DetachLocalPlayerFromMovingSurface();
                return false;
            }
        }
    }
}
