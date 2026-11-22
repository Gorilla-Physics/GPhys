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

using GPhys.Abstracts;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using static Photon.Pun.UtilityScripts.PunTeams;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public static class VortigauntManager
    {
        public static readonly Dictionary<string, List<Vortigaunt>> squadsByName = new Dictionary<string, List<Vortigaunt>>();
        public static readonly List<Vortigaunt> allVortigaunts = new List<Vortigaunt>();
        public static readonly List<Vortigaunt> deadVortigaunts = new List<Vortigaunt>();

        public static void RegisterVortigaunt(Vortigaunt vortigaunt)
        {
            if (!allVortigaunts.Contains(vortigaunt))
            {
                allVortigaunts.Add(vortigaunt);

                if (!squadsByName.ContainsKey(vortigaunt.squadName))
                    squadsByName[vortigaunt.squadName] = new List<Vortigaunt>();

                squadsByName[vortigaunt.squadName].Add(vortigaunt);
            }
        }

        public static void UnregisterVortigaunt(Vortigaunt vortigaunt)
        {
            allVortigaunts.Remove(vortigaunt);
            deadVortigaunts.Remove(vortigaunt);

            if (squadsByName.ContainsKey(vortigaunt.squadName))
            {
                squadsByName[vortigaunt.squadName].Remove(vortigaunt);
                if (squadsByName[vortigaunt.squadName].Count == 0)
                    squadsByName.Remove(vortigaunt.squadName);
            }
        }

        public static void MarkAsDead(Vortigaunt vortigaunt)
        {
            if (!deadVortigaunts.Contains(vortigaunt))
                deadVortigaunts.Add(vortigaunt);
        }

        public static List<Vortigaunt> GetSquadMembers(string squadName, Vector3 position, float range)
        {
            var result = new List<Vortigaunt>();
            if (!squadsByName.ContainsKey(squadName)) return result;

            var rangeSqr = range * range;
            foreach (var member in squadsByName[squadName])
            {
                if (member != null && !member.IsDead &&
                    (member.transform.position - position).sqrMagnitude <= rangeSqr)
                {
                    result.Add(member);
                }
            }
            return result;
        }

        public static Vortigaunt FindDeadVortigauntForResurrection(string squadName, Vector3 position, float range)
        {
            var rangeSqr = range * range;
            foreach (var dead in deadVortigaunts)
            {
                if (dead != null && dead.squadName == squadName &&
                    (dead.transform.position - position).sqrMagnitude <= rangeSqr)
                {
                    return dead;
                }
            }
            return null;
        }
    }

    public class Vortigaunt : GNPC
    {
        public override string NpcClass => "Xen-Social";

        public enum State
        {
            Idle,
            Patrol,
            Alert,
            Hunt,
            Chase,
            MeleeAttack,
            RangedAttack,
            TakeCover,
            Resurrect,
            Dead,
        }

        public State currentState = State.Idle;
        public State previousState;

        public float walkSpeed = 2.5f;
        public float runSpeed = 4.5f;
        public float turnSpeed = 120f;
        public float detectionRange = 15f;
        public float loseTargetRange = 25f;

        public float meleeRange = 1.8f;
        public float zapRange = 20f;
        public float meleeDamage = 30f;
        public float zapDamage = 40f;
        public float attackCooldown = 3f;
        public float meleeAttackCooldown = 1.5f;

        public string squadName = "vortigaunt_squad";
        public float squadRange = 15f;
        public float resurrectRange = 10f;
        public bool canResurrect = true;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackHitSounds;
        public AudioClip[] attackMissSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] zapSounds;
        public AudioClip zapCharge;
        public AudioClip zapDispell;
        public AudioSource zapAudioSource;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;
        public LineRenderer[] beamRenderers;
        public ParticleSystem[] zapEffect;
        public ParticleSystem[] chargeEffect;
        public Light zapLight;

        public string idleAnimation = "vortigaunt_idle";
        public string walkAnimation = "vortigaunt_walk";
        public string runAnimation = "vortigaunt_run";
        public string meleeAnimation = "vortigaunt_claw";
        public string zapPowerupAnimation = "vortigaunt_zap_powerup";
        public string zapShootAnimation = "vortigaunt_zap_shoot";
        public string deathAnimation = "vortigaunt_death";

        public Transform currentTarget;
        public Vector3 lastKnownTargetPosition;
        public Vector3 patrolTarget;

        public float lastAttackTime = -100f;
        public float lastMeleeTime = -100f;
        public float lastSoundTime = -100f;
        public float lastSquadCheckTime = -100f;
        public float nextIdleSoundTime = -100f;

        public bool isAttacking = false;
        public bool isZapping = false;
        public bool isProvoked = false;
        public bool waitUntilProvoked = false;
        public int voicePitch;

        public List<Vortigaunt> squadMembers = new List<Vortigaunt>();
        public Transform resurrectTarget = null;

        public static readonly List<Transform> sharedPotentialTargets = new List<Transform>(32);
        public static float lastGlobalTargetScanTime = -100f;
        public static readonly float globalTargetScanInterval = 0.3f;
        public static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        public static float lastNPCCacheTime = -100f;
        public static readonly float npcCacheInterval = 0.5f;
        public float individualTargetCheckTime;
        public readonly float individualTargetCheckInterval = 0.5f;

        public string currentAnimation = string.Empty;

        public TrailRenderer[] chargeTrails;

        // Optimization: Cache raycast results and LOS checks
        public bool cachedCanZap = false;

        public float lastLOSCheckTime = -100f;
        public readonly float losCheckInterval = 0.3f;

        // Optimization: Cache distance calculations
        public float cachedDistanceToTarget = float.MaxValue;

        public float lastDistanceCheckTime = -100f;
        public readonly float distanceCheckInterval = 0.1f;

        public GameObject savedDoll;

        protected override void Start()
        {
            maxHealth = 60f;
            isDangerous = true;
            base.Start();

            waitUntilProvoked = Random.Range(0, 2) == 0;

            InitializeComponents();
            SetRandomPatrolTarget();
            voicePitch = Random.Range(85, 111);

            individualTargetCheckTime = Time.time + Random.Range(0f, individualTargetCheckInterval);
            nextIdleSoundTime = Time.time + Random.Range(5f, 15f);

            zapAudioSource = new GameObject("ZapAudioSource").AddComponent<AudioSource>();
            zapAudioSource.transform.SetParent(this.transform);
            zapAudioSource.transform.localPosition = Vector3.zero;
            zapAudioSource.maxDistance = 30f;
            zapAudioSource.spatialBlend = 1f;

            VortigauntManager.RegisterVortigaunt(this);
            StartNamedCoroutine("IdleSounds", IdleSoundRoutine());

            this.RagdollCounterpart = Plugin.Instance.VortigauntCounterpart;
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;

                FindBone("vortigaunt_free_reference").gameObject.SetActive(false); // Disable original model
                FindBone("vort_slave_pieces").gameObject.SetActive(false);

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());

                Destroy(this.gameObject.GetComponent<Rigidbody>());
                Destroy(this.gameObject.GetComponent<CapsuleCollider>());

                savedDoll = obj;
            };
        }

        private static List<Transform> boneSearchList = new List<Transform>(32);

        private Transform FindBone(string name, Transform targ = null)
        {
            boneSearchList.Clear();
            boneSearchList.Add(targ == null ? transform : targ);

            while (boneSearchList.Count > 0)
            {
                var current = boneSearchList[boneSearchList.Count - 1];
                boneSearchList.RemoveAt(boneSearchList.Count - 1);
                if (current.name == name)
                    return current;

                for (int i = 0, count = current.childCount; i < count; i++)
                {
                    boneSearchList.Add(current.GetChild(i));
                }
            }
            return null;
        }

        public void InitializeComponents()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            if (zapLight != null)
                zapLight.enabled = false;

            if (rb != null)
            {
                rb.mass = 80f;
                rb.drag = 2f;
                rb.angularDrag = 5f;
                rb.constraints = RigidbodyConstraints.FreezeRotation;
            }

            if (beamRenderers == null || beamRenderers.Length == 0)
            {
                beamRenderers = GetComponentsInChildren<LineRenderer>();
                foreach (var beam in beamRenderers)
                {
                    if (beam != null)
                        beam.enabled = false;
                }
            }

            zapEffect = GetComponentsInChildren<ParticleSystem>()
                .Where(ps => ps.gameObject.name.IndexOf("Zap", StringComparison.OrdinalIgnoreCase) >= 0)
                .ToArray();

            chargeEffect = GetComponentsInChildren<ParticleSystem>()
                .Where(ps => ps.gameObject.name.IndexOf("Charge", StringComparison.OrdinalIgnoreCase) >= 0)
                .ToArray();

            chargeTrails = GetComponentsInChildren<TrailRenderer>();

            for (int i = 0; i < chargeTrails.Length; i++)
            {
                var trail = chargeTrails[i];
                if (trail != null)
                {
                    trail.enabled = false;
                }
            }
        }

        protected override void Think()
        {
            if (isDead) return;

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                DetectTargets();
                UpdateSquad();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            UpdateState();
            HandleCurrentState();
        }

        public void LateUpdate()
        {
            // Optimization: Only update beams when they're active and we have a target
            if (isZapping && beamRenderers != null && beamRenderers.Length > 0 && currentTarget != null)
            {
                for (int i = 0; i < Mathf.Min(2, beamRenderers.Length); i++)
                {
                    var beam = beamRenderers[i];
                    if (beam != null && beam.enabled)
                    {
                        beam.SetPosition(0, beam.transform.position);
                    }
                }
            }
        }

        public static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GlobalGorillaTransform != null)
            {
                sharedPotentialTargets.Add(GlobalGorillaTransform);
            }

            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                var npcs = Plugin.EmulateFindGNPC();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead) continue;

                if (npc is ClassicScientist || npc is ClassicBarneyCalhoun)
                {
                    sharedPotentialTargets.Add(npc.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        public void DetectTargets()
        {
            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance > detectionRange) continue;

                if (target.root == GorillaTagger.Instance.transform.root && waitUntilProvoked && !isProvoked)
                    continue;

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = target;
                }
            }

            if (bestTarget != null && bestTarget != currentTarget)
            {
                currentTarget = bestTarget;
                lastKnownTargetPosition = bestTarget.position;

                // Reset cached values when target changes
                cachedDistanceToTarget = float.MaxValue;
                lastDistanceCheckTime = -100f;
                lastLOSCheckTime = -100f;

                if (currentState == State.Idle || currentState == State.Patrol)
                {
                    ChangeState(State.Alert);
                    PlaySound(alertSounds);
                    CallForHelp();
                }
            }
            else if (currentTarget != null)
            {
                float distanceToTarget = GetCachedDistanceToTarget();
                if (distanceToTarget > loseTargetRange)
                {
                    currentTarget = null;
                }
            }
        }

        // Optimization: Cache distance calculations
        public float GetCachedDistanceToTarget()
        {
            if (currentTarget == null) return float.MaxValue;

            if (Time.time - lastDistanceCheckTime > distanceCheckInterval)
            {
                cachedDistanceToTarget = Vector3.Distance(transform.position, currentTarget.position);
                lastDistanceCheckTime = Time.time;
            }

            return cachedDistanceToTarget;
        }

        public void UpdateSquad()
        {
            if (Time.time - lastSquadCheckTime < 2f) return;
            lastSquadCheckTime = Time.time;

            // Optimization: Use manager instead of FindObjectsOfType
            squadMembers = VortigauntManager.GetSquadMembers(squadName, transform.position, squadRange);
            squadMembers.Remove(this); // Remove self from squad members

            if (canResurrect && currentState != State.Resurrect && currentTarget == null)
            {
                CheckForResurrection();
            }
        }

        public void CheckForResurrection()
        {
            // Optimization: Use manager to find dead vortigaunts
            var deadVortigaunt = VortigauntManager.FindDeadVortigauntForResurrection(squadName, transform.position, resurrectRange);

            if (deadVortigaunt != null)
            {
                resurrectTarget = deadVortigaunt.transform;
                ChangeState(State.Resurrect);
            }
        }

        public void CallForHelp()
        {
            foreach (var squadMember in squadMembers)
            {
                if (squadMember != null && !squadMember.isDead)
                {
                    squadMember.isProvoked = true;
                    if (squadMember.currentTarget == null)
                    {
                        squadMember.currentTarget = currentTarget;
                        squadMember.lastKnownTargetPosition = lastKnownTargetPosition;
                        squadMember.ChangeState(State.Alert);
                    }
                }
            }
        }

        public void UpdateState()
        {
            previousState = currentState;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        ChangeState(State.Alert);
                    else if (Random.value < 0.1f)
                        ChangeState(State.Patrol);
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        ChangeState(State.Alert);
                    else if (Vector3.Distance(transform.position, patrolTarget) < 2f)
                        ChangeState(State.Idle);
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        ChangeState(State.Idle);
                    else
                        ChangeState(State.Hunt);
                    break;

                case State.Hunt:
                case State.Chase:
                    if (currentTarget == null)
                    {
                        ChangeState(State.Idle);
                    }
                    else
                    {
                        float distance = GetCachedDistanceToTarget();

                        if (distance <= meleeRange && Time.time - lastMeleeTime >= meleeAttackCooldown)
                        {
                            ChangeState(State.MeleeAttack);
                        }
                        else if (distance <= zapRange && Time.time - lastAttackTime >= attackCooldown && CanZap())
                        {
                            ChangeState(State.RangedAttack);
                        }
                    }
                    break;

                case State.MeleeAttack:
                case State.RangedAttack:
                    if (!isAttacking)
                        ChangeState(currentTarget != null ? State.Hunt : State.Idle);
                    break;

                case State.Resurrect:
                    if (resurrectTarget == null || !isAttacking)
                        ChangeState(State.Idle);
                    break;

                case State.TakeCover:
                    if (currentTarget == null || Time.time - lastAttackTime > 3f)
                        ChangeState(State.Hunt);
                    break;
            }
        }

        public void ChangeState(State newState)
        {
            if (currentState == newState) return;

            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("RangedAttack");
            StopNamedCoroutine("ResurrectSequence");

            previousState = currentState;
            currentState = newState;

            switch (newState)
            {
                case State.Patrol:
                    SetRandomPatrolTarget();
                    break;

                case State.MeleeAttack:
                    StartNamedCoroutine("MeleeAttack", PerformMeleeAttack());
                    break;

                case State.RangedAttack:
                    StartNamedCoroutine("RangedAttack", PerformZapAttack());
                    break;

                case State.Resurrect:
                    StartNamedCoroutine("ResurrectSequence", PerformResurrection());
                    break;
            }
        }

        public void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Idle:
                    HandleIdle();
                    break;

                case State.Patrol:
                    HandlePatrol();
                    break;

                case State.Alert:
                    HandleAlert();
                    break;

                case State.Hunt:
                case State.Chase:
                    HandleChase();
                    break;

                case State.TakeCover:
                    HandleTakeCover();
                    break;
            }
        }

        public void HandleIdle()
        {
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
            PlayAnim(idleAnimation);
        }

        public void HandlePatrol()
        {
            if (Vector3.Distance(transform.position, patrolTarget) > 1f)
            {
                MoveTowards(patrolTarget, walkSpeed);
                LookAt(patrolTarget, turnSpeed);
                PlayAnim(walkAnimation);
            }
            else
            {
                SetRandomPatrolTarget();
            }
        }

        public void HandleAlert()
        {
            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
                PlayAnim(idleAnimation);
            }
        }

        public void HandleChase()
        {
            if (currentTarget == null) return;

            float distance = GetCachedDistanceToTarget();
            lastKnownTargetPosition = currentTarget.position;

            MoveTowards(currentTarget.position, distance > 8f ? runSpeed : walkSpeed);
            LookAt(currentTarget.position, turnSpeed);
            PlayAnim(distance > 8f ? runAnimation : walkAnimation);
        }

        public void HandleTakeCover()
        {
            if (currentTarget != null)
            {
                Vector3 awayFromTarget = (transform.position - currentTarget.position).normalized;
                Vector3 coverPosition = transform.position + awayFromTarget * 5f;

                MoveTowards(coverPosition, runSpeed);
                PlayAnim(runAnimation);
            }
        }

        public void MoveTowards(Vector3 targetPosition, float speed)
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;

            if (rb != null)
            {
                Vector3 targetVelocity = direction * speed;
                targetVelocity.y = rb.velocity.y;
                rb.velocity = targetVelocity;
            }
        }

        public void SetRandomPatrolTarget()
        {
            Vector2 randomOffset = Random.insideUnitCircle * 8f;
            patrolTarget = transform.position + new Vector3(randomOffset.x, 0, randomOffset.y);
        }

        // Optimization: Cache LOS checks
        public bool CanZap()
        {
            if (currentTarget == null) return false;

            if (Time.time - lastLOSCheckTime > losCheckInterval)
            {
                Vector3 direction = (currentTarget.position - transform.position).normalized;
                RaycastHit hit;

                cachedCanZap = !Physics.Raycast(transform.position, direction, out hit,
                    Vector3.Distance(transform.position, currentTarget.position) - 0.005f, groundLayer);

                lastLOSCheckTime = Time.time;
            }

            return cachedCanZap;
        }

        public IEnumerator PerformMeleeAttack()
        {
            isAttacking = true;
            lastMeleeTime = Time.time;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 2f);

            PlayAnim(meleeAnimation);
            yield return new WaitForSeconds(0.19f);

            if (currentTarget != null && GetCachedDistanceToTarget() <= meleeRange)
            {
                DealMeleeDamage();
                PlaySound(attackHitSounds);
            }
            else
            {
                PlaySound(attackMissSounds);
            }

            isAttacking = false;
        }

        public IEnumerator PerformZapAttack()
        {
            isAttacking = true;
            isZapping = true;
            lastAttackTime = Time.time;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            PlaySound(alertSounds);
            zapAudioSource.PlayOneShot(zapCharge, 1f);
            zapAudioSource.PlayOneShot(zapDispell, 1f);

            PlayAnim(zapPowerupAnimation);

            CreateChargeBeam();

            yield return new WaitForSeconds(1.38f);

            PlaySound(zapSounds);
            PlaySound(alertSounds);

            if (currentTarget != null)
            {
                CreateZapBeam();
                if (CanZap())
                {
                    DealZapDamage();
                }
            }

            yield return new WaitForSeconds(0.5f);

            ClearBeams();
            if (zapLight != null)
                zapLight.enabled = false;

            yield return new WaitForSeconds(1f);

            isAttacking = false;
            isZapping = false;
        }

        public IEnumerator PerformResurrection()
        {
            if (resurrectTarget == null) yield break;

            isAttacking = true;

            PlayAnim(zapPowerupAnimation);
            LookAt(resurrectTarget.position, turnSpeed);

            yield return new WaitForSeconds(1.5f);

            CreateResurrectionBeam();
            PlaySound(zapSounds);

            yield return new WaitForSeconds(2f);

            var deadVortigaunt = resurrectTarget.GetComponent<Vortigaunt>();
            if (deadVortigaunt != null && deadVortigaunt.isDead)
            {
                Debug.Log("Vortigaunt resurrection attempted");

                Destroy(deadVortigaunt.gameObject, 0.002f);
                Destroy(deadVortigaunt.savedDoll, 0.002f);
                Plugin.Instance.SpawnVortigaunt(deadVortigaunt.savedDoll.transform.position, deadVortigaunt.savedDoll.transform.rotation);
            }

            ClearBeams();
            isAttacking = false;
            resurrectTarget = null;
        }

        public void CreateZapBeam()
        {
            if (beamRenderers != null && beamRenderers.Length > 0 && currentTarget != null)
            {
                for (int i = 0; i < Mathf.Min(2, beamRenderers.Length); i++)
                {
                    var beam = beamRenderers[i];
                    if (beam != null)
                    {
                        // do a raycast towards the target to see if we hit anything
                        // if we do, set the beam end position to the hit point
                        Physics.Raycast(
                            beam.transform.position,
                            (currentTarget.position - beam.transform.position).normalized,
                            out RaycastHit hit,
                            Vector3.Distance(beam.transform.position, currentTarget.position) - 0.005f,
                            (1 << LayerMask.NameToLayer("Default")) | groundLayer);

                        beam.enabled = true;
                        beam.SetPosition(0, beam.transform.position);

                        if (hit.collider != null)
                        {
                            beam.SetPosition(1, hit.point);
                            CreateZapEffect(hit.point, 0.5f);
                        }
                        else
                        {
                            beam.SetPosition(1, currentTarget.position);
                            CreateZapEffect(currentTarget.position, 0.5f);
                        }

                        beam.startColor = new Color(0.7f, 1f, 0.4f, 1f);
                        beam.endColor = new Color(0.7f, 1f, 0.4f, 0.5f);
                    }
                }
            }

            if (zapEffect != null && zapEffect.Length > 0)
            {
                // do a for loop
                for (int i = 0; i < zapEffect.Length; i++)
                {
                    var zap = zapEffect[i];
                    if (zap != null)
                    {
                        zap.Play();
                    }
                }
            }
            if (chargeEffect != null && chargeEffect.Length > 0)
            {
                // do a for loop
                for (int i = 0; i < chargeEffect.Length; i++)
                {
                    var zap = chargeEffect[i];
                    if (zap != null)
                    {
                        zap.Stop();
                    }
                }
            }
        }

        public void CreateChargeBeam()
        {
            if (beamRenderers != null && beamRenderers.Length > 0 && currentTarget != null)
            {
                for (int i = 0; i < Mathf.Min(2, beamRenderers.Length); i++)
                {
                    var beam = beamRenderers[i];
                    if (beam != null)
                    {
                        // Raycast down with randomness for chaotic ground-energy effect
                        if (Physics.Raycast(
                                beam.transform.position + Random.insideUnitSphere * 0.2f,
                                Vector3.down,
                                out RaycastHit hit,
                                300f,
                                (1 << LayerMask.NameToLayer("Default")) | groundLayer))
                        {
                            beam.enabled = true;
                            beam.SetPosition(0, beam.transform.position);
                            beam.SetPosition(1, hit.point);
                            CreateChargeEffect(hit.point, 1.08f);
                            StartCoroutine(CreateZapEffectAfterTimeCoroutine(hit.point, 1.08f));
                            beam.startColor = new Color(0.7f, 1f, 0.4f, 1f);
                            beam.endColor = new Color(0.7f, 1f, 0.4f, 0.5f);
                        }
                        else
                        {
                            beam.enabled = false;
                        }
                    }
                }
            }

            if (chargeEffect != null && chargeEffect.Length > 0)
            {
                // do a for loop
                for (int i = 0; i < chargeEffect.Length; i++)
                {
                    var zap = chargeEffect[i];
                    if (zap != null)
                    {
                        zap.Play();
                    }
                }
            }

            if (chargeTrails != null && chargeTrails.Length > 0)
            {
                for (int i = 0; i < chargeTrails.Length; i++)
                {
                    var trail = chargeTrails[i];
                    if (trail != null)
                    {
                        trail.Clear();
                        trail.enabled = true;
                    }
                }
            }
        }

        public IEnumerator CreateZapEffectAfterTimeCoroutine(Vector3 position, float delay)
        {
            yield return new WaitForSeconds(delay);
            CreateZapEffect(position, 0.5f);
        }

        public void CreateZapEffect(Vector3 position, float howLong)
        {
            if (Plugin.Instance.VortiGauntZapEffect != null)
            {
                GameObject cool = GameObject.Instantiate(Plugin.Instance.VortiGauntZapEffect, position, Quaternion.identity);
                cool.GetComponentInChildren<ParticleSystem>().Play();
                GameObject.Destroy(cool, howLong);
            }
        }

        public void CreateChargeEffect(Vector3 position, float howLong)
        {
            if (Plugin.Instance.VortiGauntChargeEffect != null)
            {
                GameObject cool = GameObject.Instantiate(Plugin.Instance.VortiGauntChargeEffect, position, Quaternion.identity);
                cool.GetComponentInChildren<ParticleSystem>().Play();
                GameObject.Destroy(cool, howLong);
            }
        }

        public void CreateResurrectionBeam()
        {
            if (beamRenderers != null && beamRenderers.Length > 0 && resurrectTarget != null)
            {
                var beam = beamRenderers[0];
                if (beam != null)
                {
                    beam.enabled = true;
                    beam.SetPosition(0, transform.position + Vector3.up * 1.5f);
                    beam.SetPosition(1, resurrectTarget.position + Vector3.up * 0.5f);
                    beam.startColor = new Color(0.7f, 1f, 0.4f, 1f);
                    beam.endColor = new Color(0.7f, 1f, 0.4f, 0.8f);
                }
            }
        }

        public void ClearBeams()
        {
            if (beamRenderers != null)
            {
                foreach (var beam in beamRenderers)
                {
                    if (beam != null)
                        beam.enabled = false;
                }
            }
            if (chargeEffect != null && chargeEffect.Length > 0)
            {
                // do a for loop
                for (int i = 0; i < chargeEffect.Length; i++)
                {
                    var zap = chargeEffect[i];
                    if (zap != null)
                    {
                        zap.Stop();
                    }
                }
            }
            if (chargeTrails != null && chargeTrails.Length > 0)
            {
                for (int i = 0; i < chargeTrails.Length; i++)
                {
                    var trail = chargeTrails[i];
                    if (trail != null)
                    {
                        trail.enabled = false;
                    }
                }
            }
        }

        public void DealMeleeDamage()
        {
            if (currentTarget == null) return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(meleeDamage, "Vortigaunt");

                Vector3 knockback = (currentTarget.position - transform.position).normalized;
                knockback.y = 0.5f;
                GTHealth.Instance.DoLaunch(knockback * 8f);
            }
            else if (currentTarget.GetComponent<GNPC>() != null)
            {
                var npc = currentTarget.GetComponent<GNPC>();
                npc.TakeDamage(meleeDamage, "Vortigaunt");
            }
        }

        public void DealZapDamage()
        {
            if (currentTarget == null) return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(zapDamage, "Vortigaunt");
            }
            else if (currentTarget.GetComponent<GNPC>() != null)
            {
                var npc = currentTarget.GetComponent<GNPC>();
                npc.TakeDamage(zapDamage, "Vortigaunt");
            }
        }

        public IEnumerator IdleSoundRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(Random.Range(8f, 20f));

                if (currentState == State.Idle && !isAttacking)
                {
                    PlaySound(idleSounds);
                }
            }
        }

        public void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
                if (currentAnimation == animName) return;
                animator.CrossFade(animName, 0.05f);
                currentAnimation = animName;
            }
        }

        public void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null) return;

            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.pitch = voicePitch / 100f;
                audioSource.PlayOneShot(clip);
            }
        }

        public override void TakeDamage(float damage)
        {
            if (isDead) return;

            isProvoked = true;
            PlaySound(painSounds);

            foreach (var squadMember in squadMembers)
            {
                if (squadMember != null)
                    squadMember.isProvoked = true;
            }

            if (currentState != State.TakeCover && Random.value < 0.3f)
            {
                ChangeState(State.TakeCover);
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnim(deathAnimation);
            PlaySound(deathSounds);

            ClearBeams();

            if (zapLight != null)
                zapLight.enabled = false;

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            VortigauntManager.MarkAsDead(this);
            StopNamedCoroutine("IdleSounds");

            //Destroy(gameObject, 5f);
        }

        protected override void OnDestroy()
        {
            VortigauntManager.UnregisterVortigaunt(this);
            base.OnDestroy();
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }
    }
}
