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
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types
{
    [DefaultExecutionOrder(30100)]
    internal sealed class RemotePossessionView : MonoBehaviour
    {
        private NpcPossessionRig rig;
        private Animator animator;
        private GNPC actor;
        private int animation;
        private readonly HashSet<int> movementParameters = new();
        private PhysNetwork.PhysNetworking.PossessionPose pose;
        private float deadline;
        private readonly Dictionary<Renderer, bool> visibility = new();
        private float nextRigRefresh;
        internal string Owner { get; private set; }
        internal string ObjectId { get; private set; }
        internal bool Following => pose != null && Time.unscaledTime < deadline;

        internal void Bind(GNPC npc, string id, string owner)
        {
            actor = npc;
            animator = npc.GetComponentInChildren<Animator>(true);
            rig = new NpcPossessionRig(npc.transform, animator);
            if (animator)
                foreach (var parameter in animator.parameters)
                    if (parameter.type == AnimatorControllerParameterType.Float) movementParameters.Add(parameter.nameHash);
            ObjectId = id;
            Owner = owner;
        }

        internal void Accept(PhysNetwork.PhysNetworking.PossessionPose value)
        {
            if (!Following) nextRigRefresh = 0f;
            pose = value;
            deadline = Time.unscaledTime + 1.25f;
        }

        private void LateUpdate()
        {
            if (!Following)
            {
                if (pose != null) StopFollowing();
                return;
            }
            float blend = 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, pose.Position, blend),
                Quaternion.Slerp(transform.rotation, pose.Rotation, blend));
            if (actor && Mathf.Abs(actor.CurrentHealth - pose.Health) > .01f) actor.SetHealth(pose.Health);
            if (animator && animator.isInitialized)
            {
                if (animation != pose.Animation && pose.Animation != 0 && animator.HasState(0, pose.Animation))
                {
                    animation = pose.Animation;
                    animator.CrossFadeInFixedTime(animation, .075f);
                }
                SetMovement("MoveX", pose.MoveX);
                SetMovement("MoveY", pose.MoveY);
                SetMovement("MoveZ", pose.MoveZ);
                SetMovement("BIG_AE_MOVE", pose.Gait);
            }
            rig.Left?.ApplyPose(pose.Left);
            rig.Right?.ApplyPose(pose.Right);
            if (Time.unscaledTime < nextRigRefresh || GlobalPlayerManager.Instance == null) return;
            nextRigRefresh = Time.unscaledTime + .5f;
            foreach (var player in GlobalPlayerManager.Instance.ActiveRigs)
            {
                if (!player || player.isLocal || player.Creator?.UserId != Owner) continue;
                foreach (var renderer in player.GetComponentsInChildren<Renderer>(true))
                {
                    if (!visibility.ContainsKey(renderer)) visibility.Add(renderer, renderer.forceRenderingOff);
                    renderer.forceRenderingOff = true;
                }
                break;
            }
        }

        private void SetMovement(string parameter, float value)
        {
            int hash = Animator.StringToHash(parameter);
            if (movementParameters.Contains(hash)) animator.SetFloat(hash, value, .08f, Time.deltaTime);
        }

        internal void StopFollowing()
        {
            pose = null;
            foreach (var entry in visibility)
                if (entry.Key) entry.Key.forceRenderingOff = entry.Value;
            visibility.Clear();
        }

        private void OnDisable() => StopFollowing();
    }
}
