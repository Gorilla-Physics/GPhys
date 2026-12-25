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
using GPhys.Types.Blobulator;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Ep3Blob : GNPC
    {
        public const float ArmorHealth = 300.0f;
        public const float BrainHealth = 100.0f;
        public const float TouchDamage = 4.0f;
        public const float RegenerationTime = 15.0f;
        public const int DefaultParticles = 100;

        public override string NpcClass => "Hostile";

        public Ep3BlobSimulation Simulation { get; private set; }

        SphereCollider hitBox;
        float lastDamageTime;
        int maxSkin;
        Vector3 lastHitPoint;
        Vector3 lastHitDirection;
        bool hasHitPoint;

        public static Ep3Blob Create(Vector3 ground, int particles = DefaultParticles)
        {
            var go = new GameObject("npc_blob");
            go.transform.position = ground;
            var simulation = go.AddComponent<Ep3BlobSimulation>();
            simulation.ParticleCount = particles;
            var blob = go.AddComponent<Ep3Blob>();
            blob.Simulation = simulation;
            simulation.Spawn(ground, particles);
            return blob;
        }

        protected override void Start()
        {
            maxHealth = ArmorHealth + BrainHealth;
            deathCreatesRagdoll = false;
            if (Simulation == null) Simulation = GetComponent<Ep3BlobSimulation>();
            if (Simulation == null) Simulation = gameObject.AddComponent<Ep3BlobSimulation>();

            var body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            hitBox = gameObject.AddComponent<SphereCollider>();
            hitBox.radius = 0.3f;

            base.Start();

            Simulation.CollisionMask = groundLayer;
            Simulation.IgnoreCollider(hitBox);
            Simulation.TouchedTarget = OnTouchedTarget;
            Simulation.Melted = () => Destroy(gameObject);
            if (Simulation.TotalParticleCount == 0) Simulation.Spawn(transform.position, Simulation.ParticleCount);
            maxSkin = Mathf.Max(Simulation.LiveSkinCount, 1);
            lastDamageTime = Time.time;
            UpdateHitBox();
        }

        protected override void Think()
        {
            if (isDead || Simulation == null) return;
            if (Simulation.RemotePlayback)
            {
                UpdateHitBox();
                return;
            }
            Simulation.Target = FindTarget();
            UpdateHitBox();
            RegrowSkin();
        }

        void RegrowSkin()
        {
            if (currentHealth < maxHealth && Time.time - lastDamageTime > RegenerationTime)
            {
                int missing = maxSkin - Simulation.LiveSkinCount;
                if (missing > 0) Simulation.Regenerate(missing);
                Heal(maxHealth);
                lastDamageTime = Time.time;
            }
        }

        #region possession

        const float PossessedLungeRange = 8f;
        const float PossessedLungeTime = 1.5f;
        Transform possessedGoal, possessedVictim;
        float possessedLungeUntil;

        protected internal override Vector3? PossessedEyePosition => WorldSpaceCenter() + Vector3.up * .6f;
        protected internal override float PossessedCameraDistance => 3.5f;
        protected internal override float PossessedAttackInterval => PossessedLungeTime;
        protected internal override bool PossessedCanMelee => false;

        protected internal override void OnPossessed()
        {
            possessedLungeUntil = 0f;
            if (Simulation) Simulation.Target = null;
        }

        protected internal override void OnPossessionEnded()
        {
            if (Simulation) Simulation.Target = null;
        }

        // it only knows how to ooze after things, so dangle something in front of it.
        protected internal override bool DrivePossessedGround(Vector3 input, bool sprint, bool jump)
        {
            if (isDead || !Simulation || Simulation.RemotePlayback) return true;
            UpdateHitBox();
            RegrowSkin();
            if (Time.time < possessedLungeUntil && possessedVictim && AGrunt.IsAlive(possessedVictim))
            {
                if (npcTarget) AimAtNpc();
                return true;
            }
            if (input.sqrMagnitude < .01f)
            {
                Simulation.Target = null;
                return true;
            }
            if (!possessedGoal)
            {
                possessedGoal = new GameObject("npc_blob goal").transform;
                possessedGoal.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }
            possessedGoal.position = Simulation.CenterMeters + input.normalized * (SourceUnits.ToMeters(Simulation.StalkDistance) + 1.5f) + Vector3.up * .3f;
            Simulation.TargetHeight = PlayerTargetHeight;
            Simulation.Target = possessedGoal;
            if (sprint && Simulation.StalkState != Ep3BlobStalkState.Lunging) Simulation.Lunge();
            return true;
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !Simulation) return false;
            possessedVictim = PossessionAimVictim(aim, PossessedLungeRange);
            if (!possessedVictim || possessedVictim == transform) return false;
            possessedLungeUntil = Time.time + PossessedLungeTime;
            if (possessedVictim.TryGetComponent(out npcTarget)) Simulation.Target = AimAtNpc();
            else
            {
                Simulation.TargetHeight = PlayerTargetHeight;
                Simulation.Target = possessedVictim;
            }
            Simulation.Lunge();
            return true;
        }

        Transform AimAtNpc()
        {
            if (npcTargetProxy == null)
            {
                npcTargetProxy = new GameObject("npc_blob target").transform;
                npcTargetProxy.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }
            npcTargetProxy.position = NpcAimPoint(npcTarget, out float height);
            Simulation.TargetHeight = height;
            return npcTargetProxy;
        }

        #endregion possession

        const float NpcSearchInterval = 0.5f;
        float nextNpcSearch;
        GNPC npcTarget;
        Transform npcTargetProxy;
        readonly List<Collider> npcColliders = new List<Collider>();

        Transform FindTarget()
        {
            Vector3 center = Simulation.CenterMeters;
            Transform best = GlobalGorillaTransform;
            float bestDistance = best != null ? (best.position - center).sqrMagnitude : float.MaxValue;
            foreach (Transform head in RetroPlayerTargets.RemoteHeads())
            {
                float distance = (head.position - center).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = head;
                }
            }

            if (Time.time >= nextNpcSearch)
            {
                nextNpcSearch = Time.time + NpcSearchInterval;
                npcTarget = null;
                float nearest = float.MaxValue;
                foreach (GNPC npc in GNPC.TargetableNPCs.ToArray())
                {
                    if (npc == null || npc == this || npc is Ep3Blob || npc.IsDead || !npc.isActiveAndEnabled) continue;
                    float distance = (NpcAimPoint(npc, out _) - center).sqrMagnitude;
                    if (distance < nearest) { nearest = distance; npcTarget = npc; }
                }
            }
            if (npcTarget != null && (npcTarget.IsDead || !npcTarget.isActiveAndEnabled)) npcTarget = null;
            if (npcTarget != null)
            {
                Vector3 top = NpcAimPoint(npcTarget, out float height);
                if ((top - center).sqrMagnitude < bestDistance)
                {
                    if (npcTargetProxy == null)
                    {
                        npcTargetProxy = new GameObject("npc_blob target").transform;
                        npcTargetProxy.gameObject.hideFlags = HideFlags.HideAndDontSave;
                    }
                    npcTargetProxy.position = top;
                    Simulation.TargetHeight = height;
                    return npcTargetProxy;
                }
            }
            Simulation.TargetHeight = PlayerTargetHeight;
            return best;
        }

        Vector3 NpcAimPoint(GNPC npc, out float height)
        {
            npcColliders.Clear();
            npc.GetComponentsInChildren(false, npcColliders);
            Bounds bounds = new Bounds(npc.transform.position, Vector3.zero);
            bool any = false;
            foreach (Collider c in npcColliders)
            {
                if (c == null || c.isTrigger || !c.enabled) continue;
                if (!any) { bounds = c.bounds; any = true; } else bounds.Encapsulate(c.bounds);
            }
            if (!any) { height = PlayerTargetHeight; return npc.transform.position + Vector3.up * PlayerTargetHeight; }
            height = Mathf.Clamp(bounds.size.y, 0.3f, 2.0f);
            return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        }

        const float PlayerTargetHeight = 0.55f;

        void UpdateHitBox()
        {
            if (hitBox == null) return;
            Bounds bounds = Simulation.BoundsMeters;
            hitBox.center = transform.InverseTransformPoint(bounds.center);
            hitBox.radius = Mathf.Max(0.1f, 0.45f * Mathf.Min(bounds.size.x, bounds.size.z));
        }

        void OnTouchedTarget(Transform target)
        {
            if (isDead || target == null || target == possessedGoal) return;
            if (target == GlobalGorillaTransform)
            {
                if (GTHealth.Instance != null) GTHealth.Instance.Damage(TouchDamage, GTHealth.DamageType.Acid, "Blob");
                return;
            }
            if (target == npcTargetProxy)
            {
                if (npcTarget != null && !npcTarget.IsDead) RetroPlayerTargets.DamageTarget(npcTarget.transform, TouchDamage, GTHealth.DamageType.Acid, "Blob", this);
                return;
            }
            RetroPlayerTargets.DamageTarget(target, TouchDamage, GTHealth.DamageType.Acid, "Blob", this);
        }

        protected override void OnDestroy()
        {
            if (npcTargetProxy != null) Destroy(npcTargetProxy.gameObject);
            if (possessedGoal != null) Destroy(possessedGoal.gameObject);
            base.OnDestroy();
        }

        public override bool CanTakeDamageOfType(GTHealth.DamageType type) => type != GTHealth.DamageType.Acid;

        public override bool CanBleed => false;

        public override Color GetBloodColor() => Ep3BlobMaterial.SkinTint;

        public override Vector3 WorldSpaceCenter() => Simulation != null ? Simulation.CenterMeters : transform.position;

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            lastHitPoint = hitPoint;
            lastHitDirection = -normalHit;
            hasHitPoint = true;
            base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        protected override void OnTakeDamage(float damage)
        {
            lastDamageTime = Time.time;
            if (Simulation == null) return;
            float armor = Mathf.Max(0, currentHealth - BrainHealth);
            int targetSkin = Mathf.RoundToInt(maxSkin * Mathf.Clamp01(armor / ArmorHealth));
            int shed = Simulation.LiveSkinCount - targetSkin;
            if (armor > 0) shed = Mathf.Max(shed, 1);
            Vector3 point = hasHitPoint ? lastHitPoint : Simulation.CenterMeters + Random.insideUnitSphere * 0.2f;
            Vector3 direction = hasHitPoint ? lastHitDirection : Random.onUnitSphere;
            hasHitPoint = false;
            Simulation.Shed(shed, point, direction);
        }

        protected override void OnDie()
        {
            if (hitBox != null) hitBox.enabled = false;
            if (Simulation != null) Simulation.Die();
            else Destroy(gameObject);
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState() => Simulation != null ? Simulation.StalkState.ToString() : "None";

        public override void HandleForceChangeState(string newState)
        {
        }
    }
}
