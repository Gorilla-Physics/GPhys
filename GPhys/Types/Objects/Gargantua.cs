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
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;
using DamageType = GPhys.Types.GTHealth.DamageType;
using System.Collections;
using UnityEngine.Rendering;

namespace GPhys.Types.Objects
{
    public class Gargantua : GNPC
    {
        private static AudioClip[] _GargauntuaidleSoundsClips;
        internal static AudioClip[] GargauntuaidleSounds => _GargauntuaidleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("gar_idle1"),
            GSounds.Get("gar_idle2"),
            GSounds.Get("gar_idle3"),
            GSounds.Get("gar_idle4"),
            GSounds.Get("gar_idle5"),
        };
        private static AudioClip[] _GargauntuaalertSoundsClips;
        internal static AudioClip[] GargauntuaalertSounds => _GargauntuaalertSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("gar_alert1"),
            GSounds.Get("gar_alert2"),
            GSounds.Get("gar_alert3"),
        };
        private static AudioClip[] _GargauntuaattackSoundsClips;
        internal static AudioClip[] GargauntuaattackSounds => _GargauntuaattackSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("gar_attack1"),
            GSounds.Get("gar_attack2"),
            GSounds.Get("gar_attack3"),
        };
        private static AudioClip[] _GargauntuapainSoundsClips;
        internal static AudioClip[] GargauntuapainSounds => _GargauntuapainSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("gar_pain1"),
            GSounds.Get("gar_pain2"),
            GSounds.Get("gar_pain3"),
        };
        private static AudioClip[] _GargauntuaflameSoundsClips;
        internal static AudioClip[] GargauntuaflameSounds => _GargauntuaflameSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("gar_flameon1"),
            GSounds.Get("gar_flamerun1"),
            GSounds.Get("gar_flameoff1"),
        };
        private static AudioClip[] _GargauntuafootstepSoundsClips;
        internal static AudioClip[] GargauntuafootstepSounds => _GargauntuafootstepSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("gar_step1"),
            GSounds.Get("gar_step2"),
        };
        private static AudioClip[] _GargauntuastompSoundsClips;
        internal static AudioClip[] GargauntuastompSounds => _GargauntuastompSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("gar_stomp1"),
        };
        private static AudioClip[] _GargauntuadeathSoundsClips;
        internal static AudioClip[] GargauntuadeathSounds => _GargauntuadeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("gar_die1"),
            GSounds.Get("gar_die2"),
        };

        internal const float Unit = .016f;
        private const float AttackDistance = 140f * Unit;
        private const float FlameDistance = 330f * Unit;
        private const float SightDistance = 1024f * Unit;
        private const float ThinkStep = .1f;
        private const float SlashDamage = 30f;
        private const float FlameDamage = 5f;
        private const float StompDamage = 100f;
        private const string Attacker = "Gargantua";

        public override string NpcClass => "Xen-AlienForces";
        internal static bool IsGargantua(GNPC npc) => npc is Gargantua or ClassicGargantua;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] painSounds;
        public AudioClip[] footstepSounds;
        public AudioClip[] flameSounds;
        public AudioClip[] stompSounds;
        public AudioClip[] deathSounds;

        public event Action<string, int> ScriptEvent;

        private enum State { Idle, Chase, Swipe, Flame, Stomp, Flinch, Scripted, Dead }

        private static readonly string[] IdleClips = { "idle1", "idle1", "idle1", "idle2", "idle3", "idle4" };
        private static readonly float[] BloodColor = { .56f, .8f, .12f };
        private readonly Dictionary<string, float> clipLengths = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private NavMeshAgent agent;
        private CapsuleCollider hull;
        private Animator animator;
        private Transform enemy;
        private Vector3 lastSeenPosition;
        private float lastSeenUntil;
        private Vector3 moveTarget;
        private float moveSpeed;
        private float turnAnimationUntil;
        private State state;
        private string animationName;
        private float stateEnds;
        private float nextIdle;
        private float seeTime;
        private float flameTime;
        private float painTime;
        private float nextRicochet;
        private bool attackEventFired;
        private bool blastFlinch;
        private float flamePitch;
        private float flameYaw;
        private AudioClip[] breatheSounds;
        private AudioClip[] slashHitSounds;
        private AudioClip[] slashMissSounds;
        private AudioClip[] ricochetSounds;

        protected override void InitializeGNPC()
        {
            maxHealth = 800f;
            isMachineryOrPowerful = true;
            deathCreatesRagdoll = false;
            agent = GetComponent<NavMeshAgent>();
            hull = GetComponent<CapsuleCollider>();
            if (hull == null)
            {
                hull = gameObject.AddComponent<CapsuleCollider>();
                hull.radius = 1.23f;
                hull.height = 4.49f;
                hull.center = Vector3.up * (hull.height * .5f);
            }

            animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                {
                    string name = clip.name.Replace("garg.qc_skeleton_", "").Replace("Action", "");
                    clipLengths[name] = clip.length;
                }
                animator.gameObject.AddComponent<GargantuaAnimationEvents>().Owner = this;
            }
            else
            {
                Log.Warn("Gargantua prefab is missing its Animator Controller.");
            }

            InitializeEffects();
            breatheSounds = LoadClips("gar_breathe1", "gar_breathe2", "gar_breathe3");
            slashHitSounds = LoadClips("zombie_claw_strike1", "zombie_claw_strike2", "zombie_claw_strike3");
            slashMissSounds = LoadClips("zombie_claw_miss1", "zombie_claw_miss2");
            ricochetSounds = LoadClips("garg_ric_metal4", "garg_ric_metal6", "ric4", "ric5");

            if (agent != null)
            {
                agent.updatePosition = false;
                agent.updateRotation = false;
                agent.angularSpeed = 60f;
                if (!agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out var hit, 1.25f, agent.areaMask))
                {
                    transform.position = hit.position;
                    agent.enabled = true;
                }
            }
            seeTime = Time.time + 5f;
            flameTime = Time.time + 2f;
            nextIdle = Time.time + Random.Range(3f, 7f);
            Play("idle1");
            base.InitializeGNPC();
        }

        private void SyncAgentTransform()
        {
            if (isDead || agent == null || !agent.enabled || !agent.isOnNavMesh)
                return;

            if (state != State.Chase)
            {
                agent.isStopped = true;
                agent.nextPosition = transform.position;
                return;
            }

            if (agent.isStopped || agent.pathPending || agent.velocity.sqrMagnitude < .0001f)
                return;

            Vector3 agentPosition = agent.nextPosition;
            float drift = Vector3.Distance(transform.position, agentPosition);
            if (drift < .01f)
                return;

            float followSpeed = drift > .25f ? 18f : 10f;
            float blend = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, agentPosition, blend);
        }

        public override Vector3 EyePosition() => eyeAttachment != null
            ? eyeAttachment.position
            : transform.position + Vector3.up * 2.5f;

        public override Transform Look()
        {
            Transform nearest = null;
            float nearestDistance = SightDistance * SightDistance;
            foreach (Transform candidate in Targets())
            {
                GNPC npc = candidate.GetComponentInParent<GNPC>();
                if (npc != null && npc.NpcClass == NpcClass)
                    continue;

                Vector3 direction = TargetFootPosition(candidate) - transform.position;
                Vector3 horizontal = Vector3.ProjectOnPlane(direction, Vector3.up);
                if (direction.sqrMagnitude >= nearestDistance ||
                    Vector3.Dot(transform.forward, horizontal.normalized) < -.2f || !CanSee(candidate))
                    continue;

                nearest = candidate;
                nearestDistance = direction.sqrMagnitude;
            }
            return nearest;
        }

        public override bool CanSee(Transform target)
        {
            Vector3 point = AimPoint(target);
            return !Trace(EyePosition(), point, 0f, out var hit) || BelongsTo(hit.transform, target);
        }

        protected override void Think()
        {
            Vector3 offset = IsLivingTarget(enemy) ? AimPoint(enemy) - transform.position : Vector3.zero;
            bool seesEnemy = offset != Vector3.zero && offset.sqrMagnitude <= SightDistance * SightDistance &&
                Vector3.Dot(transform.forward, offset.normalized) >= -.2f && CanSee(enemy);

            if (!seesEnemy && state != State.Flame)
            {
                Transform visible = Look();
                if (visible != null)
                {
                    if (enemy != visible)
                    {
                        enemy = visible;
                        PlaySound(voiceSource, alertSounds, .9f);
                    }
                    seesEnemy = true;
                }
            }

            UpdateEye(seesEnemy);
            if (seesEnemy)
            {
                lastSeenPosition = TargetFootPosition(enemy);
                lastSeenUntil = Time.time + 5f;
            }
            else
            {
                seeTime = Time.time + 5f;
            }

            if (state == State.Flame)
            {
                RunFlameTask();
                return;
            }
            if (state == State.Swipe || state == State.Stomp || state == State.Flinch || state == State.Scripted)
            {
                if (Time.time < stateEnds)
                    return;
                SetState(State.Idle);
            }
            if (blastFlinch)
            {
                blastFlinch = false;
                SetState(State.Flinch);
                return;
            }

            if (seesEnemy)
            {
                Vector3 horizontal = Vector3.ProjectOnPlane(AimPoint(enemy) - transform.position, Vector3.up);
                float distance = horizontal.magnitude;
                FaceAgentPath();
                float facing = Vector3.Dot(transform.forward, horizontal.normalized);
                if (distance <= AttackDistance && facing >= .7f)
                    SetState(State.Swipe);
                else if (distance > AttackDistance && distance <= FlameDistance && facing >= .8f && Time.time >= flameTime)
                    SetState(State.Flame);
                else if (distance > AttackDistance && facing >= .7f && Time.time >= seeTime)
                    SetState(State.Stomp);
                else
                    Chase(lastSeenPosition, distance > FlameDistance);
                return;
            }
            if (Time.time < lastSeenUntil && Vector3.Distance(transform.position, lastSeenPosition) > .7f)
            {
                Chase(lastSeenPosition, false);
                return;
            }

            enemy = null;
            SetState(State.Idle);
            if (Time.time >= nextIdle)
            {
                Play(IdleClips[Random.Range(0, IdleClips.Length)], true);
                PlaySound(voiceSource, idleSounds, .9f);
                nextIdle = Time.time + Random.Range(3f, 7f);
            }
        }

        private const float WalkSpeed = 2.08f, RunSpeed = 9f;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? RunSpeed : WalkSpeed;

        private void Chase(Vector3 position, bool run)
        {
            SetState(State.Chase);
            moveTarget = position;
            moveSpeed = run ? RunSpeed : WalkSpeed;
            if (agent != null && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.speed = moveSpeed;
                agent.stoppingDistance = AttackDistance * .8f;
                if (NavMesh.SamplePosition(position, out var hit, 1.5f, agent.areaMask))
                    agent.SetDestination(hit.position);
                else
                    agent.ResetPath();
                FaceAgentPath();
            }
            if (Time.time >= turnAnimationUntil)
                Play(run ? "run" : "walk");
        }

        private void FaceAgentPath()
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh)
                return;

            Vector3 direction = agent.desiredVelocity;
            if (direction.sqrMagnitude <= .0001f && agent.hasPath)
                direction = agent.steeringTarget - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude <= .0001f)
                return;

            Quaternion target = Quaternion.LookRotation(direction);
            float signedAngle = Vector3.SignedAngle(transform.forward, direction.normalized, Vector3.up);
            float angle = Mathf.Abs(signedAngle);

            if (angle >= 75f && Time.time >= turnAnimationUntil)
            {
                string turnClip = signedAngle < 0f ? "180left" : "180right";
                turnAnimationUntil = Time.time + ClipLength(turnClip, .85f) * .8f;
                Play(turnClip, true);
            }

            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, 120f * ThinkStep);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isBeingMindControlled) return;
            bool onNavMesh = agent != null && agent.isOnNavMesh;
            if (!canThink && onNavMesh && !agent.isStopped)
                agent.isStopped = true;
            if (isDead || !canThink || state != State.Chase)
                return;
            if (onNavMesh)
            {
                FaceAgentPath();
                return;
            }
            Vector3 delta = Vector3.ProjectOnPlane(moveTarget - transform.position, Vector3.up);
            if (delta.magnitude <= AttackDistance * .8f || Vector3.Dot(transform.forward, delta.normalized) < .7f)
                return;

            Vector3 next = transform.position + transform.forward * (moveSpeed * Time.fixedDeltaTime);
            if (!Physics.Raycast(next + Vector3.up * .6f, Vector3.down, out var ground, 1.4f, groundLayer, QueryTriggerInteraction.Ignore) ||
                ground.transform.IsChildOf(transform) || ground.normal.y < .6f)
                return;
            Vector3 center = transform.position + Vector3.up * (hull.height * .5f);
            if (!Trace(center, center + next - transform.position, hull.radius * .8f, out _))
                transform.position = ground.point;
        }

        public override string GetCurrentState() => state.ToString();

        public override void HandleForceChangeState(string newState)
        {
            if (isDead || string.IsNullOrEmpty(newState))
                return;
            if (!Enum.TryParse(newState, true, out State requested) || !Enum.IsDefined(typeof(State), requested))
                PlaySequence(newState);
            else if (requested == State.Dead)
                ForceKill();
            else if (requested != State.Scripted)
                SetState(requested);
        }

        public bool PlaySequence(string sequence)
        {
            if (isDead || animator == null || !animator.HasState(0, StateHash(sequence)))
                return false;
            SetState(State.Scripted);
            Play(sequence, true);
            attackEventFired = false;
            stateEnds = Time.time + ClipLength(sequence, 1f) + .08f;
            return true;
        }

        private void SetState(State next)
        {
            if (state == next)
                return;
            if (state == State.Flame)
                StopFlames();
            state = next;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            if (state != State.Chase && agent != null && agent.isOnNavMesh)
            {
                agent.ResetPath();
                agent.isStopped = true;
                agent.Warp(transform.position);
            }
            attackEventFired = false;

            switch (state)
            {
                case State.Idle:
                    Play("idle1");
                    break;
                case State.Swipe:
                    StartAttack("Attack", 2.25f);
                    break;
                case State.Stomp:
                    StartAttack("stomp", .833f);
                    break;
                case State.Flame:
                    StartAttack("shootflames1", .667f);
                    break;
                case State.Flinch:
                    Play("Flinchheavy", true);
                    stateEnds = Time.time + ClipLength("Flinchheavy", 1.04f);
                    break;
                case State.Dead:
                    Play("die", true);
                    break;
            }
        }

        private void StartAttack(string clip, float duration)
        {
            Play(clip, true);
            stateEnds = Time.time + ClipLength(clip, duration) + .08f;
            if (Random.value < .3f)
                PlaySound(voiceSource, attackSounds, .9f);
        }

        private void Play(string clip, bool restart = false)
        {
            if (!restart && animationName == clip)
                return;
            animationName = clip;
            int hash = StateHash(clip);
            if (animator != null && animator.HasState(0, hash))
                animator.CrossFadeInFixedTime(hash, .08f, 0, 0f);
        }

        private static int StateHash(string clip) => Animator.StringToHash("Base Layer." + clip);
        private float ClipLength(string clip, float fallback) => clipLengths.TryGetValue(clip, out float length) ? length : fallback;

        internal void HandleAnimationEvent(AnimationEvent evt)
        {
            if (isDead || (!canThink && !isBeingMindControlled && state != State.Scripted))
                return;

            if (isBeingMindControlled && evt.intParameter is 1 or 5 && !possessedAttackPoint.HasValue) return;

            switch (evt.intParameter)
            {
                case 1 when !attackEventFired && (state == State.Swipe || state == State.Scripted):
                    attackEventFired = true;
                    Swipe();
                    break;
                case 5 when !attackEventFired && (state == State.Stomp || state == State.Scripted):
                    attackEventFired = true;
                    StompAttack();
                    seeTime = Time.time + 12f;
                    break;
                case 3:
                case 4:
                    Shake(transform.position, 4f, 3f, 1f, 750f * Unit);
                    PlaySound(bodySource, footstepSounds);
                    break;
                case 6:
                    PlaySound(voiceSource, breatheSounds);
                    break;
                case 1008:
                    PlaySound(voiceSource, idleSounds);
                    break;
                case 1003:
                    if (int.TryParse(evt.stringParameter, out int output))
                        ScriptEvent?.Invoke(animationName, output);
                    break;
            }
        }

        private void Swipe()
        {
            Vector3 start = transform.position + Vector3.up * (64f * Unit);
            Vector3 end = start + (transform.forward - transform.up * .3f) * (90f * Unit);
            Transform victim = null;
            if (Trace(start, end, 16f * Unit, out var hit))
            {
                end = start + (end - start).normalized * hit.distance;
                victim = ResolveTarget(hit.transform);
            }
            if (!IsLivingTarget(victim))
                victim = TargetAlongSegment(start, end, 16f * Unit);

            bool connected = victim != null;
            if (connected)
            {
                Hurt(victim, SlashDamage, DamageType.Slash);
                Vector3 impulse = -transform.right * (100f * Unit);
                if (victim == GlobalGorillaTransform)
                    GTHealth.Instance.DoLaunch(impulse);
                else if (victim.GetComponentInParent<Rigidbody>() is Rigidbody body)
                    body.AddForce(impulse, ForceMode.VelocityChange);
            }
            PlaySound(weaponSource, connected ? slashHitSounds : slashMissSounds, .57f, .07f);
        }

        private void RunFlameTask()
        {
            if (!flamesActive)
            {
                if (Time.time < stateEnds)
                    return;
                Play("shootflames2", true);
                StartFlames();
                flameTime = Time.time + 6f;
                stateEnds = Time.time + 4.5f;
            }
            if (Time.time >= stateEnds)
            {
                SetState(State.Idle);
                return;
            }

            Vector3? aim = possessedAttackPoint ?? (IsLivingTarget(enemy) ? AimPoint(enemy) : (Vector3?)null);
            Vector3 direction = aim.HasValue
                ? transform.InverseTransformDirection(aim.Value - (transform.position + Vector3.up * (64f * Unit)))
                : Vector3.forward;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;
            if (direction.magnitude > 400f * Unit || Mathf.Abs(yaw) > 60f)
            {
                stateEnds -= .5f;
                flameTime -= .5f;
            }

            UpdateFlames();
            flameYaw = Mathf.MoveTowardsAngle(flameYaw, Mathf.Clamp(yaw, -45f, 45f), 8f);
            flamePitch = Mathf.MoveTowardsAngle(flamePitch, pitch, 4f);
        }

        private void ApplyFlameDamage(Vector3 start, Vector3 end, Transform directHit)
        {
            float radius = Vector3.Distance(start, end) * .5f;
            Vector3 midpoint = (start + end) * .5f;
            foreach (Transform target in Targets())
            {
                GNPC npc = target.GetComponentInParent<GNPC>();
                if (npc != null && npc.NpcClass == NpcClass)
                    continue;
                if (target == directHit)
                {
                    Hurt(target, FlameDamage, DamageType.Burn);
                    continue;
                }
                Vector3 point = AimPoint(target);
                if ((point - midpoint).sqrMagnitude > radius * radius)
                    continue;

                Vector3 nearest = ClosestPoint(start, end, point);
                if (Trace(nearest, point, 0f, out var hit))
                {
                    if (!BelongsTo(hit.transform, target))
                        continue;
                    point = hit.point;
                }
                float damage = FlameDamage - Mathf.Max(0f, Vector3.Distance(nearest, point) / Unit - 64f) * .4f;
                if (damage > 0f)
                    Hurt(target, damage, DamageType.Burn);
            }
        }

        protected internal override float PossessedAttackInterval => 1.35f;

        private Vector3? possessedAttackPoint;
        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => possessedAttackPoint.HasValue;

        protected internal override void UpdatePossessedMotion(Vector3 localVelocity)
        {
            bool moving = localVelocity.sqrMagnitude > .01f;
            Play(!moving ? "idle1" : agent && agent.speed == RunSpeed ? "run" : "walk");
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            if (PossessedMovementLocked) return true;
            possessedAttackPoint = PossessionAimPoint(aim, SightDistance);
            SetState(State.Stomp);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (PossessedMovementLocked) return true;
            Vector3 point = PossessionAimPoint(aim, FlameDistance);
            if ((point - transform.position).sqrMagnitude <= AttackDistance * AttackDistance)
                SetState(State.Swipe);
            else if (Time.time >= flameTime) SetState(State.Flame);
            else return true;
            possessedAttackPoint = point;
            return true;
        }

        private void StompAttack()
        {
            Vector3 start = transform.position + Vector3.up * (60f * Unit) + transform.forward * (35f * Unit);
            Vector3? point = possessedAttackPoint ?? (IsLivingTarget(enemy) ? AimPoint(enemy) : (Vector3?)null);
            Vector3 aim = point.HasValue ? Vector3.ProjectOnPlane(point.Value - start, Vector3.up).normalized : transform.forward;
            if (aim == Vector3.zero)
                aim = transform.forward;
            Vector3 end = start + aim * SightDistance;
            if (Trace(start, end, 0f, out var hit, worldOnly: true))
                end = hit.point;
            StartCoroutine(RunStomp(start, end));
            Vector3 feet = transform.position;
            if (Trace(feet + Vector3.up * .08f, feet - Vector3.up * (20f * Unit),
                0f, out var floor, worldOnly: true))
                PlaceDecal(floor, stompDecal, 64f * Unit);
            Shake(transform.position, 12f, 100f, 2f, 1000f * Unit);
            PlaySound(weaponSource, stompSounds);
        }

        private System.Collections.IEnumerator RunStomp(Vector3 start, Vector3 end)
        {
            Vector3 direction = (end - start).normalized;
            float remaining = Vector3.Distance(start, end);
            float speed = 0f;
            float acceleration = 30f * Unit;
            Vector3 position = start;
            var struck = new HashSet<Transform>();
            var wave = new GameObject("Gargantua stomp");
            wave.transform.position = start;
            Destroy(wave, 5f);
            AudioSource buzz = AddSoundSource(wave, bodySource);
            buzz.clip = stompBuzz;
            buzz.loop = true;
            buzz.pitch = .55f;
            if (buzz.clip != null)
                buzz.Play();
            float nextTrail = 0f;
            var step = new WaitForFixedUpdate();
            while (remaining > .001f && wave != null)
            {
                yield return step;
                if (wave == null)
                    yield break;
                float dt = Time.fixedDeltaTime;
                acceleration += 1500f * Unit * dt;
                speed += acceleration * dt;
                float distance = Mathf.Min(remaining, speed * dt);
                Vector3 next = position + direction * distance;
                Vector3 from = GroundPosition(position) + Vector3.up * .45f;
                Vector3 to = GroundPosition(next) + Vector3.up * .45f;
                foreach (Transform target in Targets())
                {
                    Vector3 point = TargetFootPosition(target) + Vector3.up * .45f;
                    Vector3 nearest = ClosestPoint(from, to, point);
                    if ((point - nearest).sqrMagnitude <= .55f * .55f &&
                        !Trace(nearest, point, 0f, out _, worldOnly: true) && struck.Add(target))
                        Hurt(target, StompDamage, DamageType.Sonic);
                }
                remaining -= distance;
                position = next;
                wave.transform.position = GroundPosition(position);
                if (Time.time >= nextTrail)
                {
                    nextTrail = Time.time + .025f;
                    EmitStompTrail(wave.transform.position);
                }
            }
            Destroy(wave);
        }

        private Vector3 GroundPosition(Vector3 point)
        {
            return Trace(point + Vector3.up * .4f, point - Vector3.up * 8f, 0f, out var hit, worldOnly: true)
                ? hit.point
                : point;
        }

        private bool Trace(Vector3 start, Vector3 end, float radius, out RaycastHit nearest, bool worldOnly = false)
        {
            Vector3 delta = end - start;
            float length = delta.magnitude;
            nearest = default;
            if (length < .0001f)
                return false;

            int mask = worldOnly ? (int)groundLayer : Physics.DefaultRaycastLayers;
            var hits = radius > 0f
                ? Physics.SphereCastAll(start, radius, delta / length, length, mask, QueryTriggerInteraction.Ignore)
                : Physics.RaycastAll(start, delta / length, length, mask, QueryTriggerInteraction.Ignore);
            float distance = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if (hit.distance >= distance || hit.transform.IsChildOf(transform))
                    continue;
                if (worldOnly && ResolveTarget(hit.transform) != null)
                    continue;
                nearest = hit;
                distance = hit.distance;
            }
            return nearest.collider != null;
        }

        private static IEnumerable<Transform> Targets()
        {
            foreach (GNPC npc in GNPC.TargetableNPCs)
                if (npc != null && !npc.IsDead && npc.gameObject.activeInHierarchy && !AGrunt.IsAlienGrunt(npc))
                    yield return npc.transform;

            Transform player = GlobalGorillaTransform;
            if (player != null && GTHealth.Instance != null && GTHealth.Instance.currentHealth > 0f)
                yield return player;

            if (GlobalPlayerManager.Instance == null)
                yield break;
            foreach (VRRig rig in GlobalPlayerManager.Instance.ActiveRigs)
                if (rig != null && !rig.isLocal && rig.headMesh != null)
                    yield return rig.headMesh.transform;
        }

        private bool IsLivingTarget(Transform target)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
                return false;
            if (target.TryGetComponent(out GNPC npc))
                return !npc.IsDead && !AGrunt.IsAlienGrunt(npc);
            Camera camera = Camera.main;
            return camera == null || target != camera.transform ||
                (target == GlobalGorillaTransform && GTHealth.Instance != null && GTHealth.Instance.currentHealth > 0f);
        }

        private static Vector3 AimPoint(Transform target)
        {
            if (target.TryGetComponent(out GNPC npc))
            {
                Collider collider = npc.GetComponent<Collider>();
                if (collider != null && collider.enabled)
                    return collider.bounds.center;
                return target.position + Vector3.up * .55f;
            }
            if (target == GlobalGorillaTransform && GTPlayer.Instance != null && GTPlayer.Instance.bodyCollider != null)
                return GTPlayer.Instance.bodyCollider.bounds.center;
            return target.position - Vector3.up * .25f;
        }

        private static Vector3 TargetFootPosition(Transform target)
        {
            return target.TryGetComponent(out GNPC _) ? target.position : target.position - Vector3.up * 1.1f;
        }

        private static bool BelongsTo(Transform hit, Transform target)
        {
            if (target.TryGetComponent(out GNPC npc))
                return hit.GetComponentInParent<GNPC>() == npc;
            if (target == GlobalGorillaTransform)
                return GTPlayer.Instance != null && hit.IsChildOf(GTPlayer.Instance.transform);
            VRRig rig = target.GetComponentInParent<VRRig>();
            return rig != null && hit.IsChildOf(rig.transform);
        }

        private Transform ResolveTarget(Transform hit)
        {
            GNPC npc = hit.GetComponentInParent<GNPC>();
            if (npc != null)
                return npc != this && !npc.IsDead ? npc.transform : null;
            Transform player = GlobalGorillaTransform;
            if (player != null && BelongsTo(hit, player))
                return player;
            VRRig rig = hit.GetComponentInParent<VRRig>();
            return rig != null && !rig.isLocal && rig.headMesh != null ? rig.headMesh.transform : null;
        }

        private Transform TargetAlongSegment(Vector3 start, Vector3 end, float radius)
        {
            Transform result = null;
            float closest = float.PositiveInfinity;
            foreach (Transform target in Targets())
            {
                if (target == transform)
                    continue;
                Vector3 point = AimPoint(target);
                Vector3 nearest = ClosestPoint(start, end, point);
                float distance = (point - start).sqrMagnitude;
                if ((nearest - point).sqrMagnitude <= radius * radius && distance < closest && CanSee(target))
                {
                    result = target;
                    closest = distance;
                }
            }
            return result;
        }

        internal static Vector3 ClosestPoint(Vector3 start, Vector3 end, Vector3 point)
        {
            Vector3 direction = end - start;
            float lengthSquared = direction.sqrMagnitude;
            return lengthSquared > 0f
                ? start + direction * Mathf.Clamp01(Vector3.Dot(point - start, direction) / lengthSquared)
                : start;
        }

        private void Hurt(Transform victim, float damage, DamageType type)
        {
            if (victim == transform)
                return;
            if (victim.TryGetComponent(out GNPC npc))
                npc.TakeDamage(damage, type, Attacker);
            else if (victim == GlobalGorillaTransform)
                GTHealth.Instance.Damage(damage, type, Attacker);
            else RetroPlayerTargets.DamageRemote(victim, damage, Attacker, this, type);
        }

        public override bool DeflectProjectiles() => !isDead;

        internal static bool TakesFullDamage(DamageType type) =>
            type == DamageType.Blast || type == DamageType.Crush || type == DamageType.EnergyBeam;

        public override bool CanTakeDamageOfType(DamageType type) => TakesFullDamage(type);

        public override void TakeDamage(float damage) => base.TakeDamage(damage * .01f);

        internal void ApplyReplicatedDamage(float damage, string attacker)
        {
            lastAttacker = attacker;
            base.TakeDamage(damage);
        }

        public override void TakeDamage(float damage, DamageType type)
        {
            if (type == DamageType.Blast && !isDead)
                blastFlinch = true;
            if (TakesFullDamage(type))
                base.TakeDamage(damage, type);
            else
                base.TakeDamage(damage * .01f);
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal)
        {
            if (isDead)
                return;
            if (TakesFullDamage(type))
            {
                OnBleedEffect(point);
                TakeDamage(damage, type);
            }
            else if (Time.time >= nextRicochet)
            {
                nextRicochet = Time.time + .1f;
                SpawnRic(point, normal.sqrMagnitude > .001f ? Quaternion.LookRotation(normal) : Quaternion.identity, false);
                PlaySound(bodySource, ricochetSounds, 1f, .05f);
            }
        }

        public override void OnBleedEffect(Vector3 hit, float size = 1f) => BloodSystem.SplashBlood(hit, size, BloodColor);

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0f || Time.time < painTime || currentHealth <= 0f)
                return;
            PlaySound(voiceSource, painSounds, .9f);
            painTime = Time.time + Random.Range(2.5f, 4f);
        }

        protected override void OnDie()
        {
            SetState(State.Dead);
            if (agent != null)
                agent.enabled = false;
            if (eye != null)
                eye.enabled = false;
            PlaySound(voiceSource, deathSounds, .9f);
            StartCoroutine(DeathEffect());
        }

        private const string EffectsPath = "assets/bundledassets/gphys/models/bettergarg/effects/";
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int SpriteTexture = Shader.PropertyToID("_Sprite");
        private static readonly Color OuterFlame = new Color(1f, .51f, .25f, .75f);
        private static readonly Color InnerFlame = new Color(.13f, .48f, 1f, .72f);
        private static Mesh quad;
        private static Mesh[] fragmentMeshes;
        private readonly Transform[] flameAttachments = new Transform[2];
        private readonly LineRenderer[] beams = new LineRenderer[4];
        private readonly Light[] flameLights = new Light[2];
        private MaterialPropertyBlock properties;
        private Transform eyeAttachment;
        private Transform spine;
        private Quaternion animatedSpineRotation;
        private Quaternion aimedSpineRotation;
        private Renderer eye;
        private float eyeBrightness;
        private AudioSource voiceSource;
        private AudioSource bodySource;
        private AudioSource weaponSource;
        private AudioSource flameSource;
        private AudioClip stompBuzz;
        private Material glowMaterial;
        private Material steamMaterial;
        private Material scorchMaterial;
        private Texture2D[] scorchTextures;
        private Texture2D stompDecal;
        private GameObject metalGibs;
        private ParticleSystem streaks;
        private ParticleSystem stompTrail;
        private bool flamesActive;
        private float nextFlameImpact;

        private void InitializeEffects()
        {
            properties = new MaterialPropertyBlock();
            foreach (Transform bone in GetComponentsInChildren<Transform>(true))
            {
                switch (bone.name)
                {
                    case "EyeGlow": eyeAttachment = bone; break;
                    case "RightFlame": flameAttachments[0] = bone; break;
                    case "LeftFlame": flameAttachments[1] = bone; break;
                    case "Bip01 Spine": spine = bone; break;
                }
            }

            voiceSource = GetComponent<AudioSource>();
            if (voiceSource == null)
                voiceSource = gameObject.AddComponent<AudioSource>();
            voiceSource.spatialBlend = 1f;
            voiceSource.minDistance = 2f;
            voiceSource.maxDistance = 40f;
            voiceSource.playOnAwake = false;
            bodySource = AddSoundSource(gameObject, voiceSource);
            weaponSource = AddSoundSource(gameObject, voiceSource);
            flameSource = AddSoundSource(gameObject, voiceSource);
            stompBuzz = PrecacheAsset<AudioClip>("mine_charge");

            glowMaterial = PrecacheAsset<Material>(EffectsPath + "gargantua eye.mat");
            steamMaterial = PrecacheAsset<Material>(EffectsPath + "gargantua steam.mat");
            scorchMaterial = PrecacheAsset<Material>(EffectsPath + "gargantua scorch.mat");
            stompDecal = PrecacheAsset<Texture2D>(EffectsPath + "gargstomp.png");
            scorchTextures = new Texture2D[3];
            for (int i = 0; i < scorchTextures.Length; i++)
                scorchTextures[i] = PrecacheAsset<Texture2D>("assets/bundledassets/gphys/icons/decals/smscorch" + (i + 1) + ".png");
            metalGibs = PrecacheAsset<GameObject>(EffectsPath + "gargantuagibs_p.prefab");

            if (glowMaterial != null && eyeAttachment != null)
            {
                eye = AddQuad("Gargantua eye", glowMaterial, eyeAttachment.position,
                    eyeAttachment.rotation, .78f);
                eye.transform.SetParent(eyeAttachment, true);
                eye.enabled = false;
            }

            Material flame = PrecacheAsset<Material>(EffectsPath + "gargantua flame.mat");
            if (flame == null)
                return;

            for (int i = 0; i < beams.Length; i++)
            {
                var obj = new GameObject(i < 2 ? "Gargantua outer flame" : "Gargantua inner flame");
                obj.transform.SetParent(transform, false);
                var line = obj.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.positionCount = 2;
                float width = (i < 2 ? 240f : 140f) * .1f * Unit;
                line.startWidth = width;
                line.endWidth = width;
                line.textureMode = LineTextureMode.Tile;
                line.textureScale = new Vector2(.8f, 1f);
                line.startColor = i < 2 ? OuterFlame : InnerFlame;
                line.endColor = line.startColor;
                line.alignment = LineAlignment.View;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.sharedMaterial = flame;
                line.enabled = false;
                beams[i] = line;
            }

            for (int i = 0; i < flameLights.Length; i++)
            {
                var obj = new GameObject("Gargantua flame light");
                obj.transform.SetParent(flameAttachments[i] != null ? flameAttachments[i] : transform, false);
                var light = obj.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.range = 1f;
                light.intensity = 1.5f;
                light.color = new Color(1f, .8f, .6f);
                light.enabled = false;
                flameLights[i] = light;
            }
        }

        private void LateUpdate()
        {
            if (!isBeingMindControlled) SyncAgentTransform();

            if (possessedAttackPoint.HasValue)
            {
                if (isBeingMindControlled && !IsDead && state == State.Flame) RunFlameTask();
                if (!isBeingMindControlled || IsDead || (state != State.Flame && Time.time >= stateEnds))
                {
                    possessedAttackPoint = null;
                    if (!IsDead) SetState(State.Idle);
                }
            }
            else if (!canThink && state == State.Flame)
                SetState(State.Idle);

            if (spine != null && flamesActive)
            {
                if (spine.localRotation != aimedSpineRotation)
                    animatedSpineRotation = spine.localRotation;
                Quaternion aim = Quaternion.AngleAxis(flameYaw, transform.up) *
                    Quaternion.AngleAxis(Mathf.Clamp(flamePitch, -35f, 35f), transform.right);
                Quaternion parentRotation = spine.parent.rotation;
                aimedSpineRotation = Quaternion.Inverse(parentRotation) * aim * parentRotation * animatedSpineRotation;
                spine.localRotation = aimedSpineRotation;
            }

            if (eye != null && eye.enabled && Camera.main != null)
                eye.transform.rotation = Camera.main.transform.rotation;

            if (!flamesActive)
                return;
            for (int i = 0; i < flameAttachments.Length; i++)
            {
                if (beams[i] == null)
                    continue;
                Vector3 start = FlameOrigin(i);
                beams[i].SetPosition(0, start);
                beams[i + 2].SetPosition(0, start);
                beams[i + 2].SetPosition(1, Vector3.Lerp(start, beams[i].GetPosition(1), .4f));
            }
        }

        private static AudioSource AddSoundSource(GameObject obj, AudioSource template)
        {
            var source = obj.AddEmitter();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = template.minDistance;
            source.maxDistance = template.maxDistance;
            source.outputAudioMixerGroup = template.outputAudioMixerGroup;
            return source;
        }

        private static AudioClip[] LoadClips(params string[] names)
        {
            var clips = new AudioClip[names.Length];
            for (int i = 0; i < names.Length; i++)
                clips[i] = PrecacheAsset<AudioClip>(names[i]);
            return clips;
        }

        private static void PlaySound(AudioSource source, AudioClip[] clips, float pitch = 1f, float variation = .1f)
        {
            if (source == null || clips == null || clips.Length == 0)
                return;
            int start = Random.Range(0, clips.Length);
            for (int i = 0; i < clips.Length; i++)
            {
                AudioClip clip = clips[(start + i) % clips.Length];
                if (clip == null)
                    continue;
                source.pitch = pitch + Random.Range(-variation, variation);
                source.PlayOneShot(clip);
                return;
            }
        }

        private static void Shake(Vector3 point, float strength, float frequency, float duration, float range)
        {
            if (GlobalEffects.ScreenEffects.Instance != null)
                GlobalEffects.ScreenEffects.Instance.INTERN_SCREENSHAKE(point, strength, frequency, duration, range, false);
        }

        private void UpdateEye(bool seesEnemy)
        {
            eyeBrightness = Mathf.MoveTowards(eyeBrightness, seesEnemy ? 200f / 255f : 0f, 26f / 255f);
            if (eye == null)
                return;
            eye.enabled = eyeBrightness > 0f;
            properties.Clear();
            properties.SetColor(Tint, new Color(1f, 1f, 1f, eyeBrightness));
            eye.SetPropertyBlock(properties);
        }

        private Vector3 FlameOrigin(int gun)
        {
            Transform attachment = flameAttachments[gun];
            return attachment != null
                ? attachment.position
                : transform.TransformPoint(new Vector3(gun == 0 ? 1.25f : -1.25f, 1.7f, .9f));
        }

        private void StartFlames()
        {
            flamesActive = true;
            nextFlameImpact = 0f;
            foreach (var beam in beams)
                if (beam != null)
                    beam.enabled = true;
            foreach (var light in flameLights)
                if (light != null)
                    light.enabled = true;
            if (flameSounds == null || flameSounds.Length == 0)
                return;
            if (flameSounds[0] != null)
                weaponSource.PlayOneShot(flameSounds[0]);
            if (flameSounds.Length > 1 && flameSounds[1] != null)
            {
                flameSource.clip = flameSounds[1];
                flameSource.loop = true;
                flameSource.Play();
            }
        }

        private void StopFlames()
        {
            if (flamesActive)
            {
                foreach (var beam in beams)
                    if (beam != null)
                        beam.enabled = false;
                foreach (var light in flameLights)
                    if (light != null)
                        light.enabled = false;
                flameSource.Stop();
                if (flameSounds != null && flameSounds.Length > 2 && flameSounds[2] != null)
                    weaponSource.PlayOneShot(flameSounds[2]);
                if (spine != null && spine.localRotation == aimedSpineRotation)
                    spine.localRotation = animatedSpineRotation;
            }
            flamesActive = false;
            flameYaw = 0f;
            flamePitch = 0f;
        }

        private void UpdateFlames()
        {
            Vector3 direction = transform.rotation * Quaternion.Euler(flamePitch, flameYaw, 0f) * Vector3.forward;
            bool playImpact = Time.time >= nextFlameImpact;
            bool hitSurface = false;
            for (int i = 0; i < flameAttachments.Length; i++)
            {
                Vector3 start = FlameOrigin(i);
                Vector3 end = start + direction * FlameDistance;
                Transform directHit = null;
                if (Trace(start, end, 0f, out var impact))
                {
                    end = impact.point;
                    directHit = ResolveTarget(impact.transform);
                    if (directHit == null && playImpact)
                    {
                        hitSurface = true;
                        EmitStreaks(impact.point, impact.normal, 20);
                        PlaceDecal(impact, scorchTextures[Random.Range(0, scorchTextures.Length)], .46f);
                    }
                }
                PositionBeam(beams[i], start, end);
                PositionBeam(beams[i + 2], start, Vector3.Lerp(start, end, .4f));
                if (flameLights[i] != null)
                    flameLights[i].range = Random.Range(32f, 48f) * Unit;
                ApplyFlameDamage(start, end, directHit);
            }
            if (hitSurface)
                nextFlameImpact = Time.time + .16f;
        }

        private static void PositionBeam(LineRenderer beam, Vector3 start, Vector3 end)
        {
            if (beam != null)
            {
                beam.SetPosition(0, start);
                beam.SetPosition(1, end);
            }
        }

        private void PlaceDecal(RaycastHit hit, Texture2D texture, float size)
        {
            if (scorchMaterial == null || texture == null)
                return;
            var mark = AddQuad("Gargantua decal", scorchMaterial, hit.point + hit.normal * .004f,
                Quaternion.LookRotation(-hit.normal) * Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.forward), size);
            mark.transform.SetParent(hit.transform, true);
            properties.Clear();
            properties.SetTexture(SpriteTexture, texture);
            mark.SetPropertyBlock(properties);
            Destroy(mark.gameObject, 12f);
        }

        private static MeshRenderer AddQuad(string name, Material material, Vector3 position, Quaternion rotation, float size)
        {
            if (quad == null)
            {
                quad = new Mesh { name = "Gargantua effect quad" };
                quad.vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f), new Vector3(.5f, -.5f) };
                quad.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
                quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                quad.RecalculateNormals();
                quad.UploadMeshData(true);
            }
            var obj = new GameObject(name);
            obj.transform.SetPositionAndRotation(position, rotation);
            obj.transform.localScale = Vector3.one * size;
            obj.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private static ParticleSystem AddParticles(string name, Material material, Vector3 position, int capacity, float lifetime)
        {
            var obj = new GameObject(name);
            obj.transform.position = position;
            var particles = obj.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = capacity;
            main.startLifetime = lifetime;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            var renderer = obj.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.Play();
            return particles;
        }

        private static void FadeParticles(ParticleSystem particles)
        {
            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        private void EmitStreaks(Vector3 position, Vector3 direction, int count)
        {
            if (glowMaterial == null)
                return;
            if (streaks == null)
            {
                streaks = AddParticles("Gargantua sparks", glowMaterial, transform.position, 192, .4f);
                streaks.transform.SetParent(transform, true);
                var renderer = streaks.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = .22f;
                renderer.lengthScale = 2f;
                var main = streaks.main;
                main.gravityModifier = .45f;
                FadeParticles(streaks);
            }

            for (int i = 0; i < count; i++)
            {
                streaks.Emit(new ParticleSystem.EmitParams
                {
                    position = position,
                    velocity = (direction + Random.insideUnitSphere * .7f) * Random.Range(.8f, 6.4f),
                    startSize = .08f,
                    startColor = new Color32(255, 155, 53, 255)
                }, 1);
            }
        }

        private void EmitStompTrail(Vector3 position)
        {
            if (glowMaterial == null)
                return;
            if (stompTrail == null)
            {
                stompTrail = AddParticles("Gargantua stomp trail", glowMaterial, transform.position, 120, .3f);
                stompTrail.transform.SetParent(transform, true);
                FadeParticles(stompTrail);
            }
            for (int i = 0; i < 2; i++)
            {
                Vector2 spread = Random.insideUnitCircle * (200f * Unit);
                stompTrail.Emit(new ParticleSystem.EmitParams
                {
                    position = position + Vector3.up * .05f,
                    velocity = new Vector3(spread.x, 175f * Unit, spread.y),
                    startSize = Random.Range(.36f, .63f),
                    startColor = Color.white
                }, 1);
            }
        }

        private IEnumerator DeathEffect()
        {
            Vector3 floor = transform.position;
            Vector3 spiralCenter = floor + transform.forward * (100f * Unit);
            var wait = new WaitForSeconds(.025f);
            float started = Time.time;
            int explosion = 0;
            while (Time.time - started < 1.6f)
            {
                float elapsed = Time.time - started;
                if (elapsed < 1.5f)
                {
                    float t = elapsed / 1.5f;
                    float angle = t * Mathf.PI * 16f;
                    Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 point = spiralCenter + direction * (125f * Unit * t) + Vector3.up * (hull.height * .6f * t);
                    EmitStreaks(point, direction, 5);
                }
                if (explosion < 3 && elapsed >= explosion * .6f)
                    DeathExplosion(floor, explosion++);
                yield return wait;
            }

            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>())
                renderer.enabled = false;
            foreach (var collider in GetComponentsInChildren<Collider>())
                collider.enabled = false;
            BreakApart(floor);
            yield return new WaitForSeconds(Mathf.Max(0f, started + 1.8f - Time.time));
            DeathExplosion(floor, 3);
            yield return new WaitForSeconds(Mathf.Max(0f, started + 2.5f - Time.time));
            SpawnSteam(floor);
            Destroy(gameObject, .3f);
        }

        private static void DeathExplosion(Vector3 floor, int number)
        {
            var library = ExplosionLibrary.Instance;
            var visual = library != null ? library.GetExplosionData("VisualDefault") : null;
            if (visual == null)
                return;
            library.Explode(new ExplosionLibrary.ExplosionData
            {
                ParticlePrefab = visual.ParticlePrefab,
                BoomSFX = visual.BoomSFX,
                EffectScale = .65f + number * .16f,
                DamageAmount = 0f,
                DamagePlayer = false,
                IsLethal = false,
                doWeDamageAtAllOrAreWeVisible = false,
                earRing = false
            }, floor + Vector3.up * ((32f + 15f * number) * Unit));
        }

        private void BreakApart(Vector3 floor)
        {
            if (metalGibs == null)
                return;
            var pieces = metalGibs.GetComponentsInChildren<MeshRenderer>();
            if (pieces.Length == 0)
                return;

            for (int i = 0; i < 10; i++)
            {
                var prefab = pieces[Random.Range(0, pieces.Length)];
                var piece = Instantiate(prefab.gameObject, floor + Vector3.up * .45f, Random.rotationUniform);
                piece.name = "Gargantua metal gib";
                piece.transform.localScale *= Random.Range(1f, 2.4f);
                var mesh = piece.GetComponent<MeshFilter>().sharedMesh;
                var box = piece.AddComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = mesh.bounds.size;
                var body = piece.AddComponent<Rigidbody>();
                body.mass = .25f;
                body.linearVelocity = (Random.insideUnitSphere + Vector3.up) * Random.Range(300f, 500f) * Unit;
                body.angularVelocity = Random.insideUnitSphere * 8f;
                Destroy(piece, 3f);
            }

            if (fragmentMeshes == null)
            {
                fragmentMeshes = new Mesh[Mathf.Min(pieces.Length, 4)];
                for (int i = 0; i < fragmentMeshes.Length; i++)
                {
                    var piece = pieces[i * pieces.Length / fragmentMeshes.Length];
                    var mesh = Instantiate(piece.GetComponent<MeshFilter>().sharedMesh);
                    mesh.subMeshCount = 1;
                    fragmentMeshes[i] = mesh;
                }
            }
            var shards = AddParticles("Gargantua metal fragments", pieces[0].sharedMaterial, floor, 50, 2f);
            var shardRenderer = shards.GetComponent<ParticleSystemRenderer>();
            shardRenderer.renderMode = ParticleSystemRenderMode.Mesh;
            shardRenderer.SetMeshes(fragmentMeshes);
            var main = shards.main;
            main.gravityModifier = 1f;
            for (int i = 0; i < 50; i++)
            {
                Vector3 spread = Vector3.Scale(Random.insideUnitSphere, new Vector3(1.6f, 1.02f, 1.6f));
                shards.Emit(new ParticleSystem.EmitParams
                {
                    position = floor + Vector3.up * 1.02f + spread,
                    velocity = Random.insideUnitSphere * (200f * Unit) + Vector3.up * 2f,
                    startSize = Random.Range(.28f, .85f),
                    rotation3D = Random.rotation.eulerAngles
                }, 1);
            }
            Destroy(shards.gameObject, 2.1f);
        }

        private void SpawnSteam(Vector3 floor)
        {
            if (steamMaterial == null)
                return;
            var steam = AddParticles("Gargantua death smoke", steamMaterial, floor, 1, 1.5f);
            var atlas = steam.textureSheetAnimation;
            atlas.enabled = true;
            atlas.numTilesX = 4;
            atlas.numTilesY = 4;
            atlas.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, .999f));
            FadeParticles(steam);
            steam.Emit(new ParticleSystem.EmitParams
            {
                position = floor + Vector3.up * .6f,
                velocity = Vector3.up * .65f,
                startSize = 2.2f,
                startColor = new Color(.29f, .29f, .29f, .8f)
            }, 1);
            Destroy(steam.gameObject, 1.6f);
        }
    }

    public sealed class GargantuaAnimationEvents : MonoBehaviour
    {
        public Gargantua Owner { get; set; }

        public void GargantuaEvent(AnimationEvent evt)
        {
            if (Owner != null)
                Owner.HandleAnimationEvent(evt);
        }
    }
}
