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
using System;
using System.Linq;
using GPhys.Abstracts;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;
using GPhys.PhysNetwork;

namespace GPhys.Types.Objects
{
    public sealed class Hassasin : GNPC
    {
        private enum Schedule { Idle, Hide, Fail, Hunt, Cover, Exposed, Shoot, Grenade, Jump, Air, Land, Dead }
        private const float Unit = .0254f, FireRange = 2048f * Unit, JumpRange = 128f * Unit;
        private const float WalkSpeed = 1.6f, RunSpeed = 4.2f;
        public override string NpcClass => "Black Ops";
        private NavMeshAgent agent;
        private NavMeshPath path;
        private Animator animator;
        private Transform head, muzzle;
        private readonly Dictionary<string, float> lengths = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly RaycastHit[] hits = new RaycastHit[64];
        private readonly Collider[] overlaps = new Collider[24];
        private Vector3 modelOrigin, lastSeen;
        private Transform enemy;
        private Schedule schedule;
        private string sequence;
        private float until, seenAt, nextSight, nextPath, nextBind, moveDeadline;
        private float floorOffset, floorVelocity;
        private int frustration;
        private bool moving, hurt, heavyDamage, exposedShot, airborne, badJump;
        private bool pendingShot, pendingGrenade, pendingJump;
        private int firedEventMask;
        private static readonly int AimPitch = Animator.StringToHash("AimPitch");
        private bool hasAimPitch;
        private bool spawnedRagdoll;
        private bool OnMesh => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
        private NavMeshQueryFilter Filter => new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        private Vector3 GunPosition => muzzle != null ? muzzle.position : EyePosition();
        private static Vector3 Flat(Vector3 direction) => Vector3.ProjectOnPlane(direction, Vector3.up);

        protected override void InitializeGNPC()
        {
            maxHealth = 50f;
            RagdollCounterpart = Plugin.Instance.HassasinCounterpart;
            CustomRagdollManag += MatchRagdoll;
            path = new NavMeshPath();
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                modelOrigin = animator.transform.localPosition;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.gameObject.AddComponent<HassasinAnimationEvents>().Owner = this;
                hasAimPitch = animator.parameters.Any(parameter => parameter.nameHash == AimPitch);
                if (animator.runtimeAnimatorController != null)
                    foreach (var clip in animator.runtimeAnimatorController.animationClips) lengths[clip.name] = clip.length;
                var bones = animator.GetComponentsInChildren<Transform>(true);
                head = bones.FirstOrDefault(bone => bone.name == "Bip01 Head");
                muzzle = bones.FirstOrDefault(bone => bone.name == "HassasinMuzzle");
            }
            if (TryGetComponent<Rigidbody>(out var body)) { body.isKinematic = true; body.useGravity = false; }
            InitializeEffects();
            BindAgent();
            Begin(Schedule.Idle, "idle1");
            base.InitializeGNPC();
        }

        private void BindAgent()
        {
            if (agent == null || airborne || OnMesh) return;
            if (!TryGetSupport(transform.position, out var floor) ||
                !NavMesh.SamplePosition(floor.point, out var point, .35f, Filter) ||
                !TryGetSupport(point.position, out var navFloor) ||
                Mathf.Abs(navFloor.point.y - floor.point.y) > GroundTolerance) return;
            agent.enabled = false;
            transform.position = point.position;
            agent.updatePosition = true;
            agent.updateRotation = false;
            agent.autoTraverseOffMeshLink = false;
            agent.enabled = true;
            if (OnMesh) agent.isStopped = true;
        }

        public override Vector3 EyePosition() => head != null ? head.position : transform.position + Vector3.up * 1.2f;
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * .75f;
        private bool Hostile(Transform target)
        {
            if (!AGrunt.IsAlive(target) || target.IsChildOf(transform)) return false;
            if (target == GlobalGorillaTransform) return true;
            if (target.TryGetComponent<GNPC>(out var npc)) return !npc.NpcClass.Equals(NpcClass, StringComparison.OrdinalIgnoreCase) && npc is not Hornet;
            var rig = target.GetComponentInParent<VRRig>();
            return rig != null && !rig.isLocal;
        }

