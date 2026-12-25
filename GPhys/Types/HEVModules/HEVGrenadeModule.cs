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

using GPhys.Abstracts;
using GPhys.Types.Objects;
using Photon.Pun;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.HEVModules
{
    /// <summary>
    /// notice: moved to a diff system
    /// </summary>
    public class HEVGrenadeModule : HEVExtension
    {
        public int maxGrenades = 5;
        private int currentGrenades;
        public CapsuleCollider bodyCollider;
        public bool isHoldingGrenade = false;
        public GameObject currentGrenade;

        public override void OnExtensionEquiped()
        {
            currentGrenades = maxGrenades;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Grenade Module equipped.");
            sb.AppendLine($"Grenades available: {currentGrenades}/{maxGrenades}");
            VRGUI.Instance.ShowCaptionsText(sb.ToString(), Color.orange, 5f, false);

            Log.Info("HEV Grenade Module equipped.");

            bodyCollider = GorillaTagger.Instance.bodyCollider;
        }

        public override void OnHEVSuitUpdate()
        {
            if (PlayerGrabbedGrenade(out HEVSuit.HEVHand hand))
            {
                if (hand == null)
                    TrySpawnGrenade(hand);
            }

            if (isHoldingGrenade && currentGrenade != null)
            {
                if (hand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Grab) < 0.5f)
                {
                    // throw grenade
                    isHoldingGrenade = false;
                    currentGrenade.GetComponent<HL2Grenade>()?.PlayThrow();
                    currentGrenade.transform.SetParent(null, true);
                    Rigidbody rb = currentGrenade.GetComponent<Rigidbody>();
                    rb.isKinematic = false;
                    Vector3 throwVelocity = hand.Velocity * 1.5f;
                    rb.velocity = throwVelocity;
                    ThrowGrenade(throwVelocity, currentGrenade);
                    currentGrenade = null;
                }
            }
        }

        private void TrySpawnGrenade(HEVSuit.HEVHand hand)
        {
            if (currentGrenades <= 0)
            {
                VRGUI.Instance.ShowCaptionsText("No grenades left!", Color.red, 2f, false);
                return;
            }

            currentGrenades--;

            GameObject gren = GameObject.Instantiate(Plugin.Instance.GrenadePrefab);
            HL2Grenade.Apply(gren);
            gren.transform.SetParent(hand.handTransform, true);
            gren.transform.localPosition = Vector3.zero;
            gren.transform.localRotation = Quaternion.identity;
            gren.GetComponent<Rigidbody>().isKinematic = true;
            currentGrenade = gren;

            Log.Info("Grenade spawned (logic only, no prefab).");
            VRGUI.Instance.ShowCaptionsText($"Grenade spawned. Remaining: {currentGrenades}/{maxGrenades}", Color.yellow, 2f, false);
        }

        public void ThrowGrenade(Vector3 velocity, GameObject gren)
        {
            ExplosiveObject ex = gren.AddComponent<ExplosiveObject>();
            ex.explosionData.IsLethal = false;
            ex.explosionData.DamageAmount = 125f;
            ex.explosionData.ExplosionRadius = 5f;
            if (HL2Grenade.ExplosionClips.Length > 0) ex.explosionData.BoomSFX = HL2Grenade.ExplosionClips;
            ex.explosionDelay = 3f;
            Log.Info($"Grenade thrown with velocity: {velocity}");
        }

        private bool PlayerGrabbedGrenade(out HEVSuit.HEVHand hand)
        {
            Vector3 chestPosition = bodyCollider.transform.position + Vector3.up * (bodyCollider.height * 0.5f - bodyCollider.radius);
            float grabRadius = 0.6f; // how close to your chest a grab counts
            HEVSuit.HEVHand ClosestHand = hevSuit.HEVHands.getClosestHandBasedOffOfPositionAndCondition(chestPosition, (hand) => hand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Grab) > 0.5f);

            if (ClosestHand != null)
            {
                hand = ClosestHand;
            }
            else
            {
                hand = null;
            }
            return ClosestHand != null && Vector3.Distance(ClosestHand.handTransform.position, chestPosition) <= grabRadius;
        }

        public void EquipGrenade()
        {
            if (currentGrenades >= maxGrenades)
            {
                VRGUI.Instance.ShowCaptionsText("Grenade count is already full!", Color.red, 2f, false);
                return;
            }

            currentGrenades++;
            VRGUI.Instance.ShowCaptionsText($"Grenade added. Current: {currentGrenades}/{maxGrenades}", Color.green, 2f, false);
            Log.Info($"Grenade equipped. Current grenades: {currentGrenades}/{maxGrenades}");
        }
    }
}
