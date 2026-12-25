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

using GorillaLocomotion;
using GPhys.Abstracts;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

public enum HoundeyeType
{
    Normal,
    Starved,
    Combine,
    Suicidal, // runs at you and explodes. valve didnt make this one, old behaviour, i wanted it kept in
    Knockback // does zero damage, just sends you flying. also an old one of ours, also staying
}

namespace GPhys.Types.Objects
{
    public class Houndeye : GNPC
    {
        private static AudioClip[] _IdleSoundsClips;
        internal static AudioClip[] IdleSounds => _IdleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("he_idle1"),
            GSounds.Get("he_idle2"),
            GSounds.Get("he_idle3"),
            GSounds.Get("he_idle4"),
            GSounds.Get("he_pain1"),
            GSounds.Get("he_pain2"),
            GSounds.Get("he_pain3"),
            GSounds.Get("he_hunt4"),
        };
        private static AudioClip[] _PainSoundsClips;
        internal static AudioClip[] PainSounds => _PainSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("he_pain1"),
            GSounds.Get("he_pain2"),
            GSounds.Get("he_pain3"),
            GSounds.Get("he_pain4"),
            GSounds.Get("he_pain5"),
        };
        private static AudioClip[] _DeathSoundsClips;
        internal static AudioClip[] DeathSounds => _DeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("he_die1"),
            GSounds.Get("he_die2"),
            GSounds.Get("he_die3"),
        };
        private static AudioClip[] _ChargeSoundsClips;
        internal static AudioClip[] ChargeSounds => _ChargeSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("he_attack3"),
            GSounds.Get("he_attack2"),
            GSounds.Get("he_attack1"),
        };
        private static AudioClip[] _BoomSoundsClips;
        internal static AudioClip[] BoomSounds => _BoomSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("he_blast1"),
            GSounds.Get("he_blast2"),
            GSounds.Get("he_blast3"),
        };
        private static AudioClip[] _AltidleSoundsClips;
        internal static AudioClip[] AltidleSounds => _AltidleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("heyealt_he_idle1"),
            GSounds.Get("heyealt_he_idle2"),
            GSounds.Get("heyealt_he_idle3"),
            GSounds.Get("heyealt_he_idle4"),
            GSounds.Get("heyealt_he_idle5"),
            GSounds.Get("heyealt_he_idle6"),
            GSounds.Get("heyealt_he_idle7"),
            GSounds.Get("heyealt_he_idle8"),
            GSounds.Get("heyealt_he_idle9"),
            GSounds.Get("heyealt_he_idle10"),
        };
        private static AudioClip[] _AltdeathSoundsClips;
        internal static AudioClip[] AltdeathSounds => _AltdeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("heyealt_die1"),
        };
        private static AudioClip[] _AltchargeSoundsClips;
        internal static AudioClip[] AltchargeSounds => _AltchargeSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("heyealt_charge1"),
            GSounds.Get("heyealt_charge2"),
            GSounds.Get("heyealt_charge3"),
        };
        private static AudioClip[] _AltboomSoundsClips;
        internal static AudioClip[] AltboomSounds => _AltboomSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("heyealt_blast1"),
        };

        public override string NpcClass => "Xen-DangerousAll";
        public Transform player;

        public float detectRange = 15f;
        public float loseTargetRange = 20f;

        public float walkSpeed = 0.8f;
        public float runSpeed = 4f;
        public float turnSpeed = 8f;

        public float sonicAttackDamage = 50f;
        public float sonicAttackRange = 8f;
        public float sonicAttackCooldown = 0.8f;
        public float chargeTime = 2f;
        public AnimationCurve sonicChargeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        public float packCoordinationRange = 12f;

        public AudioSource audioSource;
        public ParticleSystem sonicChargeEffect;
        public Light sonicChargeLight;

        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

        public HoundeyeType houndeyeType = HoundeyeType.Normal;
        public bool isCharging;
        public float curreentSATime;

        private const float SquadBonus = 1.1f;
        private const float SuicidalExplosionDelay = 1.2f;
        private const float SuicidalExplosionRange = 2.1f;

        private enum State
        { Idle, Patrol, Alert, Chasing, Charging, SonicAttack, Dead }

        private State currentState = State.Idle;
        private float lastStateChangeTime;
        private const float PatrolStateChangeInterval = 6f;
        private bool canAttack = true;

        private static readonly List<Houndeye> allHoundeyes = new List<Houndeye>();
        private readonly List<Houndeye> nearbyPack = new List<Houndeye>();
        private bool isPackLeader;
        private float nextPackUpdate;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private const float GlobalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private const float NpcCacheInterval = 0.5f;
        private float nextTargetCheck;

        private float spawnTime;
        private float lastSoundTime;
        private float nextPainSound;

        private const float RepathInterval = 0.35f;
        private const float CornerTolerance = 0.25f;
        private readonly List<Vector3> path = new List<Vector3>(16);
        private int pathCorner;
        private bool pathPartial;
        private float repathAt;
        private Vector3 patrolDirection;
        private float patrolDirectionChangeTime;

        private string currentAnim;
        private string possessedGait;

        private const string AnimIdle = "houndeye_skeleton_idle2";
        private const string AnimWalk = "houndeye_skeleton_walk";
        private const string AnimRun = "houndeye_skeleton_run";
        private const string AnimAttack = "houndeye_skeleton_attack";
        private const string AnimWhimper = "houndeye_skeleton_whimper";

        #region Lifecycle

        protected override void Start()
        {
            maxHealth = 35f;
            base.Start();

            spawnTime = Time.time;
            rb = GetComponent<Rigidbody>();
            if (TryGetComponent<AudioSource>(out var ownAudio)) audioSource = ownAudio;
            if (!bodyCollider) bodyCollider = GetComponent<Collider>();
            if (!groundCheckPoint) groundCheckPoint = transform;

            allHoundeyes.RemoveAll(h => h == null);
            allHoundeyes.Add(this);

            if (sonicChargeLight) sonicChargeLight.enabled = false;

            if (rb)
            {
                rb.freezeRotation = true;
                rb.useGravity = true;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }
            if (animator) animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            cameraDistance = 8f;
            cameraHeight = 1f;

            SetupRagdoll();

            var shock = FindBone("vfx_Shockwave_01");
            if (shock) sonicChargeEffect = shock.GetComponent<ParticleSystem>();

            nextTargetCheck = Time.time + Random.Range(0f, .5f);
            lastStateChangeTime = Time.time;
            patrolDirection = transform.forward;
            patrolDirectionChangeTime = Time.time + Random.Range(3f, 8f);

            Log.Info($"houndeye [{houndeyeType}] spawned");
        }

        private void SetupRagdoll()
        {
            switch (houndeyeType)
            {
                case HoundeyeType.Suicidal:
                    return;

                case HoundeyeType.Starved:
                    RagdollCounterpart = Plugin.Instance.StarvedHoundeyePrefab;
                    CustomRagdollManag += corpse =>
                    {
                        Vector3 v = rb ? rb.linearVelocity : Vector3.zero;
                        corpse.name = "StarvedHoundeyeRagdoll";
                        StarvedHoundeyeRagdoll.Build(corpse, transform, v);
                        if (!StarvedHoundeyeRagdoll.HasSkeleton(corpse.transform))
                            Log.Warn("starved houndeye corpse has no HoundEye.Body, ragdoll is just a statue now");
                        DisableOwnBody();
                    };
                    return;

                default:
                    RagdollCounterpart = houndeyeType == HoundeyeType.Knockback ? Plugin.Instance.KBHoundeyeCounterpart : Plugin.Instance.HoundeyeCounterpart;
                    CustomRagdollManag += corpse =>
                    {
                        if (houndeyeType == HoundeyeType.Knockback)
                        {
                            FindBone("houndeye_knockback.smd", corpse.transform)?.gameObject.SetActive(false);
                            FindBone("houndeye_knockback_eye.smd", corpse.transform)?.gameObject.SetActive(false);
                        }
                        else
                        {
                            FindBone("houndeye", corpse.transform)?.gameObject.SetActive(false);
                            FindBone("houndeye_eye", corpse.transform)?.gameObject.SetActive(false);
                        }
                        var root = FindBone("ROOT", corpse.transform)?.GetComponent<Rigidbody>();
                        if (root && rb) root.AddForce(rb.linearVelocity, ForceMode.VelocityChange);

                        foreach (var r in corpse.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;
                        Destroy(corpse.GetComponent<CapsuleCollider>());
                        Destroy(corpse.GetComponent<Rigidbody>());
                        DisableOwnBody();
                    };
                    return;
            }
        }

        private void DisableOwnBody()
        {
            if (TryGetComponent<Rigidbody>(out var own)) Destroy(own);
            foreach (var c in GetComponents<Collider>()) Destroy(c);
        }

        protected override void OnDestroy()
        {
            allHoundeyes.Remove(this);
            base.OnDestroy();
        }

        protected override void Update()
        {
            if (isDead) return;
            base.Update();

            if (isBeingMindControlled)
            {
                if (currentState != State.Idle) ChangeState(State.Idle);
                UpdatePossessedGait();
                return;
            }
            possessedGait = null;
            if (mindControl) return;

            if (houndeyeType == HoundeyeType.Suicidal && Time.time - spawnTime >= SuicidalExplosionDelay &&
                player && Vector3.Distance(transform.position, player.position) <= SuicidalExplosionRange)
            {
                DealDamageToPlayer(60f);
                OnDie();
                return;
            }

            UpdateGlobalTargetCache();
            if (Time.time >= nextTargetCheck)
            {
                nextTargetCheck = Time.time + .5f;
                player = FindNearestTarget();
            }

            if (!player)
            {
                if (currentState != State.Idle && currentState != State.Patrol) ChangeState(State.Idle);
                else if (Time.time - lastStateChangeTime > PatrolStateChangeInterval)
                    ChangeState(currentState == State.Idle ? State.Patrol : State.Idle);
                HandleState();
                canAttack = true;
                return;
            }

            if (curreentSATime < Time.time) canAttack = true;

            if (Time.time >= nextPackUpdate)
            {
                nextPackUpdate = Time.time + 1f;
                UpdatePack();
            }

            UpdateState(GetDistanceToPlayer());
            HandleState();
            PlayRandomSounds();
        }

        protected override void Think()
        {
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState() => currentState.ToString();

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse(newState, out State parsed)) ChangeState(parsed);
        }

        #endregion

        #region Pack

        private void UpdatePack()
        {
            allHoundeyes.RemoveAll(h => h == null || h.isDead);
            nearbyPack.Clear();
            foreach (var h in allHoundeyes)
                if (h != this && Vector3.Distance(transform.position, h.transform.position) <= packCoordinationRange)
                    nearbyPack.Add(h);

            isPackLeader = nearbyPack.Count > 0 && IsClosestToPackCenter();
        }

        private bool IsClosestToPackCenter()
        {
            Vector3 center = transform.position;
            foreach (var h in nearbyPack) center += h.transform.position;
            center /= nearbyPack.Count + 1;

            float mine = Vector3.Distance(transform.position, center);
            foreach (var h in nearbyPack)
                if (Vector3.Distance(h.transform.position, center) < mine) return false;
            return true;
        }

        private int SquadCount()
        {
            int n = 1;
            foreach (var h in nearbyPack) if (h && !h.isDead) n++;
            return n;
        }

        // only the leader waits for the others, everyone else just goes for it
        private bool ShouldInitiatePackAttack()
        {
            if (allHoundeyes.Count == 1 || !isPackLeader) return true;
            foreach (var h in nearbyPack)
                if (h && !h.isDead && (h.currentState == State.Charging || h.currentState == State.SonicAttack)) return false;
            return true;
        }

        #endregion

        #region States

        private void UpdateState(float distance)
        {
            State next = currentState;
            bool suicidal = houndeyeType == HoundeyeType.Suicidal;
            bool isAlone = allHoundeyes.Count == 1;
            // these rolls happen every frame, thats how it always worked
            bool notices = suicidal || isAlone ? distance <= 96f : distance <= 160f && Random.value < .5f;
            bool wanders = suicidal || !isAlone;
            bool bored = wanders && Time.time - lastStateChangeTime > PatrolStateChangeInterval;

            switch (currentState)
            {
                case State.Idle:
                    if (CanSeePlayer() && notices) next = State.Chasing;
                    else if (bored && Random.value < .4f) next = State.Patrol;
                    break;

                case State.Patrol:
                    if (CanSeePlayer() && notices) next = State.Chasing;
                    else if (bored && Random.value < .3f) next = State.Idle;
                    break;

                case State.Alert:
                    if (notices) next = State.Chasing;
                    else if (distance > loseTargetRange) next = State.Idle;
                    break;

                case State.Chasing:
                    if (distance > (suicidal || isAlone ? 360f : 440f)) next = State.Idle;
                    else if (!suicidal && canAttack && ((distance <= 48f && isGrounded) || (isAlone && distance <= 10f)))
                        next = State.Charging;
                    break;

                case State.Charging:
                case State.SonicAttack:
                    if (suicidal) next = State.Chasing;
                    break;
            }

            if (next != currentState) ChangeState(next);
        }

        private void ChangeState(State next)
        {
            StopNamedCoroutine("ChargeAttack");
            StopNamedCoroutine("SonicAttack");
            if (sonicChargeLight) sonicChargeLight.enabled = false;
            if (next != State.Charging && next != State.SonicAttack)
            {
                isCharging = false;
                currentTargetLookAt = Vector3.zero;
            }

            currentState = next;
            lastStateChangeTime = Time.time;

            switch (next)
            {
                case State.Patrol:
                    PickPatrolDirection(45f);
                    break;

                case State.Chasing:
                    repathAt = 0f;
                    break;

                case State.Charging:
                    StartNamedCoroutine("ChargeAttack", ChargeAttack());
                    break;

                case State.SonicAttack:
                    StartNamedCoroutine("SonicAttack", PerformSonicAttack());
                    break;
            }
        }

        private void HandleState()
        {
            switch (currentState)
            {
                case State.Idle:
                    Play(AnimIdle);
                    Halt();
                    break;

                case State.Patrol:
                    Play(AnimWalk);
                    Patrol();
                    break;

                case State.Alert:
                    Play(AnimIdle);
                    LookAt(player.position, turnSpeed);
                    Halt();
                    break;

                case State.Chasing:
                    ChasePlayer();
                    break;

                case State.Charging:
                    Play(AnimAttack, .1f);
                    LookAt(player.position, turnSpeed);
                    Halt();
                    break;

                case State.SonicAttack:
                    Play(AnimWhimper, .05f);
                    Halt();
                    break;
            }
        }

        private bool CanSeePlayer()
        {
            if (!player) return false;
            Vector3 to = player.position - transform.position;
            return to.magnitude <= detectRange && Vector3.Angle(transform.forward, to) < 120f;
        }

        private float GetDistanceToPlayer() => player ? Vector3.Distance(transform.position, player.position) : float.MaxValue;

        #endregion

        #region Locomotion

        private void ChasePlayer()
        {
            if (!player || !rb) return;

            float distance = GetDistanceToPlayer();
            if (distance > loseTargetRange * 20f)
            {
                ChangeState(State.Idle);
                return;
            }

            if (houndeyeType != HoundeyeType.Suicidal && canAttack && distance <= sonicAttackRange * .8f && ShouldInitiatePackAttack())
            {
                ChangeState(State.Charging);
                return;
            }

            Vector3 direction = PathDirection(player.position);
            if (direction == Vector3.zero)
            {
                Play(AnimIdle);
                Halt();
                Turn((player.position - transform.position).Flat());
                return;
            }

            Vector3 separation = Vector3.zero;
            foreach (var h in nearbyPack)
            {
                if (!h) continue;
                Vector3 diff = (transform.position - h.transform.position).Flat();
                float m = diff.magnitude;
                if (m < 3f && m > .01f) separation += diff / (m * m);
            }

            Play(AnimRun);
            Move((direction + separation * .3f).normalized, runSpeed);
        }

        private void Patrol()
        {
            if (Time.time >= patrolDirectionChangeTime || !PatrolClear(patrolDirection)) PickPatrolDirection(120f);
            Move(patrolDirection, walkSpeed);
        }

        private void PickPatrolDirection(float spread)
        {
            patrolDirectionChangeTime = Time.time + Random.Range(3f, 8f);
            for (int i = 0; i < 8; i++)
            {
                // cornered, let it turn right round
                float angle = i < 4 ? spread : 180f;
                patrolDirection = (Quaternion.Euler(0f, Random.Range(-angle, angle), 0f) * transform.forward).Flat().normalized;
                if (PatrolClear(patrolDirection)) return;
            }
        }

        private bool PatrolClear(Vector3 direction)
        {
            if (!NavMesh.SamplePosition(transform.position, out var here, 1f, NavMesh.AllAreas)) return true;
            return !NavMesh.Raycast(here.position, here.position + direction * .6f, out _, NavMesh.AllAreas);
        }

        // zero means the navmesh cant get any closer
        private Vector3 PathDirection(Vector3 target)
        {
            if (Time.time >= repathAt)
            {
                repathAt = Time.time + RepathInterval;
                Repath(target);
            }

            Vector3 pos = transform.position;
            while (pathCorner < path.Count && (path[pathCorner] - pos).Flat().sqrMagnitude <= CornerTolerance * CornerTolerance) pathCorner++;
            if (pathCorner < path.Count) return (path[pathCorner] - pos).Flat().normalized;
            return pathPartial ? Vector3.zero : (target - pos).Flat().normalized;
        }

        private void Repath(Vector3 target)
        {
            path.Clear();
            pathCorner = 0;
            pathPartial = false;

            // no navmesh under one of us = straight line like it always did
            if (!NavMesh.SamplePosition(transform.position, out var from, 1f, NavMesh.AllAreas)) return;
            if (!NavMesh.SamplePosition(target, out var to, 2.5f, NavMesh.AllAreas) &&
                !NavMesh.SamplePosition(target, out to, 8f, NavMesh.AllAreas)) return;

            navPath ??= new NavMeshPath();
            if (!NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, navPath)) return;
            path.AddRange(navPath.corners);
            pathPartial = navPath.status == NavMeshPathStatus.PathPartial;
        }

        private NavMeshPath navPath;

        private void Move(Vector3 direction, float speed)
        {
            if (!rb || rb.isKinematic) return;
            rb.linearVelocity = new Vector3(direction.x * speed, rb.linearVelocity.y, direction.z * speed);
            Turn(direction);
        }

        private void Halt()
        {
            if (rb && !rb.isKinematic) rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
        }

        private void Turn(Vector3 direction)
        {
            if (direction.sqrMagnitude < .0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
        }

        #endregion

        #region Animation and sound

        private void Play(string state, float fade = .2f)
        {
            if (!animator || currentAnim == state) return;
            int hash = Animator.StringToHash(state);
            if (!animator.HasState(0, hash))
            {
                if (state == AnimIdle) return;
                state = AnimIdle;
                hash = Animator.StringToHash(state);
                if (currentAnim == state || !animator.HasState(0, hash)) return;
            }
            currentAnim = state;
            animator.CrossFadeInFixedTime(hash, fade, 0);
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime <= 4f || Random.value >= .15f) return;
            lastSoundTime = Time.time;
            PlaySound(IdleSounds);
        }

        private bool UsesAltVoice => houndeyeType == HoundeyeType.Knockback || houndeyeType == HoundeyeType.Suicidal;

        private AudioClip PickSound(AudioClip[] sounds)
        {
            if (UsesAltVoice)
            {
                if (sounds == IdleSounds) sounds = AltidleSounds;
                else if (sounds == ChargeSounds) sounds = AltchargeSounds;
                else if (sounds == BoomSounds) sounds = AltboomSounds;
                else if (sounds == DeathSounds) sounds = AltdeathSounds;
            }
            if (sounds == null || sounds.Length == 0) return null;
            return sounds[Random.Range(0, sounds.Length)];
        }

        private void PlaySound(AudioClip[] sounds)
        {
            var clip = PickSound(sounds);
            if (clip && audioSource) audioSource.PlayOneShot(clip);
        }

        #endregion

        #region Attack

        private static Color RingColor(int squad) => squad switch
        {
            1 => new Color32(188, 220, 255, 255),
            2 => new Color32(101, 133, 221, 255),
            3 => new Color32(67, 85, 255, 255),
            _ => new Color32(62, 33, 211, 255),
        };

        private float PlayChargeSound()
        {
            var sound = PickSound(houndeyeType == HoundeyeType.Normal ? ChargeSounds : AltchargeSounds);
            if (sound && audioSource) audioSource.PlayOneShot(sound);
            return (sound ? sound.length : chargeTime) * (houndeyeType == HoundeyeType.Knockback ? .5f : 1f);
        }

        private void PlayBlast()
        {
            if (sonicChargeEffect)
            {
                Color ring = RingColor(SquadCount());
                foreach (var ps in sonicChargeEffect.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = ps.main;
                    main.startColor = ring;
                }
                sonicChargeEffect.Play(true);
            }
            PlaySound(BoomSounds);
        }

        private float BlastDamage() => sonicAttackDamage * (1f + (SquadCount() - 1) * SquadBonus);

        private IEnumerator ChargeAttack()
        {
            isCharging = true;
            yield return new WaitForSeconds(PlayChargeSound());
            ChangeState(State.SonicAttack);
        }

        private IEnumerator PerformSonicAttack()
        {
            if (!canAttack || !player)
            {
                ChangeState(State.Chasing);
                yield break;
            }

            canAttack = false;
            PlayBlast();

            float distance = GetDistanceToPlayer();
            if (distance <= sonicAttackRange)
            {
                bool isLocalPlayer = player.root == GorillaTagger.Instance.transform.root;
                if (houndeyeType == HoundeyeType.Knockback)
                {
                    Vector3 dir = (player.position - transform.position).normalized;
                    dir.y = .5f;
                    var victim = isLocalPlayer ? GorillaTagger.Instance.rigidbody : player.GetComponent<Rigidbody>();
                    if (victim) victim.AddForce(dir * 500f, ForceMode.Impulse);
                }
                else
                {
                    float damage = BlastDamage() * (1f - .5f * Mathf.Clamp01(distance / sonicAttackRange));
                    if (isLocalPlayer)
                    {
                        EZBHaptic.GPhysHaptics.PlayNPCHaptic("houndeye", "sonic");
                        GTHealth.Instance.Damage(damage, GTHealth.DamageType.Sonic, "Houndeye");
                    }
                    else if (player.TryGetComponent<GNPC>(out var npc)) npc.TakeDamage(damage, "Houndeye");
                }
            }

            curreentSATime = Time.time + sonicAttackCooldown;
            ChangeState(State.Chasing);
        }

        private IEnumerator PerformPossessedBlast()
        {
            PlayBlast();
            Play(AnimWhimper, .05f);
            EZBHaptic.GPhysHaptics.PlayNPCHaptic("houndeye", "sonic");

            float baseDamage = BlastDamage();
            Vector3 origin = transform.position;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType.ToArray())
            {
                if (!npc || npc == this || npc.IsDead || npc is Houndeye) continue;
                float d = Vector3.Distance(origin, npc.transform.position);
                if (d > sonicAttackRange) continue;
                float dmg = baseDamage * (1f - d / sonicAttackRange);
                if (!CanSee(npc.transform)) dmg *= .5f;
                if (houndeyeType == HoundeyeType.Knockback)
                {
                    if (npc.TryGetComponent<Rigidbody>(out var victim) && !victim.isKinematic)
                    {
                        Vector3 dir = (npc.transform.position - origin).normalized;
                        dir.y = .5f;
                        victim.AddForce(dir * 500f * (1f - d / sonicAttackRange), ForceMode.Impulse);
                    }
                }
                else if (dmg > 0f) npc.TakeDamage(dmg, GTHealth.DamageType.Sonic, "Houndeye");
            }

            yield return new WaitForSeconds(.55f);
        }

        private void DealDamageToPlayer(float damage)
        {
            if (player && player.root == GorillaTagger.Instance.transform.root)
                GTHealth.Instance.Damage(damage, GTHealth.DamageType.Sonic, "Houndeye");
        }

        #endregion

        #region Damage and death

        protected override void OnTakeDamage(float damage)
        {
            if (Time.time < nextPainSound) return;
            nextPainSound = Time.time + .8f;
            PlaySound(PainSounds);
        }

        protected override void OnDie()
        {
            ChangeState(State.Dead);
            PlaySound(DeathSounds);

            if (houndeyeType == HoundeyeType.Suicidal)
            {
                Transform shockwave = FindBone("vfx_Shockwave_01");
                if (shockwave)
                {
                    shockwave.SetParent(null);
                    shockwave.GetComponent<ParticleSystem>()?.Play();
                    Destroy(shockwave.gameObject, 4f);
                }
                Destroy(gameObject, 0.005f);
                return;
            }

            if (bodyCollider) bodyCollider.enabled = false;
            if (rb)
            {
                rb.isKinematic = true;
                rb.linearVelocity = Vector3.zero;
            }
            Destroy(gameObject, 3f);
        }

        #endregion

        #region Possession

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => isCharging;
        protected internal override float PossessedAttackInterval => 1.5f;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? runSpeed : walkSpeed;

        private void UpdatePossessedGait()
        {
            if (PossessedMovementLocked) return;
            float motion = rb ? rb.linearVelocity.Flat().magnitude : 0f;
            string gait = motion > (walkSpeed + runSpeed) * .5f ? AnimRun : motion > .1f ? AnimWalk : AnimIdle;
            if (possessedGait == gait) return;
            possessedGait = gait;
            Play(gait);
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            if (isCharging || Time.time < curreentSATime) return true;
            possessedGait = null;
            StartCoroutine(PossessedBlast());
            return true;
        }

        private IEnumerator PossessedBlast()
        {
            if (houndeyeType == HoundeyeType.Suicidal)
            {
                ForceKill();
                yield break;
            }
            isCharging = true;
            Play(AnimAttack, .1f);
            yield return new WaitForSeconds(PlayChargeSound());
            if (isBeingMindControlled && !IsDead)
            {
                curreentSATime = Time.time + sonicAttackCooldown;
                yield return PerformPossessedBlast();
            }
            isCharging = false;
        }

        #endregion

        #region Lookups

        private static readonly List<Transform> boneSearchList = new List<Transform>(32);

        private Transform FindBone(string name, Transform targ = null)
        {
            boneSearchList.Clear();
            boneSearchList.Add(targ == null ? transform : targ);
            while (boneSearchList.Count > 0)
            {
                var current = boneSearchList[boneSearchList.Count - 1];
                boneSearchList.RemoveAt(boneSearchList.Count - 1);
                if (current.name == name) return current;
                for (int i = 0, count = current.childCount; i < count; i++) boneSearchList.Add(current.GetChild(i));
            }
            return null;
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < GlobalTargetScanInterval) return;
            lastGlobalTargetScanTime = Time.time;
            sharedPotentialTargets.Clear();

            if (GTPlayer.Instance != null && GlobalGorillaTransform != null) sharedPotentialTargets.Add(GlobalGorillaTransform);

            if (Time.time - lastNPCCacheTime > NpcCacheInterval)
            {
                cachedNPCs.Clear();
                cachedNPCs.AddRange(GNPC.FindTargets());
                lastNPCCacheTime = Time.time;
            }
            foreach (var npc in cachedNPCs)
            {
                if (npc == null || npc.IsDead || npc is Houndeye) continue;
                sharedPotentialTargets.Add(npc.transform);
            }
        }

        private Transform FindNearestTarget()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float best = detectRange * detectRange;
            foreach (var target in sharedPotentialTargets)
            {
                if (target == null) continue;
                float d = (target.position - selfPos).sqrMagnitude;
                if (d < best) { best = d; nearest = target; }
            }
            return nearest;
        }

        #endregion
    }

    internal static class HoundeyeVectorExt
    {
        internal static Vector3 Flat(this Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