        public override Transform Look()
        {
            Transform nearest = null;
            float distance = FireRange * FireRange;
            void Consider(Transform candidate)
            {
                if (!Hostile(candidate)) return;
                Vector3 delta = AGrunt.AimPoint(candidate) - EyePosition();
                if (delta.sqrMagnitude >= distance || Vector3.Dot(transform.forward, delta.normalized) < -.7f || !CanSee(candidate)) return;
                nearest = candidate;
                distance = delta.sqrMagnitude;
            }
            Consider(GlobalGorillaTransform);
            foreach (var npc in GNPC.TargetableNPCs) if (npc != null && npc != this) Consider(npc.transform);
            var players = GlobalPlayerManager.Instance?.ActiveRigs;
            if (players != null) foreach (var rig in players) if (rig != null && !rig.isLocal && rig.headMesh != null) Consider(rig.headMesh.transform);
            return nearest;
        }

        private bool Trace(Vector3 from, Vector3 to, out RaycastHit nearest, Transform ignored = null)
        {
            Vector3 delta = to - from;
            int count = Physics.RaycastNonAlloc(from, delta.normalized, hits, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit[] results = hits;
            if (count == hits.Length) { results = Physics.RaycastAll(from, delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore); count = results.Length; }
            nearest = default;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = results[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform) ||
                    ignored != null && hit.collider.transform.IsChildOf(ignored) || hit.distance >= distance) continue;
                nearest = hit;
                distance = hit.distance;
            }
            return nearest.collider != null;
        }

        private bool ClearShot(Vector3 from, Transform target) => target != null &&
            (!Trace(from, AGrunt.AimPoint(target), out var hit) || AGrunt.HitTarget(hit.collider) == target || hit.collider.transform.IsChildOf(target));
        public override bool CanSee(Transform target) => Hostile(target) && ClearShot(EyePosition(), target);

        protected override void Think()
        {
            if (IsDead) return;
            SetNextThink(.1f);
            float now = Time.time;
            if (now >= nextSight)
            {
                nextSight = now + .15f;
                if (!Hostile(enemy) || now - seenAt > 3f) enemy = Look();
                if (Hostile(enemy) && CanSee(enemy)) { lastSeen = AGrunt.AimPoint(enemy); seenAt = now; }
            }
            if (airborne) { RunAirTask(); return; }
            if (!OnMesh && schedule != Schedule.Jump && now >= nextBind) { nextBind = now + .5f; BindAgent(); }
            ScentManager.GetScentFromPosition(transform.position, 8f, out var sound);
            if (sound != null && sound.ScentKind is ScentManager.Scents.SmellDanger or ScentManager.Scents.Explosion && now >= nextDanger)
            {
                nextDanger = now + 1f;
                if (FindCover(sound.transform.position, true)) return;
                if (CheckJump(false, true)) return;
            }
            if (moving)
            {
                if (OnMesh && agent.isOnOffMeshLink)
                {
                    if (PlanJump(agent.currentOffMeshLinkData.endPos)) { Begin(Schedule.Jump, "jump", true); return; }
                    StopMoving();
                    badJump = true;
                }
                if (OnMesh && (agent.pathPending || agent.hasPath && agent.remainingDistance > agent.stoppingDistance + .1f) && now < moveDeadline) return;
                bool wasCover = schedule == Schedule.Cover;
                StopMoving();
                if (wasCover) { badJump = false; Begin(Schedule.Hide, "idle1", false, 2f); return; }
            }
            if (now < until) return;
            if (schedule == Schedule.Land)
            {
                badJump = false;
                if (FindCover(lastSeen, false)) return;
            }
            if (schedule == Schedule.Exposed && exposedShot)
            {
                exposedShot = false;
                if (FindCover(lastSeen, CurrentHealth <= 30f)) return;
                if (CheckJump(false, true)) return;
            }
            if (hurt) { frustration += heavyDamage ? 2 : 1; hurt = heavyDamage = false; }
            if (!Hostile(enemy))
            {
                enemy = null;
                if (sound != null && sound.ScentKind == ScentManager.Scents.Gunfire && now >= nextPath)
                {
                    nextPath = now + 2f;
                    if (Move(Schedule.Hunt, sound.transform.position, true)) return;
                }
                if (schedule != Schedule.Idle) Begin(Schedule.Idle, "idle1");
                return;
            }
            float range = Vector3.Distance(transform.position, lastSeen);
            bool visible = CanSee(enemy);
            bool highTarget = lastSeen.y - .75f > transform.position.y + .7f;
            bool unreachable = !CompletePath(lastSeen);
            if (CheckJump(unreachable || highTarget, range <= JumpRange || badJump || unreachable)) return;
            if (unreachable && now >= nextPath)
            {
                nextPath = now + .5f;
                if (ApproachPlatform()) return;
            }
            if (visible && CheckGrenade(range)) return;
            if (visible && range > 64f * Unit && range <= FireRange && ClearShot(GunPosition, enemy))
            {
                bool exposed = Vector3.Dot(enemy.forward, Flat(transform.position - enemy.position).normalized) > .5f;
                if (exposed) frustration++;
                else frustration = 0;
                exposedShot = exposed;
                Begin(exposed ? Schedule.Exposed : Schedule.Shoot, "shoot", true);
                return;
            }
            if (now >= nextPath)
            {
                nextPath = now + .35f;
                if (Move(Schedule.Hunt, lastSeen - Vector3.up * .75f, true)) return;
                if (CheckJump(true, true)) return;
            }
            Begin(Schedule.Fail, "idle1", false, 2f);
        }

        private bool CompletePath(Vector3 goal) => OnMesh && NavMesh.SamplePosition(goal, out var sample, 1f, Filter) &&
            agent.CalculatePath(sample.position, path) && path.status == NavMeshPathStatus.PathComplete;

        private bool ApproachPlatform()
        {
            Vector3 goal = default;
            float distance = Flat(transform.position - lastSeen).sqrMagnitude;
            bool found = false;
            for (int i = 0; i < 24; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * 2f;
                Vector3 candidate = new Vector3(lastSeen.x + offset.x, transform.position.y, lastSeen.z + offset.z);
                if (!NavMesh.SamplePosition(candidate, out var sample, 1f, Filter) || !CompletePath(sample.position)) continue;
                float separation = Flat(sample.position - lastSeen).sqrMagnitude;
                if (separation + .25f >= distance) continue;
                distance = separation;
                goal = sample.position;
                found = true;
            }
            return found && Move(Schedule.Hunt, goal, true);
        }

        private bool Move(Schedule next, Vector3 goal, bool run)
        {
            if (!CompletePath(goal) || !agent.SetPath(path)) return false;
            agent.speed = run ? RunSpeed : WalkSpeed;
            agent.stoppingDistance = .18f;
            agent.isStopped = false;
            schedule = next;
            moving = true;
            moveDeadline = Time.time + Mathf.Max(3f, Vector3.Distance(transform.position, goal) / agent.speed * 2f);
            until = 0f;
            Play(run ? "run" : "walk");
            return true;
        }

        private bool FindCover(Vector3 danger, bool far)
        {
            Vector3 away = Flat(transform.position - danger).normalized;
            for (int i = 0; i < 16; i++)
            {
                float side = (i % 2 == 0 ? 1f : -1f) * (25f + i * 10f);
                Vector3 candidate = transform.position + Quaternion.Euler(0f, side, 0f) * away * (far ? 10f : 4f);
                if (!NavMesh.SamplePosition(candidate, out var point, 1f, Filter)) continue;
                if (!Trace(point.position + Vector3.up * 1.2f, danger, out var hit) || AGrunt.HitTarget(hit.collider) != null) continue;
                if (Move(Schedule.Cover, point.position, true)) return true;
            }
            return false;
        }

        private void StopMoving()
        {
            moving = false;
            if (!OnMesh) return;
            agent.isStopped = true;
            if (agent.isOnOffMeshLink)
            {
                agent.enabled = false;
                return;
            }
            agent.ResetPath();
            agent.nextPosition = transform.position;
        }

        private void Begin(Schedule next, string clip, bool timed = false, float wait = 0f)
        {
            schedule = next;
            HandleStateChange();
            until = Time.time + (timed && lengths.TryGetValue(clip, out float length) ? length : wait);
            Play(clip, true);
        }

        protected override void HandleStateChange() { StopMoving(); pendingShot = pendingGrenade = pendingJump = false; firedEventMask = 0; }
        private void Play(string clip, bool restart = false)
        {
            if (animator == null || animator.runtimeAnimatorController == null || !restart && sequence == clip) return;
            if (!animator.HasState(0, Animator.StringToHash("Base Layer." + clip))) return;
            sequence = clip;
            firedEventMask = 0;
            animator.CrossFadeInFixedTime("Base Layer." + clip, .06f, 0, 0f);
        }

        protected override void Update()
        {
            base.Update();
            if (!IsDead && isBeingMindControlled && animator != null)
            {
                if (hasAimPitch)
                    animator.SetFloat(AimPitch, Mathf.Asin(Mathf.Clamp(PossessionAimDirection.y, -1f, 1f)) * Mathf.Rad2Deg);
                if (airborne) RunAirTask();
                else if (sequence != "idle1" && sequence != null && !PossessedMovementLocked && Time.time > lastShot + .45f)
                {
                    // back to whatever the legs are doing, the driver only restarts clips when the gait changes.
                    float pace = PossessedMotion.magnitude;
                    Play(pace > WalkSpeed + .3f ? "run" : pace > .15f ? "walk" : "idle1", true);
                    sequence = "idle1";
                }
                return;
            }
            if (IsDead || !canThink || animator == null) return;
            if (hasAimPitch && Hostile(enemy))
            {
                Vector3 aim = AGrunt.AimPoint(enemy) - GunPosition;
                animator.SetFloat(AimPitch, Mathf.Atan2(aim.y, Flat(aim).magnitude) * Mathf.Rad2Deg);
            }
            Vector3 facing = Vector3.zero;
            if (moving && OnMesh)
            {
                facing = Flat(agent.desiredVelocity);
                if (facing.sqrMagnitude < .01f && agent.hasPath) facing = Flat(agent.steeringTarget - agent.nextPosition);
                if (agent.velocity.sqrMagnitude > .02f) Play(agent.speed > WalkSpeed ? "run" : "walk");
            }
            else if (Hostile(enemy)) facing = Flat(AGrunt.AimPoint(enemy) - transform.position);
            if (facing.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), 360f * Time.deltaTime);
        }

        public override void FixedUpdate()
        {
            if (IsDead || !canThink && !isBeingMindControlled) return;
            if (!airborne && !TryGetSupport(transform.position, out _))
            {
                BeginAirborne(OnMesh ? agent.velocity : Vector3.zero);
                Play("fly_down", true);
            }
            if (airborne) IntegrateJump();
        }

        private void LateUpdate()
        {
            if (IsDead || !canThink && !isBeingMindControlled) return;
            if (!airborne && animator != null)
            {
                float target = 0f;
                if (Trace(transform.position + Vector3.up * .25f, transform.position - Vector3.up * .25f, out var floor) && floor.normal.y > .55f)
                    target = Mathf.Clamp(floor.point.y - transform.position.y, -.15f, .12f);
                floorOffset = Mathf.SmoothDamp(floorOffset, target, ref floorVelocity, .055f);
                animator.transform.localPosition = modelOrigin + animator.transform.parent.InverseTransformVector(Vector3.up * floorOffset);
            }
            if (pendingJump) { pendingJump = false; LaunchJump(); }
            if (pendingGrenade) { pendingGrenade = false; TossGrenade(); }
            if (pendingShot) { pendingShot = false; Shoot(); }
        }

        internal void HandleAnimationEvent(AnimationEvent evt)
        {
            if (!canThink && !isBeingMindControlled || IsDead || evt.isFiredByAnimator && evt.animatorClipInfo.weight < .45f) return;
            int id = evt.intParameter;
            if (id is 4 or 5) { if ((moving || isBeingMindControlled) && OnMesh && agent.velocity.sqrMagnitude > .02f) Footstep(); return; }
            int mask = 1 << Mathf.Clamp(Mathf.RoundToInt(evt.time * 24f), 0, 30);
            if ((firedEventMask & mask) != 0) return;
            firedEventMask |= mask;
            if (id == 1 && !isBeingMindControlled && schedule is Schedule.Shoot or Schedule.Exposed or Schedule.Air) pendingShot = true;
            if (id == 2 && schedule == Schedule.Grenade) pendingGrenade = true;
            if (id == 3 && schedule == Schedule.Jump) pendingJump = true;
        }

        public override string GetCurrentState() => schedule.ToString();
        public override void HandleForceChangeState(string state)
        {
            if (IsDead) return;
            switch (state.ToLowerInvariant())
            {
                case "jump": CheckJump(false, true); break;
                case "idle": enemy = null; Begin(Schedule.Idle, "idle1"); break;
                case "hunt": enemy = Look(); if (enemy != null) Move(Schedule.Hunt, enemy.position, true); break;
            }
        }

        private const string AudioRoot = "assets/bundledassets/gphys/audio/hassasin/";
        private AudioSource weaponAudio, bodyAudio;
        private AudioClip[] gunSounds, footsteps;
        private Material flashMaterial, brassMaterial;
        private float lastShot = -10f, deviation = .1f, nextGrenade, nextDanger;
        private Vector3 tossVelocity;

        private void InitializeEffects()
        {
            weaponAudio = gameObject.AddEmitter();
            bodyAudio = GetComponent<AudioSource>();
            if (bodyAudio == null) bodyAudio = gameObject.AddComponent<AudioSource>();
            foreach (var source in new[] { weaponAudio, bodyAudio })
            {
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.minDistance = 1.5f;
                source.maxDistance = 35f;
            }
            gunSounds = new[] { "pl_gun1", "pl_gun2" }.Select(name => Plugin.Instance.LoadAsset<AudioClip>(AudioRoot + name + ".wav")).ToArray();
            footsteps = Enumerable.Range(1, 4).Select(i => Plugin.Instance.LoadAsset<AudioClip>("assets/bundledassets/gphys/audio/player/pl_step" + i + ".wav")).Where(clip => clip != null).ToArray();
            flashMaterial = Plugin.Instance.LoadAsset<Material>("assets/bundledassets/gphys/models/turrets/effects/muzzleflash.mat");
            brassMaterial = Plugin.Instance.LoadAsset<Material>("assets/bundledassets/gphys/models/hassasin/brass.mat");
        }

        private void Footstep()
        {
            if (footsteps.Length > 0) bodyAudio.PlayOneShot(footsteps[Random.Range(0, footsteps.Length)], .5f);
        }

        private void Shoot()
        {
            if (!Hostile(enemy) || !ClearShot(GunPosition, enemy)) return;
            ShootAlong((AGrunt.AimPoint(enemy) - GunPosition).normalized);
        }

        protected internal override float PossessedAttackInterval => .2f;

        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? RunSpeed : WalkSpeed;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || PossessedBusy) return false;
            if (!airborne && Flat(PossessedMotion).sqrMagnitude < .04f) Play("shoot", true);
            ShootAlong((PossessionAimPoint(aim, 60f) - GunPosition).normalized);
            return true;
        }

        private bool PossessedBusy => Time.time < until && schedule is Schedule.Grenade or Schedule.Jump;
        private Vector3 PossessedMotion => OnMesh ? agent.velocity : Vector3.zero;
        protected internal override bool PossessedMovementLocked =>
            airborne || Time.time < until && schedule is Schedule.Grenade or Schedule.Jump or Schedule.Land;
        protected internal override bool PossessedMoveExternally => airborne;

        protected internal override void OnPossessed()
        {
            base.OnPossessed();
            enemy = null;
            if (!airborne) Begin(Schedule.Idle, "idle1");
        }

        protected internal override void OnPossessionEnded()
        {
            if (!airborne) Begin(Schedule.Idle, "idle1");
            base.OnPossessionEnded();
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (airborne || PossessedBusy) return true;
            if (Time.time < nextGrenade || Plugin.Instance.GrenadePrefab == null) return false;
            Vector3 delta = Vector3.ClampMagnitude(PossessionAimPoint(aim, 512f * Unit) - GunPosition, 512f * Unit);
            float duration = Mathf.Clamp(delta.magnitude / 9f, .45f, 1f);
            tossVelocity = (delta - Physics.gravity * (.5f * duration * duration)) / duration;
            Begin(Schedule.Grenade, "grenadethrow", true);
            return true;
        }

        protected internal override bool TryPossessedJump(Vector3 direction)
        {
            if (airborne || PossessedBusy || !OnMesh || Time.time < nextJump) return false;
            for (float reach = JumpDistance * .95f; reach > .8f; reach *= .75f)
            {
                if (!NavMesh.SamplePosition(transform.position + Flat(direction).normalized * reach, out var point, .65f, Filter) ||
                    !PlanJump(point.position)) continue;
                Begin(Schedule.Jump, "jump", true);
                return true;
            }
            return false;
        }

        private void ShootAlong(Vector3 direction)
        {
            var shooting = ShootLibrary.Instance;
            var config = shooting?.GetBulletConfig(BulletType.Defense);
            if (config == null) return;
            deviation = Time.time - lastShot > 2f ? .1f : Mathf.Max(.02f, deviation - .01f);
            lastShot = Time.time;
            Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
            Vector3 up = Vector3.Cross(direction, right);
            Vector2 spread = Random.insideUnitCircle * deviation;
            var ignored = new List<Transform> { transform };
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                if (npc != null && npc != this && !isBeingMindControlled && !Hostile(npc.transform)) ignored.Add(npc.transform);
            shooting.FireShot(BulletType.Defense, GunPosition, GunPosition + direction + right * spread.x + up * spread.y, transform,
                (hit, damage, _) => RetroPlayerTargets.DamageRemote(hit, damage, "Black Ops Assassin", this, GTHealth.DamageType.Bullet),
                5f / config.damage, ignored);
            var sound = gunSounds[Random.Range(0, gunSounds.Length)];
            if (sound != null) weaponAudio.PlayOneShot(sound, Random.Range(.6f, .8f));
            var flash = Controller.CreateSprite("Assassin muzzle flash", flashMaterial, GunPosition + direction * .015f, .18f);
            if (flash != null) Destroy(flash.gameObject, .04f);
            EjectBrass();
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, GunPosition, 1f, .25f, true);
        }

        private void EjectBrass()
        {
            if (brassMaterial == null) return;
            var shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shell.name = "Assassin shell";
            shell.layer = 2;
            shell.transform.SetPositionAndRotation(GunPosition, Random.rotation);
            shell.transform.localScale = new Vector3(.012f, .018f, .012f);
            shell.GetComponent<Renderer>().sharedMaterial = brassMaterial;
            var body = shell.AddComponent<Rigidbody>();
            body.mass = .002f;
            body.linearVelocity = transform.right * Random.Range(1f, 2.3f) + Vector3.up * Random.Range(1.9f, 5f) + transform.forward * Random.Range(-1f, 1f);
            body.angularVelocity = Random.insideUnitSphere * 20f;
            foreach (var collider in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(shell.GetComponent<Collider>(), collider);
            Destroy(shell, 2f);
        }

        private bool CheckGrenade(float range)
        {
            if (frustration <= 2 || Time.time < nextGrenade || range > 512f * Unit || Plugin.Instance.GrenadePrefab == null) return false;
            nextGrenade = Time.time + .5f;
            Vector3 target = AGrunt.AimPoint(enemy);
            if (!Trace(target + Vector3.up * .15f, target - Vector3.up * 1.1f, out var floor, enemy) || floor.normal.y < .55f || AGrunt.HitTarget(floor.collider) != null) return false;
            target = floor.point + Vector3.up * .08f;
            float duration = Mathf.Max(.45f, Vector3.Distance(GunPosition, target) / Mathf.Max(1f, range));
            Vector3 velocity = (target - GunPosition - Physics.gravity * (.5f * duration * duration)) / duration;
            Vector3 previous = GunPosition;
            for (int i = 1; i <= 16; i++)
            {
                float time = duration * i / 16f;
                Vector3 point = GunPosition + velocity * time + Physics.gravity * (.5f * time * time);
                if (Trace(previous, point, out var hit) && AGrunt.HitTarget(hit.collider) != enemy && !(i == 16 && hit.normal.y > .55f)) return false;
                previous = point;
            }
            tossVelocity = velocity;
            Begin(Schedule.Grenade, "grenadethrow", true);
            return true;
        }

        private void TossGrenade()
        {
            if (Plugin.Instance.GrenadePrefab == null) return;
            var grenade = Instantiate(Plugin.Instance.GrenadePrefab, GunPosition, Quaternion.identity);
            HL2Grenade.Apply(grenade);
            var explosive = grenade.GetComponent<ExplosiveObject>() ?? grenade.AddComponent<ExplosiveObject>();
            explosive.effect = grenade.GetComponentInChildren<ParticleSystem>();
            explosive.source = grenade.GetComponentInChildren<AudioSource>();
            explosive.destructOnTouch = false;
            explosive.explosionDelay = 2f;
            var defaults = ExplosionLibrary.Instance.GetExplosionData("Default");
            if (defaults != null)
                explosive.explosionData = new ExplosionLibrary.ExplosionData
                {
                    ParticlePrefab = defaults.ParticlePrefab,
                    BoomSFX = HL2Grenade.ExplosionClips.Length > 0 ? HL2Grenade.ExplosionClips : defaults.BoomSFX,
                    ExplosionForce = defaults.ExplosionForce, ExplosionRadius = 4.5f, DamageAmount = 100f, IsLethal = false
                };
            if (grenade.TryGetComponent<Rigidbody>(out var body))
            {
                body.linearVelocity = tossVelocity;
                foreach (var collider in grenade.GetComponentsInChildren<Collider>())
                    foreach (var own in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(collider, own);
            }
            grenade.SetActive(true);
            nextGrenade = Time.time + 6f;
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.SmellDanger,
                grenade.transform.position, 3f, 2f, true);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0f || CurrentHealth <= 0f) return;
            hurt = true;
            heavyDamage |= damage >= 20f;
            if (enemy == null) enemy = Look();
        }

        public override Color GetBloodColor() => Color.red;

        private void MatchRagdoll(GameObject ragdoll)
        {
            spawnedRagdoll = true;
            if (animator != null && ragdoll.transform.Find(animator.transform.name) is Transform model)
                AnimatedRagdollHandoff.CopyPose(animator.transform, model);
            Physics.SyncTransforms();

            foreach (var joint in ragdoll.GetComponentsInChildren<CharacterJoint>())
            {
                if (joint.connectedBody == null) continue;
                Vector3 anchor = joint.transform.TransformPoint(joint.anchor);
                joint.connectedAnchor = joint.connectedBody.transform.InverseTransformPoint(anchor);
            }

            var colliders = ragdoll.GetComponentsInChildren<Collider>();
            var liveColliders = GetComponentsInChildren<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                for (int j = i + 1; j < colliders.Length; j++)
                    Physics.IgnoreCollision(colliders[i], colliders[j]);
                foreach (var liveCollider in liveColliders)
                    Physics.IgnoreCollision(colliders[i], liveCollider);
            }

            Vector3 momentum = airborne ? jumpVelocity : OnMesh ? agent.velocity : Vector3.zero;
            foreach (var body in ragdoll.GetComponentsInChildren<Rigidbody>())
            {
                body.linearVelocity += momentum;
                body.WakeUp();
            }
        }

        protected override void OnDie()
        {
            bool wasMoving = moving;
            StopMoving();
            if (agent != null) agent.enabled = false;
            schedule = Schedule.Dead;
            pendingShot = pendingGrenade = pendingJump = false;
            if (spawnedRagdoll)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            Play(wasMoving ? "death_during_run" : Random.value < .5f ? "die_simple" : "die_backwards", true);
            if (airborne && TryGetComponent<Rigidbody>(out var body))
            {
                body.isKinematic = false;
                body.useGravity = true;
                body.linearVelocity = jumpVelocity;
            }
            airborne = false;
            Destroy(gameObject, 8f);
        }

        private const float JumpHeight = 160f * Unit, JumpDistance = 150f * Unit;
        private Vector3 jumpVelocity, jumpLanding;
        private float nextJump;
        private const float GroundTolerance = .18f;
        private float HullRadius => agent != null ? agent.radius : .22f;
        private float HullHeight => agent != null ? agent.height : 1.4f;

        private bool CheckJump(bool towardsEnemy, bool requested)
        {
            if (!requested || airborne || schedule == Schedule.Jump || !OnMesh || Time.time < nextJump) return false;
            Vector3 best = default, velocity = default;
            float score = float.NegativeInfinity;
            void Consider(Vector3 candidate)
            {
                if (!NavMesh.SamplePosition(candidate, out var point, .65f, Filter) || !PlanJump(point.position)) return;
                float separation = Flat(point.position - lastSeen).magnitude;
                float candidateScore = (towardsEnemy ? -separation : separation) + (point.position.y - transform.position.y) * .2f;
                if (candidateScore <= score) return;
                score = candidateScore;
                best = point.position;
                velocity = jumpVelocity;
            }
            if (towardsEnemy && enemy != null)
            {
                Vector3 retreat = Flat(transform.position - enemy.position).normalized;
                Consider(enemy.position + retreat * .9f);
                var triangles = NavMesh.CalculateTriangulation();
                for (int i = 0; i < triangles.indices.Length; i += 3)
                {
                    Vector3 center = (triangles.vertices[triangles.indices[i]] + triangles.vertices[triangles.indices[i + 1]] + triangles.vertices[triangles.indices[i + 2]]) / 3f;
                    if (Flat(center - transform.position).sqrMagnitude < JumpDistance * JumpDistance) Consider(center);
                }
            }
            for (int i = 0; i < 24; i++)
            {
                Vector2 direction = Random.insideUnitCircle.normalized * Random.Range(1f, JumpDistance);
                Consider(transform.position + new Vector3(direction.x, Random.Range(-1f, JumpHeight - .5f), direction.y));
            }
            if (float.IsNegativeInfinity(score)) { nextJump = Time.time + .5f; return false; }
            jumpLanding = best;
            jumpVelocity = velocity;
            Begin(Schedule.Jump, "jump", true);
            return true;
        }

        private bool PlanJump(Vector3 landing)
        {
            if (!TryGetSupport(landing, out var floor)) return false;
            landing.y = floor.point.y;
            Vector3 start = transform.position;
            Vector3 difference = landing - start;
            if (Flat(difference).sqrMagnitude < .5f || Flat(difference).magnitude > JumpDistance ||
                difference.y > JumpHeight - .5f || difference.y < -5f || !LandingClear(landing)) return false;
            float gravity = Mathf.Max(.1f, -Physics.gravity.y);
            float apex = Mathf.Max(start.y + JumpHeight, landing.y + .5f);
            float upward = Mathf.Sqrt(2f * gravity * (apex - start.y));
            float duration = upward / gravity + Mathf.Sqrt(2f * (apex - landing.y) / gravity);
            Vector3 velocity = Flat(difference) / duration + Vector3.up * upward;
            Vector3 previous = start;
            for (int i = 1; i <= 24; i++)
            {
                float time = duration * i / 24f;
                Vector3 point = start + velocity * time + Physics.gravity * (.5f * time * time);
                if (HullCast(previous, point, out var hit) && !(i == 24 && hit.normal.y > .55f)) return false;
                previous = point;
            }
            jumpVelocity = velocity;
            jumpLanding = landing;
            return true;
        }

        private bool TryGetSupport(Vector3 feet, out RaycastHit floor)
        {
            return Trace(feet + Vector3.up * GroundTolerance, feet - Vector3.up * GroundTolerance, out floor) &&
                floor.normal.y > .55f && AGrunt.HitTarget(floor.collider) == null;
        }

        private bool LandingClear(Vector3 point)
        {
            float radius = HullRadius;
            int count = Physics.OverlapCapsuleNonAlloc(point + Vector3.up * (radius + .06f),
                point + Vector3.up * (HullHeight - radius), radius, overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (overlaps[i] != null && !overlaps[i].transform.IsChildOf(transform)) return false;
            return true;
        }

        private bool HullCast(Vector3 from, Vector3 to, out RaycastHit nearest, bool ignoreActors = false)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            nearest = default;
            if (distance < .0001f) return false;
            int count = Physics.CapsuleCastNonAlloc(from + Vector3.up * (HullRadius + .025f),
                from + Vector3.up * (HullHeight - HullRadius), HullRadius, delta / distance, hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit[] results = hits;
            if (count == hits.Length)
            {
                results = Physics.CapsuleCastAll(from + Vector3.up * (HullRadius + .025f),
                    from + Vector3.up * (HullHeight - HullRadius), HullRadius, delta / distance, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = results.Length;
            }
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = results[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || hit.distance >= closest ||
                    ignoreActors && AGrunt.HitTarget(hit.collider) != null) continue;
                nearest = hit;
                closest = hit.distance;
            }
            return nearest.collider != null;
        }

        private void LaunchJump()
        {
            if (airborne) return;
            if (!PlanJump(jumpLanding)) { badJump = true; Begin(Schedule.Fail, "idle1", false, 1f); return; }
            nextJump = Time.time + 3f;
            BeginAirborne(jumpVelocity);
        }

        private void BeginAirborne(Vector3 velocity)
        {
            StopMoving();
            airborne = true;
            jumpVelocity = velocity;
            schedule = Schedule.Air;
            pendingShot = pendingGrenade = pendingJump = false;
            if (agent != null) agent.enabled = false;
            if (animator != null) animator.transform.localPosition = modelOrigin;
        }

        private void RunAirTask()
        {
            if (animator == null || animator.IsInTransition(0)) return;
            if (animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f) return;
            Play(jumpVelocity.y > 0f ? "fly_up" : Hostile(enemy) && CanSee(enemy) ? "fly_attack" : "fly_down", true);
        }

        private void IntegrateJump()
        {
            float dt = Time.fixedDeltaTime;
            Vector3 step = jumpVelocity * dt + Physics.gravity * (.5f * dt * dt);
            jumpVelocity += Physics.gravity * dt;
            if (HullCast(transform.position, transform.position + step, out var hit, ignoreActors: true))
            {
                transform.position += step.normalized * Mathf.Max(0f, hit.distance - .01f);
                if (hit.normal.y > .55f && step.y <= 0f && TryGetSupport(transform.position, out var support))
                {
                    Land(support.point.y);
                    return;
                }
                jumpVelocity = Vector3.ProjectOnPlane(jumpVelocity, hit.normal);
                badJump = true;
            }
            else
            {
                transform.position += step;
                if (step.y <= 0f && TryGetSupport(transform.position, out var support) &&
                    transform.position.y - support.point.y <= .04f)
                    Land(support.point.y);
            }
        }

        private void Land(float floorHeight)
        {
            var feet = transform.position;
            feet.y = floorHeight;
            transform.position = feet;
            airborne = false;
            jumpVelocity = Vector3.zero;
            badJump = true;
            BindAgent();
            Begin(Schedule.Land, "landfromjump", true);
            Footstep();
        }
    }

    internal sealed class HassasinAnimationEvents : MonoBehaviour
    {
        internal Hassasin Owner;
        public void HassasinEvent(AnimationEvent evt) => Owner?.HandleAnimationEvent(evt);
    }
}
