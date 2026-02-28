// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
    /// Lets you grab virtual grenades from your chest and it will (lore wise) generate an actual grenade.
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

            Debug.Log("HEV Grenade Module equipped.");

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
            gren.transform.SetParent(hand.handTransform, true);
            gren.transform.localPosition = Vector3.zero;
            gren.transform.localRotation = Quaternion.identity;
            gren.GetComponent<Rigidbody>().isKinematic = true;
            currentGrenade = gren;

            Debug.Log("Grenade spawned (logic only, no prefab).");
            VRGUI.Instance.ShowCaptionsText($"Grenade spawned. Remaining: {currentGrenades}/{maxGrenades}", Color.yellow, 2f, false);
        }

        public void ThrowGrenade(Vector3 velocity, GameObject gren)
        {
            ExplosiveObject ex = gren.AddComponent<ExplosiveObject>();
            ex.explosionData.IsLethal = false;
            ex.explosionData.DamageAmount = 30f;
            ex.explosionData.ExplosionRadius = 5f;
            ex.explosionDelay = 3f;
            Debug.Log($"Grenade thrown with velocity: {velocity}");
        }

        private bool PlayerGrabbedGrenade(out HEVSuit.HEVHand hand)
        {
            // get the bodyCollider bottom based off of bounds, but not the exact bottom, more like the waist/chest area
            Vector3 chestPosition = bodyCollider.transform.position + Vector3.up * (bodyCollider.height * 0.5f - bodyCollider.radius);
            float grabRadius = 0.6f; // radius around chest to detect grab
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
            Debug.Log($"Grenade equipped. Current grenades: {currentGrenades}/{maxGrenades}");
        }
    }
}
