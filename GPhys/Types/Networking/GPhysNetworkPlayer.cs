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

using GPhys.Types.Objects;
using System;
using UnityEngine;

namespace GPhys.Types.Networking
{
    public class GPhysNetworkPlayer : MonoBehaviour
    {
        public VRRig ParentVRRig;

        public GPhysHoldable[] allHoldables;
        public GPhysHoldable currentHoldable;
        internal int SelectionFrame { get; private set; } = -1;

        private static readonly Func<Plugin, Transform, GameObject>[] HoldableFactories =
        {
            (plugin, parent) => plugin.SpawnToolGun(parent)?.gameObject,
            (plugin, parent) => plugin.SpawnPistol(parent),
            (plugin, parent) => plugin.SpawnAR2(parent),
            (plugin, parent) => plugin.SpawnGravGun(parent),
            (plugin, parent) => plugin.SpawnPhysGun(parent),
            (plugin, parent) => plugin.SpawnTauCannon(parent),
            (plugin, parent) => plugin.SpawnRocketLauncher(parent),
            (plugin, parent) => plugin.SpawnSMG(parent),
            (plugin, parent) => plugin.SpawnDisplacerCannon(parent),
            (plugin, parent) => plugin.SpawnStasisCannon(parent),
            (plugin, parent) => plugin.SpawnBugbait(parent),
            (plugin, parent) => plugin.SpawnShotgun(parent),
            (plugin, parent) => plugin.SpawnRevolver(parent),
            (plugin, parent) => plugin.SpawnCrossbow(parent),
            (plugin, parent) => plugin.SpawnCrowbarEquipped(parent),
            (plugin, parent) => plugin.SpawnFists(parent),
            (plugin, parent) => plugin.SpawnSniperRifle(parent),
            (plugin, parent) => plugin.SpawnPortalGun(parent),
        };

        internal const int GravityGunSlot = 3, PhysicsGunSlot = 4, FistsSlot = 15, SniperSlot = 16, PortalGunSlot = 17;
        internal static int SlotCount => HoldableFactories.Length;

        internal static GPhysHoldable[] CreateLocalHoldables()
        {
            var holdables = new GPhysHoldable[SlotCount];
            for (int i = 0; i < holdables.Length; i++)
                holdables[i] = Create(i, null);
            return holdables;
        }

        // one broken gun, say from a bundle that's older than the dll, shouldn't take the rest with it.
        private static GPhysHoldable Create(int slot, Transform parent)
        {
            try
            {
                var made = HoldableFactories[slot](Plugin.Instance, parent);
                if (made && made.TryGetComponent<GPhysHoldable>(out var holdable)) return holdable;
                Log.Error($"weapon {slot} didn't spawn, going without it. is the gphys bundle as new as the dll?");
            }
            catch (Exception e) { Log.Exception(e, $"weapon {slot} fell over, going without it. is the gphys bundle as new as the dll?"); }
            return null;
        }

        internal void SelectSlot(int slot)
        {
            if (slot < 0 || slot >= SlotCount)
            {
                NoHoldable();
                return;
            }
            if (slot < 0 || slot >= SlotCount || ParentVRRig == null || ParentVRRig.rightHandTransform == null) return;

            allHoldables ??= new GPhysHoldable[SlotCount];
            var holdable = allHoldables[slot];
            if (holdable == null)
            {
                holdable = Create(slot, ParentVRRig.rightHandTransform);
                if (holdable != null)
                {
                    holdable.isMine = false;
                    holdable.owner = this;
                    foreach (var source in holdable.GetComponentsInChildren<AudioSource>(true))
                        source.spatialBlend = 1f;
                    allHoldables[slot] = holdable;
                }
            }
            if (holdable && holdable.transform.parent != holdable.HandOn(ParentVRRig))
                holdable.transform.SetParent(holdable.HandOn(ParentVRRig), false);
            SetHoldable(holdable);
        }

        public void SetHoldable(GPhysHoldable h)
        {
            if (currentHoldable == h && (h == null || h.isHeld)) return;
            if (currentHoldable != null)
                currentHoldable.OnDeselect();

            currentHoldable = h;
            SelectionFrame = Time.frameCount;
            if (h != null)
                h.OnSelect();
        }

        public void NoHoldable() => SetHoldable(null);

        private void OnDisable() => NoHoldable();

        private void OnDestroy()
        {
            NoHoldable();
            if (allHoldables == null) return;
            foreach (var holdable in allHoldables)
                if (holdable != null && holdable.owner == this) Destroy(holdable.gameObject);
        }

        public void Init()
        {
            Log.Info("Initializing GPhysNetworkPlayer for " + ParentVRRig.playerNameVisible);
        }
    }
}
