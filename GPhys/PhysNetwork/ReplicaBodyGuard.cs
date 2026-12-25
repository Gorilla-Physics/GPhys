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
using UnityEngine.AI;

namespace GPhys.PhysNetwork
{
    internal sealed class ReplicaBodyGuard : MonoBehaviour
    {
        private const float HoldSeconds = 6f;
        private float until;
        private Rigidbody body;
        private NavMeshAgent agent;
        private NetworkedObject owner;

        private void Awake() => until = Time.unscaledTime + HoldSeconds;

        private void Start() => Apply();

        private void LateUpdate()
        {
            Apply();
            if (Time.unscaledTime >= until) enabled = false;
        }

        private void Apply()
        {
            if (!owner) owner = GetComponent<NetworkedObject>();
            if (owner && owner.isMine)
            {
                enabled = false;
                return;
            }

            if (!body) body = GetComponent<Rigidbody>();
            if (body && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
            if (body) body.interpolation = RigidbodyInterpolation.None;

            if (!agent) agent = GetComponent<NavMeshAgent>();
            if (!agent) return;
            agent.updatePosition = false;
            agent.updateRotation = false;
        }
    }
}
