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
using System.Collections;
using System.Collections.Generic;
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public sealed class RetroHoundeye : GNPC
    {
        private const float Unit = .019f;
        internal const float BlastRadius = 384f * Unit;
        internal const float BlastDamage = 15f;
        internal const float WalkSpeed = 38.03468f * Unit * 30f / 35f;
        internal const float LimpSpeed = 38.71131f * Unit * 30f / 22f;
        internal const float RunSpeed = 245.75314f * Unit * 30f / 18f;
        private const float PackRadius = 1024f * Unit;
        private const float ChargeTime = 59f / 25f;
        private const string Model = "assets/bundledassets/gphys/models/retrohoundeye/";
        private const string Audio = "assets/bundledassets/gphys/audio/houndeye/he_";
        private static readonly Color32[] RingColors =
        {
            new(188, 220, 255, 255),
            new(101, 133, 221, 255),
            new(67, 85, 255, 255),
            new(62, 33, 211, 255)
        };
        private static readonly Dictionary<string, AudioClip> Sounds = new();
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly int Gait = Animator.StringToHash("Gait");
        private enum Activity { Idle, Guard, Walk, Run, Charge, Recover, Hurt, Hop, Sleep, Wake, Dead }

        private readonly RaycastHit[] sightHits = new RaycastHit[32];
        private readonly Collider[] blastHits = new Collider[96];
        private readonly HashSet<GoldSrcActor> hitBrushes = new();
        private readonly List<RetroHoundeye> pack = new(4);
        private NavMeshAgent agent;
        private Animator animator;
        private AudioSource voice;
        private GameObject rings;
        private Transform enemy;
        private RetroHoundeye leader;
        private Activity activity;
        private string sequence;
        private Vector3 lastSeen, hopStart, hopEnd;
        private Vector3? lookAtNoise;
        private ScentManager.Scent lastNoise;
        private float nextScan, nextPath, nextIdle, nextPack, nextBlink, nextAttack;
        private float sawEnemyAt, actionStart, actionEnd, sleepUntil;
        private bool chargeSoundPending, sleeping, confirmedEnemy;
        private Renderer eyeRenderer;
        private int eyeSlot, currentEye;
        private readonly Material[] eyes = new Material[3];
        private readonly List<Material> eyeMaterials = new();

        public override string NpcClass => "Xen-DangerousAll";
        public override string GetCurrentState() => activity.ToString();
        public override Vector3 EyePosition() => transform.position + Vector3.up * (28f * Unit);
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * (18f * Unit);
        public override Color GetBloodColor() => new(.67f, .69f, .05f);

        protected override void InitializeGNPC()
        {
            maxHealth = 20f;
            deathCreatesRagdoll = false;
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            voice = GetComponent<AudioSource>();
            agent.updateRotation = false;
            agent.autoTraverseOffMeshLink = false;
            animator.applyRootMotion = false;
            rings = Plugin.Instance.LoadAsset<GameObject>(Model + "effects/retro houndeye rings.prefab");
            FindEyes();
            nextIdle = Time.time + Random.Range(4f, 8f);
            Play("idle1");
            GibType = "AlienGib";
            base.InitializeGNPC();
        }

        private bool OnMesh => agent.enabled && agent.isOnNavMesh;
        private static Vector3 Center(Transform target) =>
            target.TryGetComponent<GNPC>(out var npc) ? npc.WorldSpaceCenter() : target.position;

        private static bool Hostile(Transform target)
        {
            if (!AGrunt.IsAlive(target)) return false;
            return target.TryGetComponent<GNPC>(out var npc)
                ? npc is not (RetroHoundeye or Houndeye or RetroBullsquid or Bullchicken)
                : RetroPlayerTargets.IsPlayer(target);
        }

        public override bool CanSee(Transform target)
        {
            if (!target) return false;
            Vector3 delta = Center(target) - EyePosition();
            int count = Physics.RaycastNonAlloc(EyePosition(), delta.normalized, sightHits, delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = sightHits[i].collider;
                if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(target) ||
                    hit.GetComponentInParent<GNPC>() || hit.GetComponentInParent<VRRig>() || GameBindings.IsPlayer(hit.gameObject))
                    continue;
                return false;
            }
            return true;
        }

        public override Transform Look()
        {
            Transform best = null;
            float range = PackRadius;
            Consider(GlobalGorillaTransform);
            foreach (var head in RetroPlayerTargets.RemoteHeads()) Consider(head);
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc) Consider(npc.transform);
            return best;

            void Consider(Transform candidate)
            {
                if (!Hostile(candidate)) return;
                Vector3 direction = Center(candidate) - EyePosition();
                if (direction.magnitude >= range || (!sleeping && Vector3.Dot(transform.forward, direction.normalized) < .5f) ||
                    !CanSee(candidate)) return;
                best = candidate;
                range = direction.magnitude;
            }
        }

        private void FindPack()
        {
            if (Time.time < nextPack) return;
            nextPack = Time.time + .75f;
            if (leader && (leader.IsDead || !leader.canThink ||
                (leader.transform.position - transform.position).sqrMagnitude > PackRadius * PackRadius))
                LeavePack();
            if (leader) return;
            pack.RemoveAll(member => !member || member.IsDead || !member.canThink || member != this && member.leader != this);

            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (npc is not RetroHoundeye candidate || !candidate || candidate == this || !candidate.canThink ||
                    candidate.leader || candidate.pack.Count >= 4 || candidate.GetInstanceID() >= GetInstanceID() ||
                    (candidate.transform.position - transform.position).sqrMagnitude > PackRadius * PackRadius ||
                    !CanSee(candidate.transform)) continue;
                if (pack.Count > 1) continue;
                pack.Clear();
                if (!candidate.pack.Contains(candidate)) candidate.pack.Add(candidate);
                candidate.pack.Add(this);
                leader = candidate;
                return;
            }
            if (!pack.Contains(this)) pack.Add(this);
        }

        private void LeavePack()
        {
            if (leader) leader.pack.Remove(this);
            leader = null;
        }

        private List<RetroHoundeye> Members => leader ? leader.pack : pack;

        private void AcquireEnemy()
        {
            if (Time.time < nextScan) return;
            nextScan = Time.time + .2f;
            if (!Hostile(enemy) || Time.time - sawEnemyAt > 5f)
            {
                enemy = Look();
                confirmedEnemy = false;
                if (enemy) Call("alert", 3);
                else if (leader && Hostile(leader.enemy) && leader.confirmedEnemy)
                {
                    enemy = leader.enemy;
                    lastSeen = leader.lastSeen;
                    sawEnemyAt = leader.sawEnemyAt;
                }
                else
                {
                    foreach (var member in Members)
                    {
                        if (member == this || !member || !member.confirmedEnemy || !Hostile(member.enemy)) continue;
                        enemy = member.enemy;
                        lastSeen = member.lastSeen;
                        sawEnemyAt = member.sawEnemyAt;
                        break;
                    }
                }
            }
            if (enemy && CanSee(enemy))
            {
                lastSeen = enemy.position;
                sawEnemyAt = Time.time;
                confirmedEnemy = true;
            }
        }

        protected override void Think()
        {
            SetNextThink(.1f);
            FindPack();
            AcquireEnemy();
            bool loud = false;
            bool heard = !enemy && (sleeping || Time.time >= actionEnd) && TryHear(out loud);
            if (sleeping && (enemy || heard || Time.time >= sleepUntil))
            {
                sleeping = false;
                SetEye(0);
                StartAction(Activity.Wake, enemy || loud ? "wakefast" : "sleeptostand", 23f / 30f);
            }
            if (activity == Activity.Charge || Time.time < actionEnd) return;
            if (sleeping)
            {
                Play("sleep");
                return;
            }

            if (!enemy)
            {
                if (heard)
                {
                    StartAction(Activity.Guard, "madidle", 1f);
                    return;
                }
                if (activity == Activity.Guard) lookAtNoise = null;
                Rest();
                return;
            }

            Vector3 delta = Center(enemy) - WorldSpaceCenter();
            Vector3 direction = Vector3.ProjectOnPlane(delta, Vector3.up).normalized;
            if (delta.magnitude <= BlastRadius * .5f && Vector3.Dot(transform.forward, direction) >= .3f &&
                Time.time >= nextAttack && CanSee(enemy) && CanCharge())
            {
                StartAction(Activity.Charge, "attack", ChargeTime);
                chargeSoundPending = true;
            }
            else if (!confirmedEnemy || delta.magnitude > BlastRadius * .4f || Time.time - sawEnemyAt > .3f)
                Move(lastSeen, RunSpeed);
            else
            {
                Stop();
                if (activity != Activity.Guard) Play("madidle");
                activity = Activity.Guard;
            }
        }

        private bool TryHear(out bool loud)
        {
            ScentManager.Scent best = null;
            float closest = BlastRadius * BlastRadius;
            foreach (var noise in ScentManager.cachedScents)
            {
                if (!noise || noise == lastNoise || noise.Duration <= 0f ||
                    noise.ScentKind is not (ScentManager.Scents.Gunfire or ScentManager.Scents.Explosion or ScentManager.Scents.SmellDanger))
                    continue;
                float distance = (noise.transform.position - transform.position).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                best = noise;
            }
            loud = best && (best.ScentKind == ScentManager.Scents.Explosion || closest <= BlastRadius * BlastRadius * .25f);
            if (!best) return false;
            lastNoise = best;
            lookAtNoise = best.transform.position - transform.position;
            return true;
        }

        private bool CanCharge()
        {
            int charging = 0;
            foreach (var member in Members)
                if (member && member != this && member.activity == Activity.Charge && member.canThink) charging++;
            return charging < 3;
        }

        private void Rest()
        {
            if (leader && Vector3.Distance(leader.transform.position, transform.position) > 2.25f)
            {
                Move(leader.transform.position, WalkSpeed);
                return;
            }
            Stop();
            if (activity != Activity.Idle) Play("idle1");
            activity = Activity.Idle;
            if (Time.time < nextIdle) return;
            nextIdle = Time.time + Random.Range(4f, 9f);
            if (leader && Random.value < 1f / 30f)
            {
                sleeping = true;
                sleepUntil = Time.time + Random.Range(13f, 19f);
                SetEye(2);
                StartAction(Activity.Sleep, "gotosleep", 10f);
            }
            else if (!leader && pack.Count > 1 && Random.value < .4f)
            {
                StartAction(Activity.Guard, "leaderlook", 4f);
                Call("hunt", 4);
            }
            else
            {
                Play(Random.value < .5f ? "idle2" : "idle3");
                Call("idle", 4);
            }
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
            if (!NavMesh.SamplePosition(goal, out var point, 1.25f, NavMesh.AllAreas)) return;
            agent.speed = speed == WalkSpeed && CurrentHealth < maxHealth * .4f ? LimpSpeed : speed;
            agent.stoppingDistance = speed == RunSpeed ? BlastRadius * .32f : 1.55f;
            agent.isStopped = false;
            agent.SetDestination(point.position);
        }

        private void Stop()
        {
            if (!OnMesh || agent.isStopped) return;
            agent.ResetPath();
            agent.isStopped = true;
        }

        private bool possessedCharge;
        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => activity == Activity.Charge || Time.time < actionEnd && activity == Activity.Recover;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) =>
            sprint ? RunSpeed : CurrentHealth < maxHealth * .4f ? LimpSpeed : WalkSpeed;

        private void StartAction(Activity next, string clip, float duration)
        {
            Stop();
            activity = next;
            actionStart = Time.time;
            actionEnd = actionStart + duration;
            chargeSoundPending = false;
            Play(clip, true);
        }

        protected override void Update()
        {
            base.Update();
            bool possessed = isBeingMindControlled;
            if (possessedCharge && (!possessed || IsDead))
            {
                possessedCharge = false;
                StartAction(Activity.Idle, "idle1", 0f);
            }
            if ((!canThink && !possessed) || IsDead)
            {
                Stop();
                if (activity == Activity.Charge)
                {
                    activity = Activity.Idle;
                    actionEnd = 0f;
                    Play("idle1");
                }
                return;
            }

            bool moving = OnMesh && !agent.isStopped && agent.velocity.sqrMagnitude > .01f;
            Vector3 direction = moving ? agent.desiredVelocity : enemy && activity != Activity.Hop
                ? lastSeen - transform.position : lookAtNoise.GetValueOrDefault();
            direction.y = 0f;
            if (!possessed && direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                    (activity == Activity.Charge ? 90f : 120f) * Time.deltaTime);

            UpdateEyes();
            if (activity == Activity.Charge)
            {
                if (chargeSoundPending && Time.time >= actionStart + 5f / 25f)
                {
                    chargeSoundPending = false;
                    Call("attack", 3);
                }
                if (Time.time >= actionEnd)
                {
                    SonicAttack();
                    possessedCharge = false;
                    nextAttack = Time.time + .45f;
                    StartAction(Activity.Recover, "madidle", .35f);
                }
                return;
            }
            if (activity == Activity.Hop && OnMesh) UpdateHop();
            if (Time.time < actionEnd) return;
            if (!moving)
            {
                if (possessed)
                {
                    activity = Activity.Idle;
                    Play("idle1");
                }
                return;
            }
            activity = agent.speed == RunSpeed ? Activity.Run : Activity.Walk;
            animator.SetFloat(Gait, Mathf.Clamp(agent.velocity.magnitude / agent.speed, .15f, 1.15f));
            HandleStateChange();
        }

        private void UpdateHop()
        {
            float travel = Mathf.Clamp01((Time.time - actionStart - .2f) / .65f);
            agent.Move(Vector3.Lerp(hopStart, hopEnd, travel) - agent.nextPosition);
        }

        protected internal override float PossessedAttackInterval => 1.6f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            if (activity == Activity.Charge || Time.time < nextAttack) return true;
            StartAction(Activity.Charge, "attack", ChargeTime);
            possessedCharge = chargeSoundPending = true;
            return true;
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect == "houndblasteffect" && direction.x is >= 1f and <= 4f)
                PlaySonicEffect(point, (int)direction.x);
        }

        private void PlaySonicEffect(Vector3 position, int members)
        {
            Call("blast", 3);
            if (rings)
            {
                var effect = Instantiate(rings, position + Vector3.up * (16f * Unit), Quaternion.identity);
                Destroy(effect, .25f);
                StartCoroutine(ExpandRings(effect, RingColors[members - 1]));
            }
        }

        private void SonicAttack()
        {
            if (IsNetworkReplica) return;
            int members = 0;
            foreach (var member in Members)
                if (member && member.canThink && !member.IsDead) members++;
            members = Mathf.Clamp(members, 1, 4);
            PlaySonicEffect(transform.position, members);
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "houndblasteffect", transform.position,
                new Vector3(members, 0f, 0f));

            float power = BlastDamage * (1f + (members - 1) * 1.1f);
            Transform player = GlobalGorillaTransform;
            if (!isBeingMindControlled && player && GTHealth.Instance)
            {
                float damage = BlastAt(player.position, power);
                if (damage > 0) GTHealth.Instance.Damage(damage * (CanSee(player) ? 1f : .5f), DamageType.Sonic, "Retro Houndeye");
            }
            foreach (var head in RetroPlayerTargets.RemoteHeads())
            {
                float damage = BlastAt(head.position, power);
                if (damage > 0f) RetroPlayerTargets.DamageRemote(head, damage * (CanSee(head) ? 1f : .5f), "Retro Houndeye", this, DamageType.Sonic);
            }
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType.ToArray())
            {
                if (!npc || npc.IsDead || npc is RetroHoundeye or Houndeye) continue;
                float damage = BlastAt(npc.WorldSpaceCenter(), power);
                if (damage > 0 && CanSee(npc.transform)) npc.TakeDamage(damage, DamageType.Sonic, "Retro Houndeye");
            }
            int count = Physics.OverlapSphereNonAlloc(transform.position, BlastRadius, blastHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            hitBrushes.Clear();
            for (int i = 0; i < count; i++)
            {
                Collider collider = blastHits[i];
                if (collider.TryGetComponent<GoldSrcActor>(out var brush) && hitBrushes.Add(brush))
                    brush.ApplySonicDamage(BlastAt(collider.bounds.center, power), gameObject);
            }
        }

        private float BlastAt(Vector3 point, float power) =>
            Mathf.Max(0f, power * (1f - Vector3.Distance(transform.position, point) / BlastRadius));

        private static IEnumerator ExpandRings(GameObject effect, Color color)
        {
            var renderers = effect.GetComponentsInChildren<MeshRenderer>();
            var properties = new MaterialPropertyBlock();
            for (float age = 0f; age < .2f && effect; age += Time.deltaTime)
            {
                float progress = age / .2f;
                float radius = Mathf.Lerp(.12f, BlastRadius, progress);
                effect.transform.localScale = new Vector3(radius, 1f, radius);
                color.a = 1f - progress * .32f;
                properties.SetColor(Tint, color);
                foreach (var renderer in renderers) renderer.SetPropertyBlock(properties);
                yield return null;
            }
            if (effect) Destroy(effect);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (!canThink || damage <= 0f || CurrentHealth <= 0f) return;
            Call("pain", 3, 3);
            if (sleeping)
            {
                sleeping = false;
                SetEye(0);
                StartAction(Activity.Wake, "wakefast", 23f / 30f);
                return;
            }
            if (activity == Activity.Hop || (activity == Activity.Hurt && Time.time < actionEnd) ||
                (activity == Activity.Charge && damage < 10f)) return;
            if (enemy && OnMesh && Random.value < .4f)
            {
                hopStart = transform.position;
                Vector3 retreat = hopStart - transform.forward * (90f * Unit);
                if (!agent.Raycast(retreat, out _))
                {
                    hopEnd = retreat;
                    StartAction(Activity.Hop, "jumpback", 28f / 30f);
                    return;
                }
            }
            StartAction(Activity.Hurt, damage >= 10f ? "flinch_small" : "flinch_small2", damage >= 10f ? .6f : .3f);
        }

        protected override void OnDie()
        {
            Stop();
            LeavePack();
            pack.Clear();
            activity = Activity.Dead;
            SetEye(2);
            Call("die", 3);
            Play("die" + Random.Range(1, 4), true);
        }

        public override void HandleForceChangeState(string newState)
        {
            if (!canThink || IsDead) return;
            if (string.Equals(newState, "Sleep", StringComparison.OrdinalIgnoreCase))
            {
                enemy = null;
                sleeping = true;
                sleepUntil = Time.time + 15f;
                SetEye(2);
                StartAction(Activity.Sleep, "gotosleep", 10f);
            }
            else if (Enum.TryParse(newState, true, out Activity next) && next is Activity.Idle or Activity.Walk or Activity.Run)
            {
                sleeping = false;
                actionEnd = 0f;
                Stop();
                activity = next;
                animator.SetFloat(Gait, 1f);
                HandleStateChange();
            }
        }

        protected override void HandleStateChange() =>
            Play(activity == Activity.Run ? "run" : activity == Activity.Walk
                ? agent.speed == LimpSpeed ? "walk_limp" : "walk2" : "idle1");

        private void Play(string clip, bool restart = false)
        {
            if (!restart && clip == sequence) return;
            sequence = clip;
            animator.CrossFadeInFixedTime("Base Layer." + clip, .08f, 0, 0f);
        }

        private void Call(string group, int count, int first = 1)
        {
            string path = Audio + group + Random.Range(first, first + count) + ".wav";
            if (!Sounds.TryGetValue(path, out var clip))
                Sounds[path] = clip = Plugin.Instance.LoadAsset<AudioClip>(path);
            if (clip) voice.PlayOneShot(clip);
        }

        private void FindEyes()
        {
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material || !string.Equals(material.name, "eye.bmp", StringComparison.OrdinalIgnoreCase)) continue;
                    eyeRenderer = renderer;
                    eyeSlot = i;
                    eyes[0] = material;
                    eyes[1] = Plugin.Instance.LoadAsset<Material>(Model + "eye1.mat");
                    eyes[2] = Plugin.Instance.LoadAsset<Material>(Model + "eye2.mat");
                    return;
                }
            }
        }

        private void UpdateEyes()
        {
            if (!eyeRenderer || sleeping) return;
            if (Time.time >= nextBlink) nextBlink = Time.time + Random.Range(1.6f, 4f);
            float remaining = nextBlink - Time.time;
            SetEye(remaining < .06f ? 1 : remaining < .13f ? 2 : remaining < .19f ? 1 : 0);
        }

        private void SetEye(int frame)
        {
            if (!eyeRenderer || currentEye == frame || !eyes[frame]) return;
            eyeRenderer.GetSharedMaterials(eyeMaterials);
            if (eyeSlot >= eyeMaterials.Count) return;
            eyeMaterials[eyeSlot] = eyes[frame];
            eyeRenderer.SetSharedMaterials(eyeMaterials);
            currentEye = frame;
        }
    }
}
