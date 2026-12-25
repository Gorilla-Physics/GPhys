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
using System.Collections.Generic;
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public sealed class RetroISlave : GNPC
    {
        internal const float WalkSpeed = 59.88873f * .019f * 15f / 33f;
        internal const float RunSpeed = 171.88567f * .019f;
        internal const string Model = "Assets/BundledAssets/GPhys/Models/retroslave/";
        private const string AudioRoot = "Assets/BundledAssets/GPhys/Audio/";
        private const string Voice = "Vortigaunt/retro/";
        private static readonly Dictionary<string, AudioClip> Sounds = new();
        private static readonly int Gait = Animator.StringToHash("Gait");
        private static readonly int[] Claws = { 7, 13, 21 };
        private static readonly int[] ChargeFrames = { 0, 4, 10, 15, 24, 29 };
        private enum State { Idle, Walk, Run, Claw, Charge, Flinch, Dead }

        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly Transform[] hands = new Transform[2];
        private readonly Vector3[] endpoints = new Vector3[2];
        private NavMeshAgent agent;
        private Animator animator;
        private AudioSource voice;
        private Transform enemy;
        private GameObject effectPrefab, effect;
        private readonly Beam[] beams = new Beam[2];
        private readonly Material[] beamMaterials = new Material[2];
        private Vector3 known;
        private State state;
        private string clip, squad;
        private float nextScan, nextPath, nextZap, nextIdle, lastSeen, start, end, coverUntil;
        private Vector3 coverPoint;
        private int nextEvent;
        private bool waitForProvocation, provoked;

        public override string NpcClass => "Xen-AlienForces";
        public override Vector3 EyePosition() => transform.position + Vector3.up * 1.216f;
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * .684f;
        public override Color GetBloodColor() => new(.22f, .55f, .08f);
        public override string GetCurrentState() => state.ToString();
        internal void ConfigureMap(MapEntity entity)
        {
            waitForProvocation = entity.HasFlag(64);
            squad = entity.Get("netname");
        }

        protected override void InitializeGNPC()
        {
            maxHealth = 30;
            isDangerous = true;
            deathCreatesRagdoll = false;
            GibType = "AlienGib";
            animator = GetComponentInChildren<Animator>();
            animator.applyRootMotion = false;
            agent = GetComponent<NavMeshAgent>();
            agent.updateRotation = false;
            voice = GetComponent<AudioSource>();
            voice.pitch = Random.Range(.85f, 1.11f);
            foreach (var bone in animator.GetComponentsInChildren<Transform>())
            {
                if (bone.name == "Bip01 L Hand") hands[0] = bone;
                if (bone.name == "Bip01 R Hand") hands[1] = bone;
            }
            effectPrefab = Plugin.Instance.LoadAsset<GameObject>(Model + "Retro ISlave Beams.prefab");
            nextIdle = Time.time + Random.Range(3f, 7f);
            Play("idle1");
            base.InitializeGNPC();
        }

        internal static float ScriptDuration(string name, float fallback) => name.ToLowerInvariant() switch
        {
            "walk" or "walk1" or "walk2" => 33f / 15f,
            "run" or "run1" => 25f / 25f,
            "idle1" or "idle2" => 32f / 15f,
            "idle3" => 19f / 15f,
            "grab" or "downup" => 64f / 20f,
            "pushup" or "updown" => 49f / 20f,
            "jibber" or "jabber" => 59f / 30f,
            _ => fallback
        };

        private bool OnMesh => agent.enabled && agent.isOnNavMesh;
        private static Vector3 Aim(Transform target) => target.TryGetComponent<GNPC>(out var npc) ? npc.WorldSpaceCenter() : target.position;
        private bool Hostile(Transform target) => AGrunt.IsAlive(target) &&
            (target.TryGetComponent<GNPC>(out var npc) ? npc != this && !npc.NpcClass.StartsWith("Xen-", StringComparison.OrdinalIgnoreCase)
            : RetroPlayerTargets.IsPlayer(target) && (!waitForProvocation || provoked));

        private bool Trace(Vector3 origin, Vector3 delta, float radius, out RaycastHit closest)
        {
            closest = default;
            float distance = delta.magnitude;
            if (distance < .001f) return false;
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(origin, radius, delta / distance, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(origin, delta / distance, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider || hit.distance >= nearest || hit.transform.IsChildOf(transform)) continue;
                nearest = hit.distance;
                closest = hit;
            }
            return closest.collider;
        }

        private static bool HitTarget(Collider hit, Transform target) =>
            hit.transform.IsChildOf(target) || AGrunt.HitTarget(hit) == target || target == GlobalGorillaTransform && GameBindings.IsPlayer(hit.gameObject);

        public override bool CanSee(Transform target) => target &&
            (!Trace(EyePosition(), Aim(target) - EyePosition(), 0, out var hit) || HitTarget(hit.collider, target));

        public override Transform Look()
        {
            Transform best = null;
            float range = 24f;
            Consider(GlobalGorillaTransform);
            foreach (var head in RetroPlayerTargets.RemoteHeads()) Consider(head);
            foreach (var npc in GNPC.TargetableNPCs) if (npc) Consider(npc.transform);
            return best;

            void Consider(Transform target)
            {
                if (!Hostile(target)) return;
                Vector3 delta = Aim(target) - EyePosition();
                if (delta.magnitude >= range || Vector3.Dot(delta.normalized, transform.forward) < -.3f || !CanSee(target)) return;
                range = delta.magnitude;
                best = target;
            }
        }

        protected override void Think()
        {
            SetNextThink(.1f);
            HearCombat();
            if (Time.time < end || state is State.Charge or State.Claw) return;
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + .25f;
                if (!Hostile(enemy) || Time.time - lastSeen > 5)
                {
                    var next = Look();
                    if (next && next != enemy) Alert(next);
                    enemy = next;
                }
                if (enemy && CanSee(enemy))
                {
                    known = enemy.position;
                    lastSeen = Time.time;
                }
            }
            if (!enemy)
            {
                Stop();
                state = State.Idle;
                if (Time.time >= nextIdle)
                {
                    Play("idle" + Random.Range(1, 4));
                    PlaySound(Voice + "slv_word" + Random.Range(1, 9));
                    nextIdle = Time.time + Random.Range(4f, 9f);
                }
                else if (clip == null || !clip.StartsWith("idle", StringComparison.Ordinal)) Play("idle1");
                return;
            }

            var delta = Aim(enemy) - WorldSpaceCenter();
            Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            float facing = Vector3.Dot(transform.forward, flat.normalized);
            bool visible = CanSee(enemy);
            if (visible && facing >= .7f && flat.magnitude <= 1.25f && Mathf.Abs(delta.y) < .65f)
                Begin(State.Claw, "attack1", 32f / 22f);
            else if (Time.time < coverUntil) Move(coverPoint, RunSpeed);
            else if (visible && facing >= .5f && delta.magnitude <= 15.2f && Time.time >= nextZap && ZapSlotAvailable())
                Begin(State.Charge, "zapattack1", 34f / 15f);
            else if (flat.magnitude > 1.05f || !visible)
                Move(known, flat.magnitude > 4f ? RunSpeed : WalkSpeed);
            else Stop();
        }

        private void Alert(Transform target)
        {
            PlaySound(Voice + new[] { "slv_alert1", "slv_alert3", "slv_alert4" }[Random.Range(0, 3)]);
            if (string.IsNullOrEmpty(squad)) return;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                if (npc is RetroISlave ally && ally && ally != this && !ally.IsDead && ally.squad == squad &&
                    (ally.transform.position - transform.position).sqrMagnitude < 9.728f * 9.728f)
                {
                    ally.provoked = true;
                    ally.enemy = target;
                    ally.known = target.position;
                    ally.lastSeen = Time.time;
                }
        }

        private bool ZapSlotAvailable()
        {
            if (string.IsNullOrEmpty(squad)) return true;
            int charging = 0;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                if (npc is RetroISlave ally && ally && ally != this && ally.squad == squad && ally.state == State.Charge &&
                    (ally.transform.position - transform.position).sqrMagnitude < 100f && ++charging >= 2) return false;
            return true;
        }

        private void HearCombat()
        {
            if (provoked) return;
            foreach (var noise in ScentManager.cachedScents)
                if (noise && noise.Duration > 0 && noise.ScentKind is ScentManager.Scents.Gunfire or ScentManager.Scents.Explosion &&
                    (noise.transform.position - transform.position).sqrMagnitude < 36f) { provoked = true; break; }
        }

        private void Move(Vector3 goal, float speed)
        {
            if (Time.time < nextPath) return;
            nextPath = Time.time + .25f;
            if (!OnMesh)
            {
                if (!NavMesh.SamplePosition(transform.position, out var ground, .4f, NavMesh.AllAreas)) return;
                agent.enabled = true;
                if (!agent.Warp(ground.position)) return;
            }
            if (!NavMesh.SamplePosition(goal, out var point, 1.4f, NavMesh.AllAreas)) return;
            Vector3 toward = point.position - transform.position;
            if (Trace(WorldSpaceCenter(), toward.normalized * Mathf.Min(toward.magnitude, 1.3f), .12f, out var hit) &&
                hit.collider.TryGetComponent<GoldSrcActor>(out var door)) door.TryOpenForMonster(gameObject);
            agent.speed = speed;
            agent.isStopped = false;
            agent.SetDestination(point.position);
        }

        private void Stop()
        {
            if (!OnMesh || agent.isStopped || !agent.updatePosition) return;
            agent.ResetPath();
            agent.isStopped = true;
        }

        private Vector3? possessedZapTarget;
        private bool possessedAction;
        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => possessedAction && Time.time < end;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? RunSpeed : WalkSpeed;

        private void Begin(State next, string name, float duration)
        {
            Stop();
            ClearBeams();
            state = next;
            start = Time.time;
            end = start + duration;
            nextEvent = 0;
            Play(name, true);
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead) return;
            bool possessed = isBeingMindControlled;
            if (!possessed && possessedAction)
            {
                possessedAction = false;
                possessedZapTarget = null;
                Begin(State.Idle, "idle1", 0f);
            }
            if (!canThink && !possessed)
            {
                ClearBeams();
                if (state is State.Charge or State.Claw) { state = State.Idle; end = 0; clip = null; }
                return;
            }
            bool moving = OnMesh && !agent.isStopped && agent.velocity.sqrMagnitude > .01f;
            Vector3 heading = moving ? agent.desiredVelocity : enemy ? enemy.position - transform.position : Vector3.zero;
            heading.y = 0;
            if (!possessed && heading.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading), 120f * Time.deltaTime);

            if (state == State.Claw)
            {
                while (nextEvent < Claws.Length && Time.time - start >= Claws[nextEvent] / 22f)
                {
                    nextEvent++;
                    bool hit = Trace(WorldSpaceCenter(), transform.forward * 1.33f, .22f, out var impact) && Damage(impact.collider, 10f, DamageType.Slash);
                    PlaySound("Zombie/claw_" + (hit ? "strike" + Random.Range(1, 4) : "miss" + Random.Range(1, 3)));
                }
            }
            else if (state == State.Charge)
            {
                while (nextEvent < ChargeFrames.Length && Time.time - start >= ChargeFrames[nextEvent] / 15f)
                {
                    int frame = ChargeFrames[nextEvent++];
                    if (frame == 24) Zap();
                    else if (frame == 29) ClearBeams();
                    else PowerUp();
                }
            }
            if (Time.time < end) return;
            if (state is State.Charge or State.Claw or State.Flinch)
            {
                possessedAction = false;
                possessedZapTarget = null;
                state = State.Idle;
                Play("idle1");
            }
            if (moving)
            {
                state = agent.speed == RunSpeed ? State.Run : State.Walk;
                animator.SetFloat(Gait, Mathf.Clamp(agent.velocity.magnitude / agent.speed, .15f, 1.15f));
                Play(state == State.Run ? "run1" : "walk1");
            }
            else if (state is State.Run or State.Walk) { state = State.Idle; Play("idle1"); }
        }

        private Vector3 Hand(int side) => hands[side] ? hands[side].position :
            WorldSpaceCenter() + transform.right * (side == 0 ? -.25f : .25f);

        private void PowerUp()
        {
            EnsureBeams();
            for (int i = 0; i < 2; i++)
            {
                Vector3 outward = (i == 0 ? -transform.right : transform.right) + Vector3.down * .7f;
                endpoints[i] = Trace(Hand(i), outward.normalized * 1.7f, 0, out var hit)
                    ? hit.point : WorldSpaceCenter() + transform.forward * .3f;
                SetBeam(i, .027f, new Color(.35f, 1f, .35f, .65f));
            }
            PlaySound(Voice + "zap4");
        }

        protected internal override float PossessedAttackInterval => 1f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            if (PossessedMovementLocked) return true;
            Begin(State.Charge, "zapattack1", 34f / 15f);
            possessedAction = true;
            possessedZapTarget = PossessionAimPoint(aim, 20f);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (PossessedMovementLocked) return true;
            Begin(State.Claw, "attack1", 32f / 22f);
            possessedAction = true;
            possessedZapTarget = null;
            return true;
        }

        private void Zap()
        {
            if (IsNetworkReplica) return;
            EnsureBeams();
            for (int i = 0; i < 2; i++)
            {
                Vector3 direction = possessedZapTarget.HasValue ? (possessedZapTarget.Value - Hand(i)).normalized :
                    enemy ? (Aim(enemy) - Hand(i)).normalized : transform.forward;
                endpoints[i] = Hand(i) + direction * 20f;
                if (Trace(Hand(i), direction * 20f, 0, out var hit))
                {
                    endpoints[i] = hit.point;
                    Damage(hit.collider, 10f, DamageType.Shock);
                }
                SetBeam(i, .047f, new Color(.7f, 1f, .5f, 1f));
            }
            PlaySound(Voice + "hw_shoot1");
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "islavezap", transform.position, endpoints[0], endpoints[1]);
            nextZap = Time.time + Random.Range(.5f, 4f);
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect != "islavezap" || (direction - point).sqrMagnitude > 529f ||
                (extra - point).sqrMagnitude > 529f) return;
            EnsureBeams();
            endpoints[0] = direction;
            endpoints[1] = extra;
            for (int i = 0; i < 2; i++)
                SetBeam(i, .047f, new Color(.7f, 1f, .5f, 1f));
            PlaySound(Voice + "hw_shoot1");
            this.DelayedAction(.2f, ClearBeams);
        }

        private bool Damage(Collider hit, float damage, DamageType kind)
        {
            if (hit.GetComponentInParent<GNPC>() is GNPC npc && Hostile(npc.transform))
            {
                npc.TakeDamage(damage, kind, "Retro ISlave");
                return true;
            }
            if (GameBindings.IsPlayer(hit.gameObject) && GTHealth.Instance && Hostile(GlobalGorillaTransform))
            {
                GTHealth.Instance.Damage(damage, kind, "Retro ISlave");
                return true;
            }
            if (Hostile(AGrunt.HitTarget(hit)) &&
                RetroPlayerTargets.DamageRemote(AGrunt.HitTarget(hit), damage, "Retro ISlave", this, kind)) return true;
            return GoldSrcActor.ApplyHit(hit, damage, gameObject);
        }

        private void EnsureBeams()
        {
            if (effect || !effectPrefab) return;
            effect = Instantiate(effectPrefab, transform);
            for (int i = 0; i < beams.Length; i++)
            {
                var child = effect.transform.Find(i == 0 ? "Left" : "Right");
                if (!child || !child.TryGetComponent<LineRenderer>(out var renderer)) continue;
                beamMaterials[i] = renderer.sharedMaterial;
                beams[i] = child.gameObject.AddComponent<Beam>();
            }
        }

        private void SetBeam(int side, float width, Color color)
        {
            if (!beams[side]) return;
            beams[side].Activate(new Beam.BeamInfo_t
            {
                m_nType = Beam.BeamInfo_t.BeamType.TE_BEAMTESLA,
                m_pStartEnt = hands[side],
                m_vecStart = Hand(side),
                m_vecEnd = endpoints[side],
                m_nModel = beamMaterials[side],
                m_flWidth = width * 2,
                m_flEndWidth = width * 2,
                m_Color = color,
                m_flAmplitude = 0.12f,
                m_flSpeed = 32f,
                m_flDamping = 1f,
            });
        }

        private void ClearBeams()
        {
            if (effect) { effect.SetActive(false); Destroy(effect); }
            effect = null;
            System.Array.Clear(beams, 0, beams.Length);
            System.Array.Clear(beamMaterials, 0, beamMaterials.Length);
        }

        public override bool CanTakeDamageOfType(DamageType type) => type != DamageType.Shock && base.CanTakeDamageOfType(type);

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0 || CurrentHealth <= 0) return;
            provoked = true;
            PlaySound(Voice + "slv_pain" + Random.Range(1, 3));
            if (!canThink || damage < 10f && state == State.Charge) return;
            if (CurrentHealth < 20 && enemy && OnMesh)
            {
                var away = Vector3.ProjectOnPlane(transform.position - enemy.position, Vector3.up).normalized;
                if (NavMesh.SamplePosition(transform.position + away * 3f, out var cover, 1.5f, NavMesh.AllAreas))
                { coverPoint = cover.position; coverUntil = Time.time + 2f; }
            }
            Begin(State.Flinch, "flinch2", 7f / 15f);
        }

        protected override void OnDie()
        {
            Stop();
            ClearBeams();
            if (agent) agent.enabled = false;
            if (TryGetComponent<Collider>(out var body)) body.enabled = false;
            state = State.Dead;
            PlaySound(Voice + "slv_die" + Random.Range(1, 3));
            Play("diesimple", true);
        }

        private void Play(string name, bool restart = false)
        {
            if (!restart && name == clip) return;
            clip = name;
            animator.CrossFadeInFixedTime("Base Layer." + name, .08f, 0, 0);
        }

        private void PlaySound(string name)
        {
            if (!Sounds.TryGetValue(name, out var sound))
                Sounds[name] = sound = Plugin.Instance.LoadAsset<AudioClip>(AudioRoot + name + ".wav");
            if (sound && voice) voice.PlayOneShot(sound);
        }

        public override void HandleForceChangeState(string name)
        {
            if (!canThink || IsDead) return;
            if (name.Equals("Zap", StringComparison.OrdinalIgnoreCase)) Begin(State.Charge, "zapattack1", 34f / 15f);
            else if (name.Equals("Claw", StringComparison.OrdinalIgnoreCase)) Begin(State.Claw, "attack1", 32f / 22f);
        }

        protected override void HandleStateChange() { }
    }
}
