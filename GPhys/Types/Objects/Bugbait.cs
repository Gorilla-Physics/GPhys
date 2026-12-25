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

using Bhaptics.Tact;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Bugbait : ThrowableWeapon
    {
        public class Bait : MonoBehaviour
        {
            private bool hasHit;
            public Action<Vector3> onHit;
            public static Bait CreateBait(Vector3 velocity, Vector3 position, Action<Vector3> onHit)
            {
                GameObject bait = Instantiate(PrecacheAsset<GameObject>("BugbaitThrown_P"), position, Quaternion.identity);
                bait.layer = 18;
                bait.GetComponentInChildren<MeshCollider>().excludeLayers = LayerMask.GetMask(
                    "Gorilla Head",
                    "GorillaEquipmentContainer"
                );
                bait.GetComponentInChildren<MeshCollider>().includeLayers = LayerMask.GetMask(
    "Gorilla Object",
    "Default",
    "NoMirror");
                Rigidbody rb = bait.GetComponent<Rigidbody>();
                rb.velocity = velocity;
                Bait baitScript = bait.AddComponent<Bait>();
                baitScript.onHit = onHit;
                return baitScript;
            }

            public void OnCollisionEnter(Collision collision)
            {
                if (hasHit || collision.contactCount == 0) return;
                hasHit = true;
                Destroy(gameObject, .01f);
                onHit?.Invoke(collision.GetContact(0).point);
            }
        }

        public bool isThrowing = false;

        private int throwSequence;

        public override void OnGripRelease(Vector3 velocity)
        {
            if (!isThrowing && devHoldable && devHoldable.isMine && devHoldable.isHeld)
            {
                GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "bugbaitthrow",
                    GPhys.Types.Networking.WeaponNetworkMessage.FormatVector(velocity));
                ThrowBait(velocity, true);
            }
            base.OnGripRelease(velocity);
        }

        internal void ReplayThrow(string payload)
        {
            if (!string.IsNullOrEmpty(payload) && GPhys.Types.Networking.WeaponNetworkMessage.TryReadVector(payload, out var velocity) &&
                velocity.sqrMagnitude <= 10000f) ThrowBait(velocity, false);
        }

        private GameObject LocalBugbaitOwner
        {
            get
            {
                var player = GPhys.Abstracts.GNPC.GlobalGorillaTransform;
                return player ? player.gameObject : gameObject;
            }
        }

        private void ThrowBait(Vector3 velocity, bool authoritative)
        {
            if (isThrowing) return;
            var model = transform.FindBone("bugbait");
            if (!model) return;
            model.gameObject.SetActive(false);
            isThrowing = true;
            int sequence = ++throwSequence;
            void RestoreBait()
            {
                if (!this || sequence != throwSequence) return;
                isThrowing = false;
                if (model) model.gameObject.SetActive(true);
            }
            var bait = Bait.CreateBait(velocity, transform.position, hitPoint =>
            {
                RestoreBait();
                if (!this) return;
                if (authoritative && !Maps.Source.SourceEntityIO.NotifyBugbait(hitPoint, LocalBugbaitOwner, false))
                    Antlion.BugbaitHit(hitPoint);
                EmitSound(hitPoint, "bugbait_impact" + (RandomBool() ? 1 : 3));
            });
            Destroy(bait.gameObject, 8f);
            this.DelayedAction(8f, RestoreBait);
        }

        public override void OnTrigger(Vector3 velocity)
        {
            if (!wasTriggered && devHoldable && devHoldable.isMine)
            {
                try
                {
                    if (!Maps.Source.SourceEntityIO.NotifyBugbait(transform.position, LocalBugbaitOwner, true))
                        Antlion.BugbaitHit(transform.position);
                    this.EmitSound("bugbait_squeeze" + RandomInt(1, 3));
                }
                catch (Exception e)
                {
                    Log.Error($"Error calling Antlion.BugbaitHit: {e.Message}");
                }
            }
            base.OnTrigger(velocity);
        }
    }
}
