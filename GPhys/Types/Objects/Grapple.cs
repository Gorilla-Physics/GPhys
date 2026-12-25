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

using UnityEngine;

namespace GPhys.Types.Objects
{
    internal sealed class Grapple
    {
        private Collider anchor;
        private Rigidbody anchorBody;
        private Vector3 localPoint;
        internal bool Tethered => anchor && anchor.enabled && anchor.gameObject.activeInHierarchy;
        internal Vector3 AnchorPoint => Tethered ? anchor.transform.TransformPoint(localPoint) : Vector3.zero;
        internal float Length { get; private set; }

        internal bool Attach(Collider surface, Vector3 point, Vector3 playerPoint, Rigidbody pullable)
        {
            if (!surface || surface.isTrigger) return false;
            anchor = surface;
            anchorBody = pullable;
            localPoint = surface.transform.InverseTransformPoint(point);
            Length = Mathf.Max(.85f, Vector3.Distance(playerPoint, point) * .95f);
            return true;
        }

        internal void AdjustLength(float amount) => Length = Mathf.Clamp(Length - amount, .8f, 32f);

        internal void Release()
        {
            anchor = null;
            anchorBody = null;
        }

        internal bool Step(Rigidbody player, Vector3 grip, float reelSpeed, float delta)
        {
            if (!Tethered || !player || player.isKinematic) return false;
            var point = AnchorPoint;
            Vector3 span = point - grip;
            float distance = span.magnitude;
            if (distance > 45f || distance < .001f) return false;
            Length = Mathf.Clamp(Length - reelSpeed * delta, .8f, 32f);
            bool dynamicAnchor = anchorBody && !anchorBody.isKinematic && anchorBody != player;
            var velocity = anchor.attachedRigidbody ? anchor.attachedRigidbody.GetPointVelocity(point) : Vector3.zero;
            var direction = span / distance;
            float rate = Vector3.Dot(velocity - player.GetPointVelocity(grip), direction);
            float stretch = distance - Length;
            if (stretch <= 0f) return true;
            float reducedMass = dynamicAnchor ? player.mass * anchorBody.mass / (player.mass + anchorBody.mass) : player.mass;
            float tension = Mathf.Clamp(stretch * 24f + rate * 6f, 0f, 32f) * reducedMass;
            player.AddForce(direction * tension);
            if (dynamicAnchor) anchorBody.AddForceAtPosition(-direction * tension, point);
            return true;
        }
    }
}
