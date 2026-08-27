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
                Destroy(gameObject, 0.01f);
                onHit?.Invoke(collision.contacts[0].point);
            }
        }

        public bool isThrowing = false;

        // wrote this code on mah birthday >:3
        public override void OnGripRelease(Vector3 velocity)
        {
            if(!isThrowing)
            {
                this.transform.FindBone("bugbait").gameObject.SetActive(false);
                isThrowing = true;
                Bait.CreateBait(velocity, transform.position, (Vector3 hitPoint) =>
                {
                    isThrowing = false;
                    this.transform.FindBone("bugbait").gameObject.SetActive(true);
                    Debug.Log($"Bugbait hit at {hitPoint}");
                    Antlion.BugbaitHit(hitPoint);
                    EmitSound(hitPoint, "bugbait_impact" + (RandomBool() ? 1 : 3));
                });
            }
            base.OnGripRelease(velocity);
        }

        public override void OnTrigger(Vector3 velocity)
        {
            if (!wasTriggered)
            {
                try
                {
                    Antlion.BugbaitHit(transform.position);
                    this.EmitSound("bugbait_squeeze" + RandomInt(1, 3));
                }
                catch (Exception e)
                {
                    Debug.LogError($"[GPhys] Error calling Antlion.BugbaitHit: {e.Message}");
                }
            }
            base.OnTrigger(velocity);
        }
    }
}
