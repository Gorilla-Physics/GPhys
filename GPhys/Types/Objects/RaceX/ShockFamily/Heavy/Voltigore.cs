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
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.ShockFamily.Heavy
{
    public sealed class Voltigore : VoltigoreFamily
    {
        internal const float Health = 320f;
        internal const float PunchDmg = 40f;
        internal const float BeamDamage = 50f;
        internal const string Attacker = "Voltigore";

        private const float MeleeDist = 128f;
        internal const float Walk = 71.043f * Unit * 25f / 48f;       
        internal const float Run = 240.121f * Unit * 50f / 36f;        
        private const int ChargeBeams = 3;
        private const float DeathBlastRadius = 160f * Unit;
        private const float DeathBlastInterval = .1f;

        private readonly Beam[] chargeBeams = new Beam[ChargeBeams];
        private VoltigoreChargedBolt bolt;
        private Transform[] attachments;
        private bool deathCharge;
        private float nextDeathBlast;

        protected override float MeleeDistance => MeleeDist;
        protected override float PunchDamage => PunchDmg;
        protected override bool FiresChargedBolt => true;
        protected override float WalkSpeed => Walk;
        protected override float RunSpeed => Run;
        protected override float MeleePitch => Random.Range(.95f, 1.05f);
        protected override float HullRadiusUnits => 80f;
        protected override float HullHeightUnits => 90f;
        protected override string AttackerName => Attacker;

        protected override void InitializeGNPC()
        {
            maxHealth = Health;
            VoltigoreChargedBolt.Precache();
            GibType = "AlienGib";
            FindAttachments();
            base.InitializeGNPC();
        }

        private void FindAttachments()
        {
            attachments = new Transform[ChargeBeams];
            var bones = GetComponentsInChildren<Transform>(true);
            foreach (var bone in bones)
            {
                string name = bone.name.ToLowerInvariant();
                int slot = name.Contains("hand") || name.Contains("arm")
                    ? name.Contains("l ") || name.Contains("left") ? 0 : 1
                    : name.Contains("head") ? 2 : -1;
                if (slot >= 0 && !attachments[slot]) attachments[slot] = bone;
            }
            for (int i = 0; i < attachments.Length; i++)
                if (!attachments[i]) attachments[i] = transform;
        }

        protected override void BeginChargedAttack()
        {
            ClearBeams();

            var converge = BoltOrigin();
            for (int i = 0; i < ChargeBeams; i++)
            {
                var host = new GameObject("VoltigoreChargeBeam");
                host.transform.SetParent(transform, false);
                var beam = chargeBeams[i] = host.AddComponent<Beam>();
                VoltigoreChargedBolt.Arc(beam, converge, attachments[i].position,
                    50f, 20f, new Color32(180, 16, 255, 255), attachments[i]);
            }

            bolt = VoltigoreChargedBolt.Launch(this, converge, transform.forward, isBeingMindControlled ? null : attackTarget);
            if (bolt) bolt.enabled = false;

            PlayClip("beamstart2", "assets/bundledassets/gphys/audio/debris/", Random.Range(1.40f, 1.60f));

            StartAction(Activity.Shock, "distanceattack", ShockTime, BoltEvent);
            PlayVoice("voltigore_attack_shock");
        }

        protected override void FireBolt()
        {
            if (!bolt) { ClearBeams(); return; }

            var shootPosition = BoltOrigin();
            var direction = PossessedAttackPoint.HasValue ? (PossessedAttackPoint.Value - shootPosition).normalized :
                attackTarget ? (AimAt(attackTarget) - shootPosition).normalized : transform.forward;

            bolt.transform.position = shootPosition;
            bolt.transform.rotation = Quaternion.LookRotation(direction);
            bolt.Release(direction);
            bolt = null;
            ClearBeams();
        }

        internal void ClearBeams()
        {
            for (int i = 0; i < chargeBeams.Length; i++)
            {
                if (chargeBeams[i]) chargeBeams[i].Stop(true);
                chargeBeams[i] = null;
            }
            if (bolt) Destroy(bolt.gameObject);
            bolt = null;
        }

        internal override void InterruptMapCombat()
        {
            ClearBeams();
            base.InterruptMapCombat();
        }

        protected override void FinishAction()
        {
            if (activity == Activity.Shock && actionEnd > 0f) ClearBeams();
            base.FinishAction();
        }

        protected override void OnDie()
        {
            ClearBeams();
            base.OnDie();
            deathCharge = true;
            nextDeathBlast = Time.time;
        }

        private void LateUpdate()
        {
            if (!deathCharge) return;
            if (Time.time >= nextDeathBlast)
            {
                nextDeathBlast = Time.time + DeathBlastInterval;
                DeathDischarge();
            }
            if (Time.time < actionEnd) return;
            deathCharge = false;
            Gib();
        }

        private void DeathDischarge()
        {
            var centre = transform.position + Vector3.up * (32f * Unit);
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                var source = centre;
                var outward = transform.right * side;

                float closest = float.PositiveInfinity;
                RaycastHit best = default;
                for (int ray = 0; ray < 6; ray++)
                {
                    var aim = (Random.onUnitSphere + outward * 1.4f + Vector3.down * .35f).normalized;
                    if (!Trace(source, aim, 512f * Unit, 0f, out var hit)) continue;
                    if (hit.transform.IsChildOf(transform)) continue;
                    if (hit.distance >= closest) continue;
                    closest = hit.distance;
                    best = hit;
                }
                if (!best.collider) continue;

                bool alive = best.collider.GetComponentInParent<GNPC>() ||
                    GameBindings.IsPlayer(best.collider.gameObject);
                var host = new GameObject("VoltigoreDeathArc");
                var beam = host.AddComponent<Beam>();
                VoltigoreChargedBolt.Arc(beam, centre, best.point,
                    30f, alive ? 128f : 192f, new Color32(180, 16, 255, 255));
                Destroy(host, .6f);
            }

            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (!npc || npc == this || npc.IsDead) continue;
                if ((npc.WorldSpaceCenter() - transform.position).sqrMagnitude > DeathBlastRadius * DeathBlastRadius)
                    continue;
                npc.TakeDamage(BeamDamage, DamageType.Shock, Attacker);
            }
            var player = GlobalGorillaTransform;
            var local = GorillaLocomotion.GTPlayer.Instance;
            if (player && local && local.headCollider) player = local.headCollider.transform;
            if (player && GTHealth.Instance &&
                (player.position - transform.position).sqrMagnitude <= DeathBlastRadius * DeathBlastRadius)
                GTHealth.Instance.Damage(BeamDamage, DamageType.Shock, Attacker);
        }
    }
}
