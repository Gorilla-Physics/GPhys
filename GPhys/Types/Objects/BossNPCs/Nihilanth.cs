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
using System.Linq;
using GPhys.Abstracts;
using UnityEngine;
using DamageType = GPhys.Types.GTHealth.DamageType;
using GorillaLocomotion;
using GPhys.PhysNetwork;
using POpusCodec.Enums;
using System.Collections;
using Unity.Mathematics;
using static Photon.Pun.UtilityScripts.PunTeams;
using static UnityEngine.GraphicsBuffer;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.BossNPCs
{
    public sealed class Nihilanth : GNPC
    {
        private const int SphereCapacity = 20;
        private const int CrystalCount = 3;
        private const float CrystalRadius = 120f;
        private const float FloorClearance = .35f;
        private const float CeilingClearance = .45f;
        private const float SearchDistance = 250f;
        private const float TeleportHeight = 6f;
        private const float TeleportClearanceRadius = .65f;
        private const float TeleportClearanceHeight = 2.2f;
        private const float TeleportCooldown = 10f;
        private const float TeleportFailureCooldown = 30f;
        private const float TeleportChance = .25f;
        private const int TeleportSearchAttempts = 8;
        private const int TeleportNormalAttackCooldown = 2;
        private const int TeleportFailureNormalAttackCooldown = 3;
        private enum State { Startup, Hunt, Recharge, Attack, Teleport, Dying, Dead }

        private readonly List<NihilanthRecharger> crystals = new List<NihilanthRecharger>();
        private readonly RaycastHit[] worldHits = new RaycastHit[32];
        private Animator animator;
        private Rigidbody body;
        private BoxCollider headCollider;
        private Bounds flightEnvelope;
        private Transform enemy, head;
        private NihilanthRecharger recharger;
        private State state;
        private string sequence;
        private Vector3 spawn;
        private Vector3 headOffset;
        private float lower, upper, requestedHeight, verticalSpeed, nextFlightScan;
        private float lastSeen = float.NegativeInfinity, nextHeal, nextPain, nextAttack, stateUntil;
        private float nextDeathEffect, nextTeleportAllowed;
        private bool exposed, finishingDeath, hasTeleportDestination;
        private Vector3 teleportDestination;
        private int normalAttacksBeforeTeleport;
        private int reinforcements;
        private readonly List<GNPC> friends = new List<GNPC>();

        public override string NpcClass => "Xen-AlienForces";
        public float MinimumFlightHeight => lower;
        public float MaximumFlightHeight => upper;
        public bool CoreExposed => exposed;
        public event Action<NihilanthRecharger> Recharging;
        public event Action<Transform> Teleported;
        public event Action Defeated;
        public override string GetCurrentState() => state.ToString();
        public override Vector3 EyePosition() =>
            head != null ? head.position + transform.TransformVector(headOffset) : WorldSpaceCenter();

        protected override void InitializeGNPC()
        {
            maxHealth = 800f;
            deathCreatesRagdoll = false;
            isMachineryOrPowerful = true;
            body = GetComponent<Rigidbody>();
            headCollider = GetComponent<BoxCollider>();
            animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.gameObject.AddComponent<NihilanthAnimationEvents>().Owner = this;
            }
            head = FindAnchor("NihilanthCore", "Bip01 Head");
            headOffset = headCollider.center - transform.InverseTransformPoint(head.position);
            var renderers = GetComponentsInChildren<SkinnedMeshRenderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            flightEnvelope = new Bounds(bounds.center - transform.position, bounds.size);
            AlignHeadCollider();
            base.InitializeGNPC();
            body.isKinematic = true;
            body.useGravity = false;
            spawn = body.position;
            SurveyFlightBounds();
            body.position = new Vector3(spawn.x, Mathf.Clamp(spawn.y, lower, upper), spawn.z);
            requestedHeight = Mathf.Clamp(body.position.y + 4f, lower, upper);
            InitializeEffects();
            PlaceRechargers();
            for (int i = 0; i < SphereCapacity; i++)
                EmitSphere(null);
            ChangeState(State.Startup, "float", .1f);
        }

        private Transform FindAnchor(string marker, string bone)
        {
            var transforms = GetComponentsInChildren<Transform>(true);
            return transforms.FirstOrDefault(t => t.name == marker) ??
                transforms.FirstOrDefault(t => t.name == bone) ?? transform;
        }

        private bool IsEnemy(Transform target) =>
            target != transform && AGrunt.IsAlive(target) &&
            (!target.TryGetComponent<GNPC>(out var npc) ||
                (!(npc is NihilanthRecharger) && Controller.IsHostile(target)));

        public override bool CanSee(Transform target) =>
            IsEnemy(target) && (!Controller.TryTrace(EyePosition(), AGrunt.AimPoint(target), transform, out var hit)
                || AGrunt.HitTarget(hit.collider) == target);

        public override Transform Look()
        {
            Transform best = null;
            float distance = 90f * 90f;
            void Consider(Transform candidate)
            {
                if (candidate == null) return;
                float local = (candidate.position - transform.position).sqrMagnitude;
                if (local >= distance || !CanSee(candidate)) return;
                best = candidate;
                distance = local;
            }
            Consider(GlobalGorillaTransform);
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc != null) Consider(npc.transform);
            if (GlobalPlayerManager.Instance != null)
                foreach (var rig in GlobalPlayerManager.Instance.ActiveRigs)
                    if (rig != null && !rig.isLocal && rig.headMesh != null) Consider(rig.headMesh.transform);
            return best;
        }

        protected override void Think()
        {
            float now = Time.time;
            if (state == State.Startup && now < stateUntil) return;
            if (currentHealth < maxHealth && now >= nextHeal && AbsorbSphere())
            {
                Heal(maxHealth / SphereCapacity);
                nextHeal = now + .38f;
            }

            if (CanSee(enemy))
                lastSeen = now;
            else if (!IsEnemy(enemy) || now - lastSeen > 15f)
            {
                enemy = Look();
                if (enemy != null) lastSeen = now;
            }

            if (state == State.Recharge && (recharger == null || recharger.IsDead))
            {
                recharger = null;
                ChangeState(State.Hunt, HoverSequence, 0f);
            }
            if (now < stateUntil) return;
            if (state == State.Recharge && recharger != null)
            {
                recharger.Spent = true;
                recharger = null;
            }

            if (!exposed && !crystals.Any(c => c != null && !c.IsDead && !c.Spent))
                ExposeCore();
            if (!exposed && (currentHealth < maxHealth * .5f || OrbitingSpheres < SphereCapacity / 2))
            {
                recharger = crystals.Where(c => c != null && !c.IsDead && !c.Spent)
                    .OrderBy(c => (c.transform.position - transform.position).sqrMagnitude).FirstOrDefault();
                if (recharger != null)
                {
                    requestedHeight = recharger.transform.position.y - HullBottom + 5f;
                    if (Mathf.Abs(body.position.y - Mathf.Clamp(requestedHeight, lower, upper)) > 1.3f)
                    {
                        ChangeState(State.Hunt, HoverSequence, 0f);
                        return;
                    }
                    ChangeState(State.Recharge, "recharge", SequenceTime(6.25f));
                    Recharging?.Invoke(recharger);
                    return;
                }
            }

            if (enemy != null)
            {
                requestedHeight = AGrunt.AimPoint(enemy).y - HullBottom + 6f;
                if (now - lastSeen > 1f)
                    requestedHeight = Mathf.Min(upper, requestedHeight + (now - lastSeen) * 1.5f);
                Vector3 facing = Vector3.ProjectOnPlane(enemy.position - transform.position, Vector3.up).normalized;
                if (now >= nextAttack && now - lastSeen < 5f &&
                    (facing == Vector3.zero || Vector3.Dot(transform.forward, facing) > .15f))
                {
                    if (CanTeleport(now) && UnityEngine.Random.value < TeleportChance && TryBeginTeleportAttack(now))
                        return;
                    BeginAttack(false);
                    return;
                }
            }
            ChangeState(State.Hunt, HoverSequence, 0f);
        }

        private string HoverSequence => exposed ? "float_open" :
            verticalSpeed > 1.2f ? "walk_u" : verticalSpeed < -1.2f ? "walk_d" : "float";

        private void ChangeState(State next, string clip, float duration)
        {
            bool restart = next != state || duration > 0f;
            state = next;
            stateUntil = Time.time + duration;
            Play(clip, restart);
        }

        protected override void HandleStateChange() { }

        private void BeginAttack(bool teleport)
        {
            if (teleport)
            {
                nextTeleportAllowed = Time.time + TeleportCooldown;
                normalAttacksBeforeTeleport = TeleportNormalAttackCooldown;
            }
            else
            {
                hasTeleportDestination = false;
                normalAttacksBeforeTeleport = Mathf.Max(0, normalAttacksBeforeTeleport - 1);
            }
            string clip = exposed ? "attack1_open" : teleport ? "attack2" : "attack1";
            float duration = SequenceTime(6.25f);
            ChangeState(teleport ? State.Teleport : State.Attack, clip, duration);
            nextAttack = stateUntil + .45f;
        }

        private bool CanTeleport(float now) =>
            !exposed && now >= nextTeleportAllowed && normalAttacksBeforeTeleport == 0;

        private bool TryBeginTeleportAttack(float now)
        {
            if (!TryFindTeleportDestination(out teleportDestination))
            {
                nextTeleportAllowed = now + TeleportFailureCooldown;
                normalAttacksBeforeTeleport = TeleportFailureNormalAttackCooldown;
                hasTeleportDestination = false;
                return false;
            }
            hasTeleportDestination = true;
            BeginAttack(true);
            return true;
        }

        private bool TryFindTeleportDestination(out Vector3 destination)
        {
            for (int attempt = 0; attempt < TeleportSearchAttempts; attempt++)
            {
                var node = PathFinder.GetRandomGroundNode();
                if (node == null) continue;
                Vector3 candidate = node.Position + Vector3.up * TeleportHeight;
                Vector3 capsuleBottom = candidate + Vector3.up * TeleportClearanceRadius;
                Vector3 capsuleTop = candidate + Vector3.up * (TeleportClearanceHeight - TeleportClearanceRadius);
                if (!Physics.CheckCapsule(capsuleBottom, capsuleTop, TeleportClearanceRadius,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    destination = candidate;
                    return true;
                }
            }
            destination = default;
            return false;
        }

        private float SequenceTime(float stockDuration) =>
            stockDuration / (2f - Mathf.Clamp01(GetHealthPercentage()));

        private void Play(string clip, bool restart)
        {
            if (animator == null || (sequence == clip && !restart)) return;
            int hash = Animator.StringToHash(clip);
            if (!animator.HasState(0, hash)) return;
            sequence = clip;
            animator.speed = isDead ? 1f : 2f - Mathf.Clamp01(GetHealthPercentage());
            animator.Play(hash, 0, 0f);
        }

        public override void HandleForceChangeState(string name)
        {
            if (isDead || string.IsNullOrEmpty(name)) return;
            switch (name.ToLowerInvariant())
            {
                case "attack":
                case "zap":
                    if (!IsEnemy(enemy)) enemy = Look();
                    if (enemy != null) BeginAttack(false);
                    break;
                case "teleport":
                    if (!IsEnemy(enemy)) enemy = Look();
                    if (enemy != null && CanTeleport(Time.time))
                    {
                        if (!TryBeginTeleportAttack(Time.time)) BeginAttack(false);
                    }
                    break;
                case "hunt":
                case "idle":
                    ChangeState(State.Hunt, HoverSequence, 0f);
                    break;
                case "recharge":
                    nextAttack = Time.time + 2f;
                    recharger = crystals.FirstOrDefault(c => c != null && !c.IsDead && !c.Spent);
                    if (recharger != null)
                    {
                        ChangeState(State.Recharge, "recharge", SequenceTime(6.25f));
                        Recharging?.Invoke(recharger);
                    }
                    break;
            }
        }

        public override void ManageLook() { }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (body == null || state == State.Dead || (!canThink && !isDead)) return;
            FlyNihilanth(new Vector3(spawn.x, requestedHeight, spawn.z));
            Transform focus = state == State.Recharge && recharger != null ? recharger.transform : enemy;
            if (!isDead && focus != null) RotateFlight(Vector3.ProjectOnPlane(focus.position - body.position, Vector3.up));
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (!body) return false;
            var position = body.position;
            var horizontal = Vector3.ProjectOnPlane(input, Vector3.up) * (Time.fixedDeltaTime * (sprint ? 5f : 3f));
            if (horizontal.sqrMagnitude > .00001f && WorldRay(position, horizontal.normalized, horizontal.magnitude + .3f, out _))
                horizontal = Vector3.zero;
            var goal = position + horizontal;
            goal.y = position.y + input.y * (sprint ? 4f : 2.5f);
            FlyNihilanth(goal);
            RotateFlight(forward);
            return true;
        }

        private void FlyNihilanth(Vector3 destination)
        {
            if (Time.time >= nextFlightScan)
                SurveyFlightBounds();
            Vector3 pos = body.position;
            float goal = isDead ? upper : Mathf.Clamp(destination.y, lower, upper);
            float targetSpeed = Mathf.Clamp((goal - pos.y) * 1.7f, -6f, isDead ? 10f : 6f);
            verticalSpeed = Mathf.MoveTowards(verticalSpeed, targetSpeed, 14f * Time.fixedDeltaTime);
            float height = Mathf.Clamp(pos.y + verticalSpeed * Time.fixedDeltaTime, lower, upper);
            if (height < pos.y && WorldRay(pos + Vector3.up * HullBottom, Vector3.down,
                pos.y - height + FloorClearance, out var imminentFloor))
                height = Mathf.Min(pos.y, imminentFloor.point.y - HullBottom + FloorClearance);
            body.MovePosition(new Vector3(destination.x, height, destination.z));
            if (height == lower || height == upper) verticalSpeed = 0f;
        }

        private void RotateFlight(Vector3 direction)
        {
            if (direction.sqrMagnitude > .01f)
                body.MoveRotation(Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(direction), 95f * Time.fixedDeltaTime));
        }

        private void SurveyFlightBounds()
        {
            nextFlightScan = Time.time + .25f;
            Vector3 position = body.position;
            float below = HullBottom;
            float above = flightEnvelope.max.y;
            float radius = Mathf.Max(flightEnvelope.size.x, flightEnvelope.size.z) * .45f;
            float floor = float.NegativeInfinity;
            float ceiling = float.PositiveInfinity;
            var column = isBeingMindControlled ? position : spawn;
            Vector3 origin = new Vector3(column.x, position.y + (below + above) * .5f, column.z);
            for (int i = 0; i < 9; i++)
            {
                float angle = i * Mathf.PI * .25f;
                Vector3 ray = i == 8 ? origin : origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (WorldRay(ray, Vector3.down, SearchDistance, out var ground))
                    floor = Mathf.Max(floor, ground.point.y);
                if (WorldRay(ray, Vector3.up, SearchDistance, out var roof))
                    ceiling = Mathf.Min(ceiling, roof.point.y);
            }
            lower = float.IsNegativeInfinity(floor) ? spawn.y : floor - below + FloorClearance;
            upper = float.IsPositiveInfinity(ceiling) ? Mathf.Max(spawn.y + 24f, lower + 16f) : ceiling - above - CeilingClearance;
            if (upper < lower) upper = lower;
        }

        private float HullBottom => flightEnvelope.min.y;

        private void AlignHeadCollider()
        {
            if (headCollider != null)
                headCollider.center = transform.InverseTransformPoint(EyePosition());
        }

        private bool WorldRay(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearest)
        {
            nearest = default;
            float best = distance;
            int count = Physics.RaycastNonAlloc(origin, direction, worldHits, distance, groundLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = worldHits[i];
                if (hit.distance >= best || hit.transform.IsChildOf(transform) ||
                    hit.collider.GetComponentInParent<GNPC>() != null ||
                    AGrunt.HitTarget(hit.collider) != null ||
                    (hit.rigidbody != null && !hit.rigidbody.isKinematic)) continue;
                nearest = hit;
                best = hit.distance;
            }
            return nearest.collider != null;
        }

        private void PlaceRechargers()
        {
            var prefab = Plugin.Instance.LoadAsset<GameObject>("NihilanthRecharger_P");
            if (prefab == null || !WorldRay(body.position + Vector3.up, Vector3.down, SearchDistance, out var anchor)) return;
            float projectionHeight = 25f;
            if (WorldRay(anchor.point + Vector3.up * .1f, Vector3.up, projectionHeight, out var roof))
                projectionHeight = Mathf.Max(.5f, roof.point.y - anchor.point.y - .2f);
            var random = new System.Random(Mathf.RoundToInt(spawn.x * 4f) * 397 ^ Mathf.RoundToInt(spawn.z * 4f));
            float phase = (float)random.NextDouble() * 360f;
            for (int i = 0; i < 64 && crystals.Count < CrystalCount; i++)
            {
                float radius = Mathf.Lerp(12f, CrystalRadius - .5f, (float)random.NextDouble());
                if (i >= 12) radius *= Mathf.Lerp(.65f, .04f, (i - 12) / 52f);
                float angle = phase + i * 137.5078f;
                Vector3 offset = Quaternion.Euler(0f, angle, 0f) * (Vector3.forward * radius);
                var rayOrigin = anchor.point + offset + Vector3.up * projectionHeight;
                if (!WorldRay(rayOrigin, Vector3.down, 145f, out var hit) ||
                    (hit.point - anchor.point).sqrMagnitude > CrystalRadius * CrystalRadius ||
                    hit.normal.y < .55f ||
                    crystals.Any(c => (c.transform.position - hit.point).sqrMagnitude < 16f)) continue;
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, angle, 0f);
                var crystal = Instantiate(prefab, hit.point + hit.normal * .02f, rotation);
                crystal.name = $"{name}/Recharger {crystals.Count + 1}";
                crystals.Add(crystal.AddComponent<NihilanthRecharger>());
            }
        }

        private void ExposeCore()
        {
            exposed = true;
            ChangeState(State.Hunt, "float_open", 0f);
            ShowCore();
        }

        private bool HeadOpen => exposed && sequence != null && sequence.EndsWith("_open", StringComparison.Ordinal) &&
            animator != null && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Animator.StringToHash(sequence);

        public override bool CanTakeDamageOfType(DamageType type) => HeadOpen;

        public override void TakeDamage(float damage)
        {
            if (HeadOpen) base.TakeDamage(damage);
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal)
        {
            if (HeadOpen && headCollider != null && (headCollider.ClosestPoint(point) - point).sqrMagnitude <= .04f)
                base.TakeDamage(damage, type, point, normal);
        }

        internal void ApplyReplicatedDamage(float damage, string attacker)
        {
            lastAttacker = attacker;
            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0f || Time.time < nextPain) return;
            nextPain = Time.time + UnityEngine.Random.Range(2f, 5f);
            PlayVoice(exposed ? painSounds : laughSounds);
        }

        protected override void OnDie()
        {
            headCollider.enabled = false;
            ChangeState(State.Dying, "die1", 0f);
            PlayVoice(deathSounds);
            EndAttacks();
            foreach (var crystal in crystals)
                if (crystal != null) Destroy(crystal.gameObject);
            StartCoroutine(DeathSequence());
        }

        protected override void OnDestroy()
        {
            foreach (var crystal in crystals)
                if (crystal != null) Destroy(crystal.gameObject);
            foreach (var friend in friends)
                if (friend != null) Destroy(friend.gameObject);
            base.OnDestroy();
        }

        private const string EffectsFolder = "assets/bundledassets/gphys/models/nih/effects/";
        private const string AudioFolder = "assets/bundledassets/gphys/audio/nihilanth/x/";
        private const float QuadScale = 3f;
        private readonly List<MeshRenderer> spheres = new List<MeshRenderer>();
        private readonly Transform[] hands = new Transform[2];
        private AudioSource voice;
        private AudioClip[] attackSounds, rechargeSounds, laughSounds, painSounds, deathSounds;
        private AudioClip dischargeSound, zapSound, impactSound, warpSound, beamSound;
        private Material sphereMaterial, zapMaterial, warpMaterial, coreMaterial, beamMaterial, greenMaterial, flashMaterial;
        private MeshRenderer coreGlow;
        private float shotAt, shootEnd;
        private static readonly int Tint = Shader.PropertyToID("_Tint");

        internal int OrbitingSpheres => spheres.Count;

        private void InitializeEffects()
        {
            voice = GetComponent<AudioSource>();
            voice.spatialBlend = 1f;
            voice.minDistance = 12f;
            voice.maxDistance = 100f;
            attackSounds = Clips("x_attack", 3);
            rechargeSounds = Clips("x_recharge", 3);
            laughSounds = Clips("x_laugh", 2);
            painSounds = Clips("x_pain", 2);
            deathSounds = Clips("x_die", 1);
            dischargeSound = ReadClip("x_ballattack1");
            zapSound = ReadClip("x_shoot1");
            impactSound = ReadClip("nihilanth_zap4");
            warpSound = ReadClip("x_teleattack1");
            beamSound = Plugin.Instance.LoadAsset<AudioClip>("beamstart7");
            sphereMaterial = ReadMaterial("muzzleflash3");
            zapMaterial = ReadMaterial("nhth1");
            warpMaterial = ReadMaterial("exit1");
            coreMaterial = ReadMaterial("tele1");
            beamMaterial = ReadMaterial("lgtning");
            greenMaterial = ReadMaterial("animglow01");
            flashMaterial = ReadMaterial("xspark4");
            hands[0] = FindAnchor("LeftNihilanthHand", "Bip01 L Hand");
            hands[1] = FindAnchor("RightNihilanthHand", "Bip01 R Hand");
        }

        private static AudioClip ReadClip(string name) => Plugin.Instance.LoadAsset<AudioClip>(AudioFolder + name + ".wav");
        private static Material ReadMaterial(string name) => Plugin.Instance.LoadAsset<Material>(EffectsFolder + name + ".mat");
        private static AudioClip[] Clips(string stem, int count) =>
            Enumerable.Range(1, count).Select(i => ReadClip(stem + i)).Where(clip => clip != null).ToArray();

        private void PlayVoice(AudioClip[] clips)
        {
            if (voice != null && clips.Length > 0)
                voice.PlayOneShot(clips[Random.Range(0, clips.Length)]);
        }

        private void PlaySound(AudioClip clip)
        {
            if (clip != null && voice != null)
                voice.PlayOneShot(clip);
        }

        internal void HandleAnimationEvent(AnimationEvent evt)
        {
            if (isDead || !canThink || (evt.isFiredByAnimator && evt.animatorClipInfo.clip.name != sequence)) return;
            switch (evt.intParameter)
            {
                case 1:
                case 6:
                    PlaySound(zapSound);
                    LaunchBall(hands[0].position, false);
                    break;
                case 2:
                    StartVolley();
                    break;
                case 3:
                    if (LaunchBall(hands[0].position, true))
                    {
                        PlayVoice(attackSounds);
                        AbsorbSphere();
                    }
                    else StartVolley();
                    break;
                case 4:
                    if (recharger != null && !recharger.IsDead && state == State.Recharge)
                        EmitSphere(recharger);
                    break;
                case 5:
                    if (state == State.Recharge) PlayVoice(rechargeSounds);
                    break;
            }
        }

        private void StartVolley()
        {
            if (!IsEnemy(enemy)) return;
            if (Random.value < .2f) PlayVoice(attackSounds);
            PlaySound(dischargeSound);
            shotAt = Time.time;
            shootEnd = shotAt + 1f;
        }

        private void EndAttacks() => shootEnd = 0f;

        protected override void Update()
        {
            base.Update();
            if (hands[0] == null) return;
            if (isDead || !canThink) EndAttacks();
            while (shotAt < shootEnd - .001f && shotAt <= Time.time)
            {
                if (IsEnemy(enemy)) AbsorbSphere();
                LaunchBall(hands[0].position, false);
                LaunchBall(hands[1].position, false);
                shotAt += .2f;
            }

            float radius = Mathf.Max(1.5f, flightEnvelope.size.x * .54f);
            Vector3 center = transform.position + flightEnvelope.center - Vector3.up * flightEnvelope.size.y * .27f;
            for (int i = 0; i < spheres.Count; i++)
            {
                var sphere = spheres[i];
                if (sphere == null) continue;
                float angle = i * (Mathf.PI * 2f / SphereCapacity) + Time.time * 1.55f;
                Vector3 goal = center + new Vector3(Mathf.Cos(angle) * radius,
                    Mathf.Sin(angle * 2f) * .35f, Mathf.Sin(angle) * radius);
                sphere.transform.position = Vector3.MoveTowards(sphere.transform.position, goal, 85f * Time.deltaTime);
                Controller.OrientSprite(sphere.transform);
            }
            if (coreGlow != null)
            {
                coreGlow.transform.position = EyePosition() + transform.forward * .18f;
                Controller.OrientSprite(coreGlow.transform);
            }
        }

        private void LateUpdate() => AlignHeadCollider();

        private void EmitSphere(NihilanthRecharger source)
        {
            if (spheres.Count >= SphereCapacity) return;
            Vector3 origin = source != null ? source.WorldSpaceCenter() : WorldSpaceCenter();
            var sprite = Controller.CreateSprite("Nihilanth orbiting sphere", sphereMaterial, origin, .38f * QuadScale);
            if (sprite != null) sprite.transform.SetParent(transform, true);
            spheres.Add(sprite);
            if (source != null) DrawBeam(origin, EyePosition(), new Color(.85f, .32f, 1f), .13f, .24f);
        }

        private bool AbsorbSphere()
        {
            if (spheres.Count == 0) return false;
            var sprite = spheres[spheres.Count - 1];
            spheres.RemoveAt(spheres.Count - 1);
            if (sprite != null)
            {
                DrawBeam(sprite.transform.position, EyePosition(), new Color(1f, .55f, .20f), .12f, .24f);
                Destroy(sprite.gameObject);
            }
            return true;
        }

        private void ShowCore()
        {
            coreGlow = Controller.CreateSprite("Nihilanth exposed core", coreMaterial, EyePosition(), 1.45f * QuadScale);
            if (coreGlow != null) coreGlow.transform.SetParent(transform, true);
            PlaySound(beamSound);
        }

        protected internal override float PossessedAttackInterval => .55f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            var target = PossessionAimVictim(aim, 70f);
            if (!target || !IsEnemy(target)) return true;
            var shot = new GameObject("Nihilanth zap orb");
            shot.transform.position = EyePosition() + aim;
            shot.AddComponent<NihilanthOrb>().Launch(this, target, Vector3.zero, false, zapMaterial, warpSound);
            return true;
        }

        private bool LaunchBall(Vector3 origin, bool teleport)
        {
            if (!IsEnemy(enemy)) return false;
            Vector3 destination = Vector3.zero;
            if (teleport)
            {
                if (!hasTeleportDestination) return false;
                destination = teleportDestination;
                hasTeleportDestination = false;
            }
            var shot = new GameObject(teleport ? "Nihilanth teleport orb" : "Nihilanth zap orb");
            shot.transform.position = origin;
            shot.AddComponent<NihilanthOrb>().Launch(this, enemy, destination, teleport, teleport ? warpMaterial : zapMaterial, warpSound);
            return true;
        }

        internal void OrbImpact(Transform target, Vector3 destination, bool teleport, Vector3 position, bool hitEnemy)
        {
            if (isDead) return;
            if (teleport)
            {
                if (hitEnemy)
                {
                    if (target == GlobalGorillaTransform && GTPlayer.Instance != null)
                        GTPlayer.Instance.TeleportTo(destination, Quaternion.identity, false);
                    else if (target.TryGetComponent<GNPC>(out _) && target.TryGetComponent<Rigidbody>(out var targetBody))
                    {
                        targetBody.position = position;
                        if (!targetBody.isKinematic) targetBody.velocity = Vector3.zero;
                    }
                    Teleported?.Invoke(target);
                }
                else MakeFriend(position);
            }
            else if (hitEnemy && IsEnemy(target))
            {
                if (impactSound != null) AudioSource.PlayClipAtPoint(impactSound, position);
                if (target.TryGetComponent<GNPC>(out var npc))
                    npc.TakeDamage(30f, DamageType.Shock, "Nihilanth");
                else if (target == GlobalGorillaTransform && GTHealth.Instance != null)
                    GTHealth.Instance.Damage(30f, DamageType.Shock, "Nihilanth");
                else RetroPlayerTargets.DamageRemote(target, 30f, "Nihilanth", this, DamageType.Shock);
                DrawBeam(position, AGrunt.AimPoint(target), new Color(.45f, .6f, 1f), .14f, .18f);
            }
            var flash = Controller.CreateSprite("Nihilanth orb impact", flashMaterial, position, .85f * QuadScale);
            if (flash != null) Destroy(flash.gameObject, .28f);
        }

        private void MakeFriend(Vector3 position)
        {
            friends.RemoveAll(friend => friend == null || friend.IsDead);
            if (friends.Count >= 3) return;
            Vector3 from = position + Vector3.up * 2f;
            GNPC friend;
            if (reinforcements % 2 == 0 && WorldRay(from, Vector3.down, 12f, out var ground))
                friend = Plugin.Instance.SpawnVortigaunt(ground.point + Vector3.up * .15f, Quaternion.identity);
            else
                friend = Plugin.Instance.SpawnAlienController(from, Quaternion.identity);
            if (friend == null) return;
            reinforcements++;
            friends.Add(friend);
        }

        private void DrawBeam(Vector3 start, Vector3 end, Color color, float width, float duration)
        {
            if (beamMaterial == null || (start - end).sqrMagnitude < .0001f) return;
            new GameObject("ShockBeam").AddComponent<NihilanthBeamRibbon>()
                .Activate(start, end, beamMaterial, color, width, Mathf.Max(.02f, duration));
        }

        private IEnumerator DeathSequence()
        {
            float started = Time.time;
            while (!finishingDeath)
            {
                if (Time.time >= nextDeathEffect)
                {
                    nextDeathEffect = Time.time + .2f;
                    AbsorbSphere();
                    Vector3 origin = Random.value < .5f ? EyePosition() : hands[Random.Range(0, 2)].position;
                    Vector3 direction = (Random.onUnitSphere + Vector3.up * .8f).normalized;
                    Vector3 end = origin + direction * 40f;
                    if (Controller.TryTrace(origin, end, transform, out var hit)) end = hit.point;
                    DrawBeam(origin, end, new Color(.35f, .55f, 1f), .3f, .36f);
                    var spark = Controller.CreateSprite("Nihilanth death energy", greenMaterial, origin, 1.05f * QuadScale);
                    if (spark != null)
                        spark.gameObject.AddComponent<NihilanthOrb>().Drift(spark, direction * 12f);
                }
                finishingDeath = Time.time - started >= 16f && Mathf.Abs(body.position.y - upper) < .4f;
                yield return null;
            }
            state = State.Dead;
            Defeated?.Invoke();
            Destroy(gameObject);
        }
    }

    public sealed class NihilanthRecharger : GNPC
    {
        public override string NpcClass => "Xen-AlienForces";
        public bool Spent { get; internal set; }
        protected override void InitializeGNPC()
        {
            maxHealth = 120f;
            deathCreatesRagdoll = false;
            isDangerous = false;
            base.InitializeGNPC();
        }
        protected override void Think() { }
        protected override void HandleStateChange() { }
        public override string GetCurrentState() => Spent ? "Spent" : "Ready";
        public override void HandleForceChangeState(string state) { }
        protected override void OnDie() => Destroy(gameObject);
    }

    public sealed class NihilanthAnimationEvents : MonoBehaviour
    {
        internal Nihilanth Owner;
        public void OnNihilanthEvent(AnimationEvent animationEvent) => Owner?.HandleAnimationEvent(animationEvent);
    }

    internal sealed class NihilanthOrb : MonoBehaviour
    {
        private const float QuadScale = 3f;
        private Nihilanth owner;
        private Transform target;
        private Vector3 destination;
        private MeshRenderer sprite;
        private Vector3 velocity;
        private float expires;
        private bool drift, teleport;

        internal void Launch(Nihilanth sender, Transform enemy, Vector3 warp, bool isTeleport, Material material, AudioClip warpSound)
        {
            owner = sender;
            target = enemy;
            destination = warp;
            teleport = isTeleport;
            expires = Time.time + (teleport ? 10f : 5f);
            velocity = (AGrunt.AimPoint(target) - transform.position).normalized * (teleport ? 4f : 13f);
            sprite = Controller.CreateSprite("Nihilanth orb sprite", material, transform.position, (teleport ? 1.2f : .68f) * QuadScale);
            if (sprite != null) sprite.transform.SetParent(transform, true);
            var light = gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = teleport ? new Color(.35f, 1f, .35f) : new Color(.42f, .55f, 1f);
            light.range = teleport ? 6f : 4f;
            light.intensity = 1.5f;
            if (teleport && warpSound != null)
            {
                var hum = gameObject.AddEmitter();
                hum.clip = warpSound;
                hum.spatialBlend = 1f;
                hum.loop = true;
                hum.Play();
            }
        }

        internal void Drift(MeshRenderer ownRenderer, Vector3 speed)
        {
            drift = true;
            sprite = ownRenderer;
            velocity = speed;
            expires = Time.time + 1.1f;
        }

        private void FixedUpdate()
        {
            if (Time.time >= expires || (!drift && (owner == null || owner.IsDead || !AGrunt.IsAlive(target))))
            {
                Destroy(gameObject);
                return;
            }
            Vector3 start = transform.position;
            if (!drift)
            {
                Vector3 aim = AGrunt.AimPoint(target);
                Vector3 direction = (aim - start).normalized;
                float speed = Mathf.Min(teleport ? 12f : 22f, velocity.magnitude + 18f * Time.fixedDeltaTime);
                velocity = Vector3.RotateTowards(velocity, direction * speed, 6f * Time.fixedDeltaTime, speed);
                Vector3 next = start + velocity * Time.fixedDeltaTime;
                if (Controller.TryTrace(start, next, owner.transform, out var hit, teleport ? .22f : .12f))
                {
                    owner.OrbImpact(target, destination, teleport, hit.point, AGrunt.HitTarget(hit.collider) == target);
                    Destroy(gameObject);
                    return;
                }
                if ((next - aim).sqrMagnitude < (teleport ? .25f : .55f) &&
                    (!Controller.TryTrace(start, aim, owner.transform, out var obstruction) ||
                        AGrunt.HitTarget(obstruction.collider) == target))
                {
                    owner.OrbImpact(target, destination, teleport, start, true);
                    Destroy(gameObject);
                    return;
                }
            }
            transform.position += velocity * Time.fixedDeltaTime;
        }

        private void LateUpdate()
        {
            if (sprite != null) Controller.OrientSprite(sprite.transform);
        }
    }

    internal sealed class NihilanthBeamRibbon : MonoBehaviour
    {
        private const int Segments = 20;
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private readonly Vector3[] points = new Vector3[Segments + 1];
        private readonly Vector3[] vertices = new Vector3[(Segments + 1) * 2];
        private readonly Vector2[] uvs = new Vector2[(Segments + 1) * 2];
        private readonly Color[] colors = new Color[(Segments + 1) * 2];
        private Mesh mesh;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock properties;
        private Camera viewCamera;
        private Vector3 end;
        private float halfWidth;
        private float started;
        private float expires;

        internal void Activate(Vector3 start, Vector3 finish, Material material, Color color, float width, float life)
        {
            transform.position = start;
            end = finish - start;
            halfWidth = Mathf.Max(.0001f, width * .5f);
            started = Time.time;
            expires = started + life;
            viewCamera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>();

            mesh = new Mesh { name = "Nihilanth beam ribbon" };
            mesh.MarkDynamic();
            int[] triangles = new int[Segments * 6];
            for (int i = 0; i <= Segments; i++)
            {
                int vertex = i * 2;
                float t = i / (float)Segments;
                uvs[vertex] = new Vector2(0f, t);
                uvs[vertex + 1] = new Vector2(1f, t);
                colors[vertex] = Color.white;
                colors[vertex + 1] = Color.white;
                if (i == Segments) continue;
                int triangle = i * 6;
                triangles[triangle] = vertex;
                triangles[triangle + 1] = vertex + 1;
                triangles[triangle + 2] = vertex + 2;
                triangles[triangle + 3] = vertex + 1;
                triangles[triangle + 4] = vertex + 3;
                triangles[triangle + 5] = vertex + 2;
            }
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = triangles;

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            properties = new MaterialPropertyBlock();
            properties.SetColor(Tint, color);
            meshRenderer.SetPropertyBlock(properties);
            Rebuild();
        }

        private void LateUpdate()
        {
            if (Time.time >= expires)
            {
                Destroy(gameObject);
                return;
            }
            Rebuild();
        }

        private void Rebuild()
        {
            Vector3 direction = end.normalized;
            Vector3 side = Vector3.Cross(direction, Vector3.up);
            if (side.sqrMagnitude < .0001f) side = Vector3.Cross(direction, Vector3.right);
            side.Normalize();
            Vector3 up = Vector3.Cross(side, direction).normalized;
            float age = Time.time - started;

            for (int i = 0; i <= Segments; i++)
            {
                float t = i / (float)Segments;
                Vector3 point = end * t;
                if (i != 0 && i != Segments)
                {
                    float phase = t * 23.173f + age * 32f;
                    float envelope = 1f - Mathf.Abs(t - .5f) * 2f;
                    point += (side * Mathf.Sin(phase) + up * Mathf.Cos(phase * 1.6180339f)) * (.5f * envelope);
                }
                points[i] = point;
            }

            Vector3 cameraPosition = viewCamera != null
                ? viewCamera.transform.position - transform.position
                : -Vector3.forward * 10f;
            for (int i = 0; i <= Segments; i++)
            {
                Vector3 tangent = i == 0 ? points[1] - points[0] :
                    i == Segments ? points[Segments] - points[Segments - 1] : points[i + 1] - points[i - 1];
                Vector3 toCamera = cameraPosition - points[i];
                Vector3 right = Vector3.Cross(tangent, toCamera);
                if (right.sqrMagnitude < .0001f) right = side;
                else right.Normalize();
                int vertex = i * 2;
                vertices[vertex] = points[i] - right * halfWidth;
                vertices[vertex + 1] = points[i] + right * halfWidth;
            }
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
