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

using System;
using GPhys.Types.Studio;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public sealed class GMan : StoryNpc
    {
        public bool VanishWhenUnseen = true;
        public float VanishDelay = 1f;
        GameObject briefcase;
        Rigidbody briefcaseBody;
        BoxCollider briefcaseCollider;
        bool briefcaseHeld;

        protected override string[] IdleLines { get; } = new[] { "trainride.gman_riseshine", "ep_01.gman_wellseeaboutthat", "citadel.gman_exit02" };
        public override string ClassName => "npc_gman";
        public override string FaceName => "GManFace";
        public override string LibraryName => "GManAnims";
        protected override string[] ActorAliases => new[] { "gman", "Gman" };
        public bool IsVanished { get; private set; }
        public int VanishCount { get; private set; }
        public bool HasBriefcase => briefcase != null;
        public bool BriefcaseHeld => briefcaseHeld;
        public GameObject Briefcase => briefcase;

        protected override void OnBodyBuilt()
        {
            base.OnBodyBuilt();
            BuildBriefcase();
        }

        void BuildBriefcase()
        {
            if (briefcase || Actor == null || Actor.Rig == null) return;
            var asset = StudioAssets.Face("gman_briefcase");
            if (asset == null) return;
            var rig = asset.Build(transform);
            briefcase = rig.gameObject;
            briefcase.name = "gman_briefcase";
            briefcase.transform.localRotation = new Quaternion(0, 90, 180, 1);
            briefcase.transform.localPosition = new Vector3(0, -0.2f, 0);
            foreach (var renderer in briefcase.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                renderer.localBounds = renderer.sharedMesh.bounds;
            foreach (var child in briefcase.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = gameObject.layer;
            AttachBriefcase();
        }

        void AttachBriefcase()
        {
            if (briefcase == null || Actor == null || Actor.Rig == null) return;
            StudioAnimLibrary.Attachment attachment = null;
            foreach (var a in Actor.Rig.Face.Attachments)
                if (string.Equals(a.name, "anim_attachment_RH", StringComparison.OrdinalIgnoreCase)) { attachment = a; break; }
            Transform parent = attachment != null ? Actor.Rig.Bones[attachment.bone] : Actor.Rig.Bone("ValveBiped.Bip01_R_Hand");
            if (parent == null) return;
            if (briefcaseCollider != null) briefcaseCollider.enabled = false;
            if (briefcaseBody != null)
            {
                briefcaseBody.isKinematic = true;
                briefcaseBody.useGravity = false;
            }
            briefcase.transform.SetParent(parent, false);
            if (attachment != null)
            {
                var local = attachment.local;
                briefcase.transform.localPosition = local.GetColumn(3);
                briefcase.transform.localRotation = Quaternion.LookRotation(local.GetColumn(2), local.GetColumn(1));
            }
            else
            {
                briefcase.transform.localPosition = Vector3.zero;
                briefcase.transform.localRotation = Quaternion.identity;
            }
            briefcase.transform.localScale = Vector3.one;
            briefcaseHeld = true;
        }

        public void DropBriefcase()
        {
            if (briefcase == null || !briefcaseHeld) return;
            briefcase.transform.SetParent(null, true);
            briefcaseHeld = false;
            if (briefcaseCollider == null) briefcaseCollider = briefcase.AddComponent<BoxCollider>();
            var mesh = briefcase.GetComponentInChildren<SkinnedMeshRenderer>();
            if (mesh != null)
            {
                briefcaseCollider.center = mesh.localBounds.center;
                briefcaseCollider.size = mesh.localBounds.size;
            }
            briefcaseCollider.enabled = true;
            if (briefcaseBody == null) briefcaseBody = briefcase.AddComponent<Rigidbody>();
            briefcaseBody.isKinematic = false;
            briefcaseBody.useGravity = true;
            briefcaseBody.mass = 4f;
            briefcaseBody.linearVelocity = Vector3.zero;
            briefcaseBody.angularVelocity = Vector3.zero;
        }

        public void PickupBriefcase()
        {
            if (briefcase == null) return;
            AttachBriefcase();
        }

        public void Vanish()
        {
            if (IsVanished || isDead) return;
            IsVanished = true;
            VanishCount++;
            unseenTime = 0f;
            StopChoreo();
            if (Actor != null && Actor.Rig != null) Actor.Rig.gameObject.SetActive(false);
            if (briefcase != null) briefcase.SetActive(false);
            if (hull != null) hull.enabled = false;
            if (agent != null)
            {
                if (agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = true;
                agent.enabled = false;
            }
        }

        public void Reappear()
        {
            if (!IsVanished) return;
            IsVanished = false;
            unseenTime = 0f;
            if (Actor != null && Actor.Rig != null) Actor.Rig.gameObject.SetActive(true);
            if (briefcase != null) briefcase.SetActive(true);
            if (hull != null) hull.enabled = true;
            if (agent != null)
            {
                agent.enabled = true;
                BindAgent();
            }
            if (Actor != null) Actor.PlayExpression(ExpressionForState(State));
        }

        bool PlayerCanSee()
        {
            var player = GlobalGorillaTransform;
            if (player == null) return true;
            Vector3 from = Maps.Source.SourcePlayerView.Lens(player);
            Vector3 target = Actor != null ? Actor.EyePosition() : WorldSpaceCenter();
            Vector3 delta = target - from;
            float distance = delta.magnitude;
            if (distance < .15f) return true;
            if (distance > 40f) return false;
            if (Vector3.Dot(player.forward, delta / distance) < .35f) return false;
            return ClearLine(from, target, transform);
        }

        protected override void Update()
        {
            base.Update();
            if (isDead || !VanishWhenUnseen || IsVanished) return;
            if (isBeingMindControlled || PlayerCanSee())
            {
                unseenTime = 0f;
                return;
            }
            unseenTime += Time.deltaTime;
            if (unseenTime >= VanishDelay) Vanish();
        }
    }
}
