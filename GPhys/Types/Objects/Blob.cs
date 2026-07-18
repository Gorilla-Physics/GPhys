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
using GPhys.Types.Blobby;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using static UnityEngine.GraphicsBuffer;

namespace GPhys.Types.Objects
{
    public class Blob : GNPC
    {
        public override string NpcClass => "Evil"; // tf typa npc would it be?
        public GPhys.Types.Blobby.Blob ControlledBlob { get; private set; }
        public BlobDefinition Definition = new BlobDefinition();
        public bool FollowOnGroundPlaneOnly = true;
        public Transform Target;

        protected override void Start()
        {
            ControlledBlob = Blobulator.Instance.CreateBlob(transform.position, Definition);
            ControlledBlob.CollisionEntered += HandleCollisionEntered;
            ControlledBlob.ParticleTriggered += HandleParticleTriggered;
            base.Start();
        }
        void HandleCollisionEntered(BlobColliderProxy proxy, Collision collision)
        {
            Debug.Log($"Blob collided with {collision.gameObject.name} at {collision.contacts[0].point}");
        }

        void HandleParticleTriggered(BlobParticle particle, Collider other)
        {
            Debug.Log($"Blob particle {particle.Index} triggered with {other.gameObject.name}");
        }

        void OnDestroy()
        {
            if (ControlledBlob != null && Blobulator.Instance != null)
                Blobulator.Instance.UnregisterBlob(ControlledBlob);
        }
        void Update()
        {
            if (Target == null || ControlledBlob == null) return;

            var centroid = GetCentroid();
            var toTarget = Target.position - centroid;
            if (FollowOnGroundPlaneOnly)
                toTarget.y = 0f;

            ControlledBlob.ExternalForce = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized * 30 : Vector3.zero;
            transform.position = centroid;
        }
        Vector3 GetCentroid()
        {
            var particles = ControlledBlob.Particles;
            var sum = Vector3.zero;
            for (int i = 0; i < particles.Count; i++)
                sum += particles[i].Position;
            return sum / particles.Count;
        }
        public override string GetCurrentState()
        {
            throw new NotImplementedException();
        }

        public override void HandleForceChangeState(string newState)
        {
            throw new NotImplementedException();
        }

        protected override void HandleStateChange()
        {
            throw new NotImplementedException();
        }

        protected override void OnDie()
        {
            throw new NotImplementedException();
        }

        protected override void Think()
        {
            throw new NotImplementedException();
        }
    }
}
