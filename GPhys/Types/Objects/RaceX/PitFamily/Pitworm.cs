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
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using GorillaLocomotion;
using UnityEngine;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.PitFamily
{
    public sealed class Pitworm : GNPC
    {
        private enum Activity { Idle, Scream, Swipe, EyeBlast, Flinch, Dead }

        internal const float Unit = .019f;

        internal const int LevelCount = 4;
        private const float EyeHeight = 300f;
        private static readonly float[] LevelOffsets = { EyeHeight, EyeHeight, EyeHeight, EyeHeight + 50f };

        private const float HullRadius = 32f * Unit;
        private const float HullHeight = 64f * Unit;

        private const float LevelSpeed = 10f * Unit * 10f;
        private const float LevelTolerance = 16f * Unit;

        private const float BeamRange = 1280f * Unit;
        private const float BeamWidth = 32f;
        private const float BeamOffset = 80f * Unit;
        private static readonly Color32 BeamColour = new(0, 255, 32, 255);
        private const float BeamLife = .9f;
        private const float BeamInterval = 1.1f;

        private const float TorsoYawInner = 30f;
        private const float TorsoYawOuter = 50f;
        private const float HeadYawLimit = 45f;

        internal const float Health = 90f;
        internal const float BeamDamage = 15f;
        internal const float SwipeDamage = 40f;
        private const string Attacker = "Pit Worm";

        private const float IdleTime = 190f / 35f;
        private const float Idle2Time = 60f / 35f;
        private const float AttackTime = 50f / 35f;
        private const float AttackLowTime = 60f / 35f;
        private const float ScreamTime = 70f / 30f;
        private const float DoorClawTime = 90f / 30f;
        private const float DoorClaw3Time = 80f / 30f;
        private const float EyeBlastTime = 60f / 30f;
        private const float PlatClaw1Time = 45f / 30f;
        private const float PlatClaw2Time = 40f / 30f;
        private const float FlinchTime = 60f / 30f;
        private const float DeathTime = 300f / 30f;

        private const float AttackHit = 34f / 50f;
        private const float AttackLock = 32f / 50f;
        private const float ClawReach = 425f * Unit;
        private const float BeamTick = .1f;
        private static readonly string[] ClawTips = { "Bone33", "Bone35", "Bone40", "Bone42" };
        private const float EyeBlastShoot = 25f / 60f;

        private const float HearingRadius = 34f;

        private const string AudioPath = "assets/bundledassets/gphys/audio/pitworm/";
        private const string EffectsPath = "assets/bundledassets/gphys/models/betterpitworm/effects/";

        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly float[] levels = new float[LevelCount];

        private Animator animator;
        private AudioSource voice;
        private Transform enemy, eye, neck, torso;
        private Transform[] poseBones;
        private Vector3[] safePositions;
        private Quaternion[] safeRotations;
        private Transform[] attackPoints;
        private Vector3[] previousPoints;
        private bool hasSafePose;
        private bool hasLevelNodes;
        private readonly float[] targetLevels = new float[LevelCount];
        private Activity activity;
        private string sequence;
        private Material beamMaterial, glowMaterial;

        private ASOPM audioMonitor;
        private Vector3 queuedSoundPosition, lastSoundPosition;
        private float queuedSoundDistance = float.PositiveInfinity;
        private float lastSoundTime = float.NegativeInfinity;
        private float soundYaw, heardUntil;

        private float spawnYaw, desiredHeight;
        private int level;
        private bool topLevelLocked, lockYaw;
        private float torsoYaw, idealTorsoYaw, headYaw, idealHeadYaw, headPitch;
        private float actionEnd, eventAt, yawLockAt, nextIdle, lastEventTime, nextAttack, lastSeen;
        private bool eventPending, swipeHit, firstSighting;
        private float beamDirection = 1f;

        private GoldSrcVisualEffects.RuntimeBeam beam;
        private GameObject eyeGlow;
        private float beamExpire, nextBeamTick, beamOffset;
        private Vector3 beamTarget;

        public override string NpcClass => "Race-X";
        public override string GetCurrentState() => activity.ToString();
        public override Vector3 EyePosition() => eye ? eye.position : transform.position + Vector3.up * (EyeHeight * Unit);
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * (HullHeight * .5f);
        public override Color GetBloodColor() => new(.33f, .55f, .07f);
        public override Vector3 GetHullMins() => new(-HullRadius, 0f, -HullRadius);
        public override Vector3 GetHullMaxs() => new(HullRadius, HullHeight, HullRadius);

        internal int Level => level;
        internal float LevelHeight(int index) => levels[Mathf.Clamp(index, 0, LevelCount - 1)];

        protected override void InitializeGNPC()
        {
            maxHealth = Health;
            deathCreatesRagdoll = false;
            isMachineryOrPowerful = true;

            animator = GetComponentInChildren<Animator>();
            voice = GetComponent<AudioSource>();
            if (animator)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var relay = animator.GetComponent<AnimSoundRelay>();
                if (!relay) relay = animator.gameObject.AddComponent<AnimSoundRelay>();
                relay.owner = this;
            }
            BindRig();

            spawnYaw = transform.eulerAngles.y;
            desiredHeight = transform.position.y;
            for (int i = 0; i < LevelCount; i++) levels[i] = desiredHeight;
            level = 1;

            beamMaterial = Plugin.Instance.LoadAsset<Material>(EffectsPath + "pitworm beam.mat");
            glowMaterial = Plugin.Instance.LoadAsset<Material>(EffectsPath + "pitworm eye glow.mat");

            GibType = "AlienGib";
            lastEventTime = Time.time;
            SubscribeToSounds();
            Play("idle");
            base.InitializeGNPC();
        }

        internal sealed class AnimSoundRelay : MonoBehaviour
        {
            internal Pitworm owner;

            private void PlayAnimSound(string sound)
            {
                if (owner) owner.PlayVoice(sound);
            }
        }

        private void BindRig()
        {
            if (!animator) return;
            poseBones = animator.GetComponentsInChildren<Transform>(true);
            neck = Array.Find(poseBones, bone => bone.name == "Neck");
            torso = Array.Find(poseBones, bone => bone.name == "Spine_01");
            eye = Array.Find(poseBones, bone => bone.name.Equals("Eye", StringComparison.OrdinalIgnoreCase));
            if (!eye) eye = Array.Find(poseBones, bone => bone.name == "Head");
            attackPoints = new Transform[ClawTips.Length + 1];
            attackPoints[0] = eye;
            for (int i = 0; i < ClawTips.Length; i++)
                attackPoints[i + 1] = Array.Find(poseBones, bone => bone.name == ClawTips[i]);
            previousPoints = new Vector3[attackPoints.Length];
            safePositions = new Vector3[poseBones.Length];
            safeRotations = new Quaternion[poseBones.Length];
        }

        internal void SetLevelHeights(float[] nodeHeights)
        {
            if (nodeHeights == null || nodeHeights.Length < LevelCount) return;
            hasLevelNodes = true;
            for (int i = 0; i < LevelCount; i++)
            {
                targetLevels[i] = nodeHeights[i];
                levels[i] = targetLevels[i] - LevelOffsets[i] * Unit;
            }
            desiredHeight = levels[Mathf.Clamp(level, 0, LevelCount - 1)];
        }

        internal void LockTopLevel()
        {
            if (level == 3)
            {
                SetHealth(maxHealth);
                level = 2;
                desiredHeight = levels[2];
            }
            topLevelLocked = true;
        }

        protected override void OnDestroy()
        {
            UnsubscribeFromSounds();
            ClearBeam();
            base.OnDestroy();
        }

        private void SubscribeToSounds()
        {
            audioMonitor = ASOPM.Instance;
            if (audioMonitor == null) return;
            audioMonitor.OnAudioSourcePlay += OnSpatialPlayback;
            audioMonitor.OnAudioSourcePlayOneShot += OnSpatialOneShot;
            audioMonitor.OnLocalHandTap += OnLocalPlayerNoise;
            audioMonitor.OnLocalFootstep += OnLocalPlayerNoise;
        }

        private void UnsubscribeFromSounds()
        {
            if (audioMonitor == null) return;
            audioMonitor.OnAudioSourcePlay -= OnSpatialPlayback;
            audioMonitor.OnAudioSourcePlayOneShot -= OnSpatialOneShot;
            audioMonitor.OnLocalHandTap -= OnLocalPlayerNoise;
            audioMonitor.OnLocalFootstep -= OnLocalPlayerNoise;
            audioMonitor = null;
        }

        private void OnSpatialPlayback(AudioSource source)
        {
            if (source != null && !source.loop) QueueSpatialSound(source, 1f);
        }

        private bool OnSpatialOneShot(AudioSource source, AudioClip clip, float volume)
        {
            QueueSpatialSound(source, volume);
            return false;
        }

        private void QueueSpatialSound(AudioSource source, float volume)
        {
            if (source == null || source.mute || source.spatialBlend < .1f ||
                source.GetComponentInParent<Pitworm>() != null)
                return;
            float distance = Vector3.Distance(source.transform.position, transform.position);
            if (source.volume * volume * source.spatialBlend / (1f + distance * .12f) < .04f) return;
            QueueSound(source.transform.position, Mathf.Min(source.maxDistance, HearingRadius));
        }

        private void OnLocalPlayerNoise(Vector3 position) => QueueSound(position, HearingRadius);

        private void QueueSound(Vector3 position, float range)
        {
            if (IsDead || !canThink || !isActiveAndEnabled) return;
            if ((position - transform.position).sqrMagnitude > range * range) return;
            float distance = (position - EyePosition()).sqrMagnitude;
            if (distance >= queuedSoundDistance) return;
            queuedSoundPosition = position;
            queuedSoundDistance = distance;
        }

        private void ProcessHeardSound()
        {
            if (audioMonitor == null) SubscribeToSounds();
            if (float.IsPositiveInfinity(queuedSoundDistance)) return;
            HearSound(queuedSoundPosition);
            queuedSoundDistance = float.PositiveInfinity;
        }

        public void HearSound(Vector3 position)
        {
            if (IsDead || (position - transform.position).sqrMagnitude > HearingRadius * HearingRadius) return;

            var direction = position - transform.position;
            float elapsed = Time.time - lastSoundTime;
            if (elapsed > .001f && elapsed < .5f) direction += (position - lastSoundPosition) / elapsed;
            lastSoundTime = Time.time;
            lastSoundPosition = position;
            if (direction.x * direction.x + direction.z * direction.z > .0001f)
                soundYaw = Mathf.DeltaAngle(spawnYaw, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg);
            heardUntil = Time.time + Random.Range(5f, 10f);
        }

        private static bool Hostile(Transform target)
        {
            if (!AGrunt.IsAlive(target)) return false;
            if (!target.TryGetComponent<GNPC>(out var npc)) return RetroPlayerTargets.IsPlayer(target);
            return !(npc is Pitworm);
        }

        private static Vector3 AimAt(Transform target)
        {
            if (target.TryGetComponent<GNPC>(out var npc))
                return Vector3.Lerp(npc.WorldSpaceCenter(), npc.EyePosition(), .5f);
            if (target == GlobalGorillaTransform && GTPlayer.Instance != null && GTPlayer.Instance.headCollider)
                return GTPlayer.Instance.headCollider.bounds.center;
            return target.position;
        }

        internal bool Trace(Vector3 start, Vector3 direction, float distance, float radius, out RaycastHit nearest,
            bool wallsOnly = false)
        {
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(start, radius, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(start, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            nearest = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider || hit.collider.transform.IsChildOf(transform) || hit.distance >= best) continue;
                if (wallsOnly && (hit.normal.y >= .65f || hit.rigidbody && !hit.rigidbody.isKinematic ||
                    AGrunt.HitTarget(hit.collider) || GameBindings.IsPlayer(hit.collider.gameObject))) continue;
                best = hit.distance;
                nearest = hit;
            }
            return nearest.collider;
        }

        public override bool CanSee(Transform target)
        {
            if (!target) return false;
            var delta = AimAt(target) - EyePosition();
            return !Trace(EyePosition(), delta.normalized, delta.magnitude, 0f, out var hit) ||
                HitsTarget(hit.collider, target);
        }

        private static bool HitsTarget(Collider collider, Transform target) =>
            AGrunt.HitTarget(collider) == target || collider.transform.IsChildOf(target) ||
            (target == GlobalGorillaTransform && GameBindings.IsPlayer(collider.gameObject));

        public override Transform Look()
        {
            Transform best = null;
            float score = 0f;
            Consider(GlobalGorillaTransform);
            foreach (var head in RetroPlayerTargets.RemoteHeads()) Consider(head);
            foreach (var candidate in GNPC.TargetableNPCs)
                if (candidate) Consider(candidate.transform);
            return best;

            void Consider(Transform candidate)
            {
                if (!candidate || !Hostile(candidate)) return;
                var delta = AimAt(candidate) - EyePosition();
                float yaw = Mathf.DeltaAngle(spawnYaw, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
                if (hasLevelNodes && Mathf.Abs(yaw) > TorsoYawOuter + HeadYawLimit) return;
                float priority = HearingRadius - delta.magnitude;
                if (priority <= score || !CanSee(candidate)) return;
                best = candidate;
                score = priority;
            }
        }

        protected override void Think()
        {
            SetNextThink(.1f);
            if (IsDead || !canThink) return;

            ProcessHeardSound();
            if (!Hostile(enemy)) enemy = null;
            if (enemy && CanSee(enemy)) lastSeen = Time.time;
            if (!enemy || Time.time - lastSeen > 2f)
            {
                enemy = Look();
                if (enemy) lastSeen = Time.time;
            }

            if (Time.time < actionEnd || eventPending) return;
            FinishAction();

            if (!enemy)
            {
                if (Time.time >= nextIdle)
                {
                    nextIdle = Time.time + Random.Range(6f, 14f);
                    PlayVoice("pit_worm_idle" + Random.Range(1, 4));
                    Play("idle2");
                }
                return;
            }

            ChooseLevel();
            if (!CanSee(enemy)) return;
            if (!firstSighting)
            {
                firstSighting = true;
                StartAction(Activity.Scream, "scream", ScreamTime);
                return;
            }
            if (Time.time < nextAttack || Mathf.Abs(transform.position.y - desiredHeight) > LevelTolerance ||
                Mathf.Abs(idealTorsoYaw - torsoYaw) > 10f) return;

            Vector3 delta = AimAt(enemy) - transform.position;
            float yaw = Mathf.DeltaAngle(spawnYaw, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
            float distance = new Vector2(delta.x, delta.z).magnitude;
            if (Mathf.Abs(yaw) > TorsoYawOuter + HeadYawLimit) return;

            if (level != 0 && distance <= ClawReach && (level != 2 || yaw > -50f))
            {
                StartSwipe(yaw);
            }
            else if (Time.time - lastEventTime >= BeamInterval && (AimAt(enemy) - EyePosition()).sqrMagnitude <= BeamRange * BeamRange)
            {
                StartAction(Activity.EyeBlast, "eyeblast", EyeBlastTime, EyeBlastShoot);
                PlayVoice("pit_worm_attack_eyeblast");
            }
        }

        private void StartSwipe(float yaw)
        {
            var (clip, duration, impact) = level switch
            {
                3 when yaw >= 0f => ("platclaw1", PlatClaw1Time, 19f / 45f),
                3 => ("platclaw2", PlatClaw2Time, 22f / 40f),
                2 when yaw >= 30f => ("doorclaw1", DoorClawTime, 17f / 90f),
                2 => ("attack", AttackTime, AttackHit),
                1 when yaw >= 50f => ("doorclaw3", DoorClaw3Time, 16f / 80f),
                1 when yaw <= -30f => ("doorclaw2", DoorClawTime, 17f / 90f),
                _ => ("attacklow", AttackLowTime, 34f / 60f)
            };
            StartAction(Activity.Swipe, clip, duration, impact);
            yawLockAt = Time.time + duration * (clip == "attack" ? AttackLock : Mathf.Max(0f, impact - .07f));
            PlayVoice("pit_worm_attack_swipe" + Random.Range(1, 4));
        }

        private void ChooseLevel()
        {
            if (!hasLevelNodes || !enemy) return;
            float height = enemy == GlobalGorillaTransform && GTPlayer.Instance != null && GTPlayer.Instance.bodyCollider
                ? GTPlayer.Instance.bodyCollider.bounds.min.y : enemy.position.y;
            int wanted = topLevelLocked ? 2 : 3;
            while (wanted > 0 && height <= targetLevels[wanted]) wanted--;
            level = wanted;
            desiredHeight = levels[level];
        }

        protected override void Update()
        {
            base.Update();

            if (IsDead) return;
            if (possessedAttackPoint.HasValue && (!isBeingMindControlled || Time.time >= actionEnd && !eventPending))
            {
                if (!isBeingMindControlled) ClearBeam();
                FinishAction();
            }
            RideToLevel();
            TrackEnemy();
        }

        private void LateUpdate()
        {
            if (IsDead) return;
            ApplyAimPose();
            CheckAttackPose();

            if (eventPending && Time.time >= eventAt)
            {
                eventPending = false;
                HandleAnimEvent();
            }
            if (beamExpire <= 0f) return;
            if (Time.time >= beamExpire) ClearBeam();
            else if (Time.time >= nextBeamTick)
            {
                nextBeamTick = Time.time + BeamTick;
                beamOffset += beamDirection * 20f * Unit;
                UpdateBeam();
            }
        }

        private void RideToLevel()
        {
            if (activity is Activity.Swipe or Activity.EyeBlast) return;
            var position = transform.position;
            if (Mathf.Abs(position.y - desiredHeight) < .001f) return;
            position.y = Mathf.MoveTowards(position.y, desiredHeight, LevelSpeed * Time.deltaTime);
            transform.position = position;
        }

        private void TrackEnemy()
        {
            float wanted;
            if (enemy || possessedAttackPoint.HasValue || isBeingMindControlled)
            {
                var point = possessedAttackPoint ?? (isBeingMindControlled
                    ? EyePosition() + PossessionViewDirection * BeamRange : AimAt(enemy));
                var flat = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
                float facing = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                if (!hasLevelNodes && activity == Activity.Idle &&
                    Mathf.Abs(Mathf.DeltaAngle(spawnYaw, facing)) > TorsoYawOuter)
                {
                    float turn = Mathf.MoveTowardsAngle(spawnYaw, facing, 40f * Time.deltaTime);
                    transform.rotation = Quaternion.AngleAxis(Mathf.DeltaAngle(spawnYaw, turn), Vector3.up) * transform.rotation;
                    spawnYaw = turn;
                }
                wanted = Mathf.DeltaAngle(spawnYaw, facing);
            }
            else if (Time.time < heardUntil) wanted = soundYaw;
            else wanted = 0f;

            if (activity == Activity.Swipe && Time.time >= yawLockAt) lockYaw = true;
            if (!lockYaw)
            {
                idealTorsoYaw = Mathf.Clamp(wanted, level == 1 ? -TorsoYawInner : -TorsoYawOuter,
                    level == 2 ? TorsoYawInner : TorsoYawOuter);
            }

            if (activity != Activity.Swipe || !lockYaw)
                idealHeadYaw = Mathf.Clamp(wanted - torsoYaw, -HeadYawLimit, HeadYawLimit);
            torsoYaw = Mathf.MoveTowards(torsoYaw, idealTorsoYaw, 40f * Time.deltaTime);
            headYaw = Mathf.MoveTowards(headYaw, idealHeadYaw, 60f * Time.deltaTime);
        }

        private void ApplyAimPose()
        {
            if (!animator || !animator.isActiveAndEnabled) return;
            if (torso) torso.rotation = Quaternion.AngleAxis(torsoYaw, Vector3.up) * torso.rotation;
            if (!neck) return;
            Vector3 target = beamExpire > 0f ? beamTarget : possessedAttackPoint ?? (isBeingMindControlled
                ? EyePosition() + PossessionViewDirection * BeamRange : enemy ? AimAt(enemy) : EyePosition());
            Vector3 delta = target - EyePosition();
            float pitch = Mathf.Clamp(-Mathf.Atan2(delta.y, new Vector2(delta.x, delta.z).magnitude) * Mathf.Rad2Deg, -45f, 45f);
            headPitch = Mathf.MoveTowards(headPitch, pitch, 60f * Time.deltaTime);
            Vector3 right = Quaternion.Euler(0f, spawnYaw + torsoYaw + headYaw, 0f) * Vector3.right;
            neck.rotation = Quaternion.AngleAxis(headPitch, right) * Quaternion.AngleAxis(headYaw, Vector3.up) * neck.rotation;
        }

        private void CheckAttackPose()
        {
            if (attackPoints == null) return;
            if (hasSafePose && activity is Activity.Swipe or Activity.EyeBlast)
            {
                Collider clawHit = null;
                for (int i = 0; i < attackPoints.Length; i++)
                {
                    var tip = attackPoints[i];
                    if (!tip) continue;
                    Vector3 from = previousPoints[i];
                    Vector3 travel = tip.position - from;
                    if (HitsWall(from, tip.position) ||
                        (i > 0 && tip.parent && HitsWall(tip.parent.position, tip.position)))
                    {
                        for (int bone = 0; bone < poseBones.Length; bone++)
                            if (poseBones[bone] != transform)
                                poseBones[bone].SetLocalPositionAndRotation(safePositions[bone], safeRotations[bone]);
                        for (int point = 0; point < attackPoints.Length; point++)
                            if (attackPoints[point]) previousPoints[point] = attackPoints[point].position;
                        ClearBeam();
                        FinishAction();
                        Play("idle", true, 0f);
                        nextAttack = Time.time + .75f;
                        return;
                    }
                    if (i > 0 && activity == Activity.Swipe && !swipeHit && !clawHit && travel.sqrMagnitude >= .0001f &&
                        Time.time >= eventAt - .25f && Time.time <= eventAt + .25f &&
                        Trace(from, travel.normalized, travel.magnitude, .16f, out var hit))
                        clawHit = hit.collider;
                }
                if (clawHit) swipeHit = Damage(clawHit, SwipeDamage, DamageType.Crush);
            }

            if (activity is not (Activity.Swipe or Activity.EyeBlast))
            {
                for (int i = 0; i < poseBones.Length; i++)
                {
                    safePositions[i] = poseBones[i].localPosition;
                    safeRotations[i] = poseBones[i].localRotation;
                }
                hasSafePose = true;
            }
            for (int i = 0; i < attackPoints.Length; i++)
                if (attackPoints[i]) previousPoints[i] = attackPoints[i].position;
        }

        private bool HitsWall(Vector3 start, Vector3 end)
        {
            Vector3 delta = end - start;
            return delta.sqrMagnitude >= .0001f && Trace(start, delta.normalized, delta.magnitude, .16f, out _, wallsOnly: true);
        }

        private void HandleAnimEvent()
        {
            switch (activity)
            {
                case Activity.EyeBlast: ShootBeam(); break;
                case Activity.Swipe: HitGround(); break;
            }
        }

        private void HitGround()
        {
            PlayVoice("clang" + Random.Range(1, 4), Random.Range(.95f, 1.05f));
            if (swipeHit || (!possessedAttackPoint.HasValue && !Hostile(enemy))) return;
            Vector3 target = possessedAttackPoint ?? AimAt(enemy);
            if (attackPoints == null) return;
            foreach (var claw in attackPoints)
            {
                if (!claw || claw == eye) continue;
                Vector3 reach = target - claw.position;
                if (reach.sqrMagnitude > 2.25f || (target - EyePosition()).sqrMagnitude > BeamRange * BeamRange)
                    continue;
                if (Trace(claw.position, reach.normalized, reach.magnitude, .24f, out var hit))
                {
                    if (Damage(hit.collider, SwipeDamage, DamageType.Crush)) { swipeHit = true; return; }
                }
                else if (!possessedAttackPoint.HasValue && CanSee(enemy))
                {
                    swipeHit = DamageTarget(enemy, SwipeDamage, DamageType.Crush);
                    if (swipeHit) return;
                }
            }
        }

        private Vector3? possessedAttackPoint;
        protected internal override bool UsesNativePossessedGait => true;
        protected internal override float PossessedAttackInterval => BeamInterval;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            if (Time.time < actionEnd || Time.time < nextAttack || Time.time - lastEventTime < BeamInterval) return true;
            StartAction(Activity.EyeBlast, "eyeblast", EyeBlastTime, EyeBlastShoot);
            possessedAttackPoint = PossessionAimPoint(aim, BeamRange);
            PlayVoice("pit_worm_attack_eyeblast");
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (Time.time >= actionEnd && Time.time >= nextAttack)
            {
                StartSwipe(Mathf.DeltaAngle(spawnYaw, Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg));
                possessedAttackPoint = PossessionAimPoint(aim, ClawReach);
            }
            return true;
        }

        private void ShootBeam()
        {
            if (Time.time - lastEventTime < BeamInterval) return;
            if (possessedAttackPoint.HasValue) ShootBeamAt(possessedAttackPoint.Value);
            else if (Hostile(enemy) && CanSee(enemy)) ShootBeamAt(AimAt(enemy));
        }

        private void ShootBeamAt(Vector3 point)
        {
            lastEventTime = Time.time;
            lockYaw = true;
            beamDirection = headYaw > 0f ? -1f : 1f;
            beamOffset = -beamDirection * BeamOffset;
            beamTarget = point;

            ClearBeam();
            if (beamMaterial) beam = GoldSrcVisualEffects.RuntimeBeam.Create(transform, beamMaterial);
            eyeGlow = MakeEyeGlow();
            beamExpire = Time.time + BeamLife;
            nextBeamTick = Time.time + BeamTick;
            UpdateBeam();
            PlayVoice("pit_worm_attack_eyeblast_impact", Random.Range(.95f, 1.05f));
        }

        private void UpdateBeam()
        {
            Vector3 origin = EyePosition();
            Vector3 aim = (beamTarget - origin).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, aim).normalized;
            Vector3 delta = aim * BeamRange + side * beamOffset;
            Vector3 end = origin + delta;
            bool blocked = Trace(origin, delta.normalized, delta.magnitude, 0f, out var hit);
            if (blocked) end = hit.point;
            if (!blocked || !Damage(hit.collider, BeamDamage, DamageType.EnergyBeam))
            {
                if (Hostile(enemy) && RetroPlayerTargets.IsPlayer(enemy))
                {
                    Vector3 target = AimAt(enemy);
                    Vector3 segment = end - origin;
                    float along = Vector3.Dot(target - origin, segment) / Mathf.Max(segment.sqrMagnitude, .0001f);
                    if (along >= 0f && along <= 1f && (origin + segment * along - target).sqrMagnitude < .35f * .35f &&
                        CanSee(enemy))
                        DamageTarget(enemy, BeamDamage, DamageType.EnergyBeam);
                }
                if (blocked && Mathf.Approximately(nextBeamTick, lastEventTime + BeamTick))
                    DecalSystem.Project(hit, "gunshot" + Random.Range(1, 6), 16f * Unit);
            }
            if (beam) beam.Configure(origin, end, BeamWidth, 0f, BeamColour, startEnt: eye);
        }

        private bool Damage(Collider collider, float amount, DamageType type)
        {
            return DamageTarget(AGrunt.HitTarget(collider), amount, type) ||
                (GameBindings.IsPlayer(collider.gameObject) &&
                 RetroPlayerTargets.DamageHit(collider, amount, type, Attacker));
        }

        private static bool DamageTarget(Transform target, float amount, DamageType type)
        {
            if (!Hostile(target)) return false;
            if (target.TryGetComponent<GNPC>(out var npc)) npc.TakeDamage(amount, type, Attacker);
            else if (target == GlobalGorillaTransform) GTHealth.Instance.Damage(amount, type, Attacker);
            else return RetroPlayerTargets.DamageRemote(target, amount, Attacker);
            return true;
        }

        private static Mesh quad;

        private static Mesh Quad()
        {
            if (quad) return quad;
            quad = new Mesh { name = "PitwormSpriteQuad" };
            quad.SetVertices(new System.Collections.Generic.List<Vector3>
            {
                new(-.5f, -.5f, 0f), new(-.5f, .5f, 0f), new(.5f, .5f, 0f), new(.5f, -.5f, 0f)
            });
            quad.SetUVs(0, new System.Collections.Generic.List<Vector2>
            {
                new(0f, 0f), new(0f, 1f), new(1f, 1f), new(1f, 0f)
            });
            quad.SetColors(new System.Collections.Generic.List<Color>
            {
                Color.white, Color.white, Color.white, Color.white
            });
            quad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            quad.RecalculateBounds();
            return quad;
        }

        private GameObject MakeEyeGlow()
        {
            if (!glowMaterial) return null;
            var obj = new GameObject("PitwormEyeGlow");
            var anchor = eye ? eye : transform;
            obj.transform.SetParent(anchor, false);
            obj.transform.localPosition = Vector3.zero;
            var parentScale = anchor.lossyScale;
            float divisor = Mathf.Max(.0001f, Mathf.Max(parentScale.x, Mathf.Max(parentScale.y, parentScale.z)));
            obj.transform.localScale = Vector3.one * (60f * Unit / divisor);
            obj.AddComponent<MeshFilter>().sharedMesh = Quad();
            var renderer = obj.AddComponent<MeshRenderer>();
            var tinted = new Material(glowMaterial);
            tinted.SetColor("_Tint", (Color)BeamColour * 3f);
            renderer.sharedMaterial = tinted;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            obj.AddComponent<Billboard>();
            return obj;
        }

        private void ClearBeam()
        {
            if (beam != null) Destroy(beam.gameObject);
            beam = null;
            beamExpire = 0f;
            if (eyeGlow) Destroy(eyeGlow);
            eyeGlow = null;
        }

        private void StartAction(Activity next, string clip, float duration, float impact = -1f)
        {
            if (beamExpire > 0f) ClearBeam();
            activity = next;
            possessedAttackPoint = null;
            actionEnd = Time.time + duration;
            eventPending = impact >= 0f;
            eventAt = Time.time + impact * duration;
            swipeHit = false;
            lockYaw = false;
            Play(clip, true);
        }

        private void FinishAction()
        {
            if (actionEnd <= 0f) return;
            eventPending = false;
            possessedAttackPoint = null;
            actionEnd = 0f;
            if (activity is Activity.Swipe or Activity.EyeBlast) nextAttack = Time.time + .25f;
            lockYaw = false;
            activity = Activity.Idle;
            Play("idle");
        }

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0f || IsDead || CurrentHealth <= 0f) return;
            if (!canThink || actionEnd > Time.time || damage < 15f) return;
            StartAction(Activity.Flinch, Random.value < .5f ? "flinch1" : "flinch2", FlinchTime);
        }

        protected override void OnDie()
        {
            ClearBeam();
            activity = Activity.Dead;
            eventPending = false;
            Play("death", true);
            actionEnd = Time.time + DeathTime;
        }

        public override void HandleForceChangeState(string newState)
        {
            if (IsDead || !Enum.TryParse<Activity>(newState, true, out var next)) return;
            switch (next)
            {
                case Activity.Idle: FinishAction(); break;
                case Activity.Scream: StartAction(next, "scream", ScreamTime); break;
                case Activity.EyeBlast:
                    StartAction(next, "eyeblast", EyeBlastTime, EyeBlastShoot);
                    PlayVoice("pit_worm_attack_eyeblast");
                    break;
                case Activity.Swipe:
                    Vector3 delta = enemy ? AimAt(enemy) - transform.position : transform.forward;
                    StartSwipe(Mathf.DeltaAngle(spawnYaw, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg));
                    break;
                case Activity.Flinch: StartAction(next, "flinch1", FlinchTime); break;
            }
        }

        protected override void HandleStateChange() => Play("idle");

        private void Play(string clip, bool restart = false, float blend = .15f)
        {
            if (!animator) return;
            if (!restart && clip == sequence) return;
            sequence = clip;
            animator.CrossFadeInFixedTime("Base Layer." + clip, blend, 0, 0f);
        }

        internal void PlayVoice(string name, float pitch = 1f)
        {
            var clip = Plugin.Instance.LoadAsset<AudioClip>(AudioPath + name + ".wav");
            if (!voice || !clip) return;
            voice.pitch = pitch;
            voice.PlayOneShot(clip);
        }

        internal static float ScriptDuration(string clip, float importedDuration) => clip.ToLowerInvariant() switch
        {
            "idle" => IdleTime,
            "idle2" => Idle2Time,
            "attack" => AttackTime,
            "attacklow" => AttackLowTime,
            "scream" => ScreamTime,
            "doorclaw1" => DoorClawTime,
            "doorclaw2" => DoorClawTime,
            "doorclaw3" => DoorClaw3Time,
            "eyeblast" => EyeBlastTime,
            "platclaw1" => PlatClaw1Time,
            "platclaw2" => PlatClaw2Time,
            "flinch1" => FlinchTime,
            "flinch2" => FlinchTime,
            "death" => DeathTime,
            _ => importedDuration
        };

        internal static bool LoopingSequence(string clip) => clip.ToLowerInvariant() is "idle" or "idle2";
    }
}
