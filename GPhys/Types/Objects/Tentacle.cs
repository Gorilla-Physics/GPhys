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
using GPhys.Types.Objects.Insect;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;
using System.Globalization;
using GPhys.PhysNetwork;
using DamageType = GPhys.Types.GTHealth.DamageType;

namespace GPhys.Types.Objects
{
    public sealed class Tentacle : GNPC
    {
        private const float MaxYaw = 65f;
        private ASOPM audioMonitor;
        private Vector3 queuedSoundPosition, lastSoundPosition;
        private float queuedSoundDistance = float.PositiveInfinity;
        private float lastSoundTime = float.NegativeInfinity;
        private float soundYaw, soundHeight;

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
                source.GetComponentInParent<Tentacle>() != null)
                return;
            float distance = Vector3.Distance(source.transform.position, transform.position);
            if (source.volume * volume * source.spatialBlend / (1f + distance * .12f) < .04f) return;
            QueueSound(source.transform.position, Mathf.Min(source.maxDistance, HearingRadius));
        }

        private void OnLocalPlayerNoise(Vector3 position) => QueueSound(position, HearingRadius);

        private void QueueSound(Vector3 position, float range)
        {
            if (isDead || !canThink || !isActiveAndEnabled || recovering || forcedRetraction) return;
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
            if (!forcedRetraction && !recovering) HearSound(queuedSoundPosition);
            queuedSoundDistance = float.PositiveInfinity;
        }

        public void HearSound(Vector3 position)
        {
            if (isDead || forcedRetraction || recovering ||
                (position - transform.position).sqrMagnitude > HearingRadius * HearingRadius)
                return;

            Vector3 direction = position - transform.position;
            soundHeight = Mathf.Clamp(transform.InverseTransformVector(direction).y, 0f, HighestPose);
            float elapsed = Time.time - lastSoundTime;
            if (elapsed > .001f && elapsed < .5f)
                direction += (position - lastSoundPosition) / elapsed;
            lastSoundTime = Time.time;
            lastSoundPosition = position;
            if (direction.x * direction.x + direction.z * direction.z > .0001f)
                soundYaw = Mathf.DeltaAngle(spawnYaw, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg);
            heardUntil = Time.time + Random.Range(5f, 10f);
        }

        private void UpdateFacing()
        {
            float offset = soundYaw;
            if (recovering || forcedRetraction || !emerged || scriptedClip != null || state is State.Scripted or State.Dying)
                offset = 0f;
            else if (engineMode)
                offset = rearPose == 2 ? 180f : 0f;
            else if (rearPose == 2 || activeClip == "HeightRear")
            {
                if (offset != 0f && Mathf.Abs(offset) < MaxYaw)
                    offset = Mathf.Sign(offset) * MaxYaw;
            }
            else
                offset = Mathf.Clamp(offset, -MaxYaw, MaxYaw);

            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, spawnYaw + offset,
                (engineMode ? 48f : 36f) * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private const float ClawContactRadius = .13f;

        private static readonly Vector3[] ClawEdge =
        {
            new Vector3(.00710f, .00941f, -.00336f),
            new Vector3(.00829f, .01418f, .00019f),
            new Vector3(.01086f, .02095f, .00025f),
            new Vector3(.01468f, .02527f, .00027f),
            new Vector3(.02001f, .02862f, .00029f)
        };

        private bool ApplyClawDamage(Transform claw, float damage)
        {
            Vector3 previous = claw.TransformPoint(ClawEdge[0]);
            for (int index = 1; index < ClawEdge.Length; index++)
            {
                Vector3 point = claw.TransformPoint(ClawEdge[index]);
                if (ApplyCapsuleDamage(previous, point, ClawContactRadius, damage)) return true;
                previous = point;
            }
            return false;
        }

        private const float HearingRadius = 26f;
        private const string HeightMove = "HeightMove";
        private const string HeightIdle = "HeightIdle";
        private const string RiseClip = "rise_to_Temp1";
        private const string PitIdle = "Pit_Idle";
        private const string ClipPrefix = "tentacle2.qc_skeleton_";
        private static readonly int HeightMoveState = Animator.StringToHash("Base Layer." + HeightMove);
        private static readonly int HeightIdleState = Animator.StringToHash("Base Layer." + HeightIdle);
        private static readonly int LowerIntoPitState = Animator.StringToHash("Base Layer." + RiseClip + "_Reverse");
        private static readonly int TapReach = Animator.StringToHash("TapReach");
        private static readonly int TentacleHeight = Animator.StringToHash("TentacleHeight");
        private const float HighestPose = 12.28f;
        private const float HeightSpeed = 12f;
        private const float HeightResponse = 6.5f;
        private const float HeightMovePlaybackSpeed = .65f;
        private const float HeightMoveFade = .35f;

        private enum State { Pit, Rising, Lowering, Moving, Idle, Striking, Tapping, Rear, Engine, Scripted, Retreating, Dying }
        public override string NpcClass => "Xen-DangerousAll";
        private readonly Dictionary<string, float> lengths = new Dictionary<string, float>(StringComparer.Ordinal);
        private Animator animator;
        private CapsuleCollider[] hitboxes;
        private State state;
        private int rearPose;
        private float spawnYaw, clipEnd, heardUntil;
        private float riseHeight, aimHeight, desiredHeight, animationHeight;
        private bool emerged, inEngine, engineMode, forcedRetraction, recovering, deathStarted, blendReady;
        private string scriptedClip, activeClip;
        private int activeState;

        protected override void InitializeGNPC()
        {
            maxHealth = 75f;
            deathCreatesRagdoll = false;
            animator = GetComponentInChildren<Animator>();
            hitboxes = GetComponentsInChildren<CapsuleCollider>().OrderBy(collider => collider.name, StringComparer.Ordinal).ToArray();
            SnapToGround();
            spawnYaw = transform.eulerAngles.y;
            InitializeSounds();
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                {
                    string name = clip.name;
                    if (name.StartsWith(ClipPrefix, StringComparison.Ordinal) && name.EndsWith("Action", StringComparison.Ordinal))
                        name = name.Substring(ClipPrefix.Length, name.Length - ClipPrefix.Length - "Action".Length);
                    if (name == RiseClip) riseAnimation = clip;
                    lengths[name] = clip.length;
                }
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                animator.gameObject.AddComponent<TentacleAnimationEvents>().Owner = this;
                var height = animator.parameters.FirstOrDefault(parameter => parameter.nameHash == TentacleHeight);
                blendReady = height != null;
                if (blendReady)
                {
                    riseHeight = desiredHeight = aimHeight = animationHeight = height.defaultFloat;
                    lengths["HeightStrike"] = lengths["AimedFloor_Strike"];
                    lengths["HeightTap"] = LongestClip("_Tap_blend01");
                    lengths["HeightRotate"] = LongestClip("_Rotate");
                    lengths["HeightRear"] = LongestClip("_Rear");
                    lengths["HeightFidget"] = LongestClip("_Fidget_Shake");
                    lengths[HeightIdle] = lengths["Floor_Idle"];
                    lengths["HeightRearIdle"] = lengths["Floor_Rear_Idle"];
                }
            }
            InitializeMotionRig();
            SubscribeToSounds();
            Play(State.Pit, PitIdle, loop: true);
            base.InitializeGNPC();
        }

        private float LongestClip(string suffix) => lengths.Where(pair => pair.Key.EndsWith(suffix, StringComparison.Ordinal))
            .Select(pair => pair.Value).DefaultIfEmpty(1f).Max();

        private void SnapToGround()
        {
            Physics.SyncTransforms();
            var hits = Physics.RaycastAll(transform.position + Vector3.up * .4f, Vector3.down, 8f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float distance = float.PositiveInfinity;
            Vector3 position = transform.position;
            foreach (var hit in hits)
            {
                if (hit.distance >= distance || hit.normal.y < .55f || hit.collider.transform.IsChildOf(transform) ||
                    hit.collider.attachedRigidbody != null || AGrunt.HitTarget(hit.collider) != null)
                    continue;
                distance = hit.distance;
                position.y = hit.point.y;
            }
            transform.position = position;
        }

        public override Vector3 WorldSpaceCenter() => hitboxes != null && hitboxes.Length > 0 ? hitboxes[hitboxes.Length - 1].bounds.center : transform.position;
        public override Vector3 EyePosition() => WorldSpaceCenter();
        public override Transform Look() => null;
        public override bool CanSee(Transform target) => false;

        protected override void Think()
        {
            SetNextThink(.1f);
            if (!blendReady) return;
            ProcessHeardSound();
            if (WaitingForBuriedPose()) return;
            if (CanFollowSoundHeight && UsesSoundTempo && Mathf.Abs(desiredHeight - soundHeight) > .1f)
            {
                desiredHeight = soundHeight;
                if (MoveToAimPose(.18f)) return;
            }
            if (SequenceIsPlaying()) return;

            if (recovering)
            {
                if (Retract(State.Retreating)) return;
                Play(State.Pit, PitIdle, loop: true);
                Heal(maxHealth);
                recovering = false;
                heardUntil = 0f;
                lastSoundTime = float.NegativeInfinity;
                soundYaw = 0f;
                return;
            }

            if (!engineMode && forcedRetraction)
            {
                if (Retract(State.Lowering)) return;
                forcedRetraction = false;
                Play(State.Pit, PitIdle, loop: true);
                return;
            }

            bool hearing = Time.time < heardUntil;
            if (!emerged)
            {
                if (!hearing && !engineMode && scriptedClip == null) return;
                emerged = true;
                aimHeight = desiredHeight = animationHeight = riseHeight;
                animator.SetFloat(TentacleHeight, animationHeight);
                Sound(moveSounds, .8f);
                Play(State.Rising, RiseClip, speed: 1.2f);
                return;
            }

            if (engineMode) { RunEngine(); return; }
            if (LeaveEngine(State.Lowering)) return;

            if (scriptedClip != null)
            {
                desiredHeight = scriptedClip == "Lev1_Door_reach" ? riseHeight : 0f;
                if (StepRear(0) || MoveToAimPose()) return;
                string clip = scriptedClip;
                scriptedClip = null;
                Play(State.Scripted, clip);
                return;
            }

            if (hearing)
                ReactToSound();
            else
                IdleAtHeight();
        }

        private bool CanFollowSoundHeight => emerged && !recovering && !forcedRetraction && !engineMode &&
            scriptedClip == null && Time.time < heardUntil;

        private bool MoveToAimPose(float heightTolerance = .65f)
        {
            if (Mathf.Abs(aimHeight - desiredHeight) < heightTolerance) return false;
            PlayHeightMove(State.Moving);
            return true;
        }

        private bool SequenceIsPlaying()
        {
            if (!UsesSoundTempo) return Time.time < clipEnd;
            if (animator.IsInTransition(0)) return true;
            var motion = animator.GetCurrentAnimatorStateInfo(0);
            return motion.fullPathHash == activeState ? motion.normalizedTime < 1f : Time.time < clipEnd;
        }

        private void PlayHeightMove(State next)
        {
            string motion = rearPose == 2 ? "HeightRearIdle" : HeightMove;
            if (state == next && activeClip == motion) return;
            Sound(moveSounds, .45f);
            Play(next, motion, speed: HeightMovePlaybackSpeed, loop: true);
        }

        private void ContinueHeightMove()
        {
            if (activeClip != HeightMove || animator.IsInTransition(0)) return;
            var motion = animator.GetCurrentAnimatorStateInfo(0);
            if (motion.fullPathHash == HeightMoveState && !motion.loop && motion.normalizedTime >= .72f)
                animator.CrossFadeInFixedTime(HeightIdleState, HeightMoveFade, 0, 0f);
            else if (motion.fullPathHash == HeightIdleState)
                animator.CrossFadeInFixedTime(HeightMoveState, HeightMoveFade, 0, 0f);
        }

        private void RunEngine()
        {
            if (!inEngine)
            {
                desiredHeight = HighestPose;
                if (MoveToAimPose() || StepRear(2)) return;
                inEngine = true;
                Play(State.Rising, "Lev3_to_Engine");
                return;
            }
            string clip = Random.value < .45f ? "Engine_Idle" :
                Random.value < .5f ? "Engine_Sway" : Random.value < .5f ? "Engine_Bob" : "Engine_Swat";
            Play(State.Engine, clip);
        }

        private bool LeaveEngine(State next)
        {
            if (!inEngine) return false;
            inEngine = false;
            rearPose = 2;
            Play(next, "Lev3_to_Engine", reverse: true);
            return true;
        }

        private bool Retract(State next)
        {
            if (LeaveEngine(next) || StepRear(0, next)) return true;
            if (!emerged) return false;
            desiredHeight = riseHeight;
            if (Mathf.Abs(aimHeight - riseHeight) > .25f)
            {
                PlayHeightMove(next);
                return true;
            }
            emerged = false;
            if (riseAnimation != null && motionRig.Length > 0)
                BeginLowering(next);
            else
                Play(next, RiseClip, reverse: true);
            return true;
        }

        private bool WaitingForBuriedPose()
        {
            if (loweringStarted >= 0f) return true;
            if (emerged || activeClip != RiseClip || !animator.HasState(0, LowerIntoPitState)) return false;
            var motion = animator.GetCurrentAnimatorStateInfo(0);
            return motion.fullPathHash != LowerIntoPitState || motion.normalizedTime < 1f;
        }

        private bool StepRear(int target, State nextState = State.Rear)
        {
            if (rearPose == target || !emerged || inEngine) return false;
            int next = rearPose + (target > rearPose ? 1 : -1);
            string clip = Mathf.Min(rearPose, next) == 0 ? "HeightRotate" : "HeightRear";
            Play(nextState, clip, reverse: next < rearPose);
            rearPose = next;
            return true;
        }

        private void Play(State next, string clip, bool reverse = false, float speed = 1f, bool loop = false)
        {
            state = next;
            HandleStateChange();
            activeClip = clip;
            float length = 0f;
            if (!loop && !lengths.TryGetValue(clip, out length) && !lengths.TryGetValue(clip + "_blend01", out length))
            {
                clipEnd = Time.time + .25f;
                return;
            }
            int hash = Animator.StringToHash("Base Layer." + clip + (reverse ? "_Reverse" : ""));
            activeState = hash;
            playbackVariation = UsesSoundTempo ? Random.Range(-.2f, .2f) : 0f;
            animator.speed = UsesSoundTempo ? SoundTempo() : speed;
            if (clip == PitIdle)
                animator.Play(hash, 0, 0f);
            else
                animator.CrossFadeInFixedTime(hash, clip is HeightMove or HeightIdle ? .25f : .14f, 0, 0f);
            clipEnd = loop ? 0f : Time.time + length / speed;
        }

        protected override void Update()
        {
            base.Update();
            RestoreMotionPose();
            if (blendReady)
            {
                if (state == State.Moving && CanFollowSoundHeight)
                    desiredHeight = soundHeight;
                float gap = Mathf.Abs(desiredHeight - aimHeight);
                float easedStep = gap * (1f - Mathf.Exp(-HeightResponse * Time.deltaTime));
                float heightStep = Mathf.Clamp(easedStep, .05f * Time.deltaTime, HeightSpeed * Time.deltaTime);
                aimHeight = Mathf.MoveTowards(aimHeight, desiredHeight, heightStep);
                animationHeight = Mathf.MoveTowards(animationHeight, aimHeight, HeightSpeed * Time.deltaTime);
                animator.SetFloat(TentacleHeight, animationHeight);
                if (UsesSoundTempo) animator.speed = SoundTempo();
                ContinueHeightMove();
            }
            UpdateFacing();
            if (isDead && !deathStarted && Time.time >= clipEnd && !WaitingForBuriedPose()) FinishDeath();
        }

        private void LateUpdate()
        {
            if (UpdateLoweringPose()) return;
            SmoothMovementPose();
            if ((!canThink && !isBeingMindControlled) || isDead || !emerged) return;
            if (state == State.Engine && !contactWindow) return;
            ApplyContactDamage();
        }

        public override string GetCurrentState() => state.ToString();

        public override void HandleForceChangeState(string newState)
        {
            if (isDead || string.IsNullOrWhiteSpace(newState)) return;
            switch (newState.ToLowerInvariant())
            {
                case "engine":
                    engineMode = true;
                    forcedRetraction = false;
                    scriptedClip = null;
                    break;
                case "retract":
                case "pit":
                    engineMode = false;
                    forcedRetraction = true;
                    scriptedClip = null;
                    heardUntil = soundYaw = 0f;
                    lastSoundTime = float.NegativeInfinity;
                    queuedSoundDistance = float.PositiveInfinity;
                    break;
                case "grab":
                    engineMode = forcedRetraction = false;
                    scriptedClip = "tentacle_grab";
                    HearSound(transform.position + transform.forward * 3f);
                    break;
                case "door":
                    engineMode = forcedRetraction = false;
                    scriptedClip = "Lev1_Door_reach";
                    HearSound(transform.position + transform.forward * 3f + Vector3.up * 5f);
                    break;
            }
        }

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0f || engineMode || currentHealth > 1f) return;
            // combat forces a retreat. the engine encounter can still end in death
            Heal(1f - currentHealth);
            recovering = true;
        }

        protected override void OnDie()
        {
            foreach (var hitbox in hitboxes) hitbox.enabled = false;
            Sound(deathSounds, 1f);
            state = State.Dying;
            HandleStateChange();
            UnsubscribeFromSounds();
            if (inEngine)
            {
                deathStarted = true;
                Play(State.Dying, "Engine_death" + Random.Range(1, 4));
                Destroy(gameObject, Mathf.Max(.1f, clipEnd - Time.time));
            }
            else
                FinishDeath();
        }

        private void FinishDeath()
        {
            if (Retract(State.Dying)) return;
            deathStarted = true;
            Destroy(gameObject);
        }

        protected override void OnDestroy()
        {
            UnsubscribeFromSounds();
            base.OnDestroy();
        }

        private const string AudioRoot = "assets/bundledassets/gphys/audio/tentacle/";
        private const string Attacker = "Tentacle";
        private AudioSource voice;
        private AudioSource impactAudio;
        private AudioClip[] moveSounds, searchSounds, roarSounds, strikeSounds, songSounds, deathSounds;
        private readonly Collider[] contacts = new Collider[32];
        private float nextContact;
        private bool strikeSoundPlayed;
        private bool contactWindow;
        private int ricochetFrame = -1;
        private int eventMask;

        private void InitializeSounds()
        {
            voice = GetComponent<AudioSource>();
            if (voice == null) voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.minDistance = 2.5f;
            voice.maxDistance = 40f;
            AudioClip[] Load(params string[] clips) => clips.Select(clip =>
                Plugin.Instance.LoadAsset<AudioClip>(AudioRoot + "te_" + clip + ".wav")).Where(clip => clip != null).ToArray();
            moveSounds = Load("move1", "move2");
            searchSounds = Load("search1", "search2");
            roarSounds = Load("roar1", "roar2");
            strikeSounds = Load("strike1", "strike2");
            songSounds = Load("sing1", "sing2");
            deathSounds = Load("death2");
            var emitter = new GameObject("Tentacle impact audio");
            emitter.transform.SetParent(transform, false);
            impactAudio = emitter.AddComponent<AudioSource>();
            impactAudio.playOnAwake = false;
            impactAudio.spatialBlend = voice.spatialBlend;
            impactAudio.minDistance = voice.minDistance;
            impactAudio.maxDistance = voice.maxDistance;
        }

        private void Sound(AudioClip[] clips, float volume)
        {
            if (voice != null && clips != null && clips.Length > 0)
                voice.PlayOneShot(clips[Random.Range(0, clips.Length)], volume);
        }

        protected override void HandleStateChange()
        {
            contactWindow = false;
            eventMask = 0;
            strikeSoundPlayed = false;
        }

        internal void HandleAnimationEvent(AnimationEvent evt)
        {
            if (isDead || !canThink || evt.animatorStateInfo.fullPathHash != activeState ||
                state is not (State.Tapping or State.Engine))
                return;
            int key = evt.intParameter * 6 + Mathf.RoundToInt(evt.time * 4f);
            int flag = 1 << key;
            if ((eventMask & flag) != 0) return;
            eventMask |= flag;
            switch (evt.intParameter)
            {
                case 1: contactWindow = true; break;
                case 2: contactWindow = false; break;
                case 3: PlayImpact(1f); break;
                case 4: PlayImpact(Random.Range(.3f, .5f)); break;
            }
        }

        private void PlayImpact(float volume)
        {
            if (strikeSounds.Length == 0) return;
            impactAudio.transform.position = WorldSpaceCenter();
            impactAudio.volume = voice.volume;
            impactAudio.PlayOneShot(strikeSounds[Random.Range(0, strikeSounds.Length)], volume);
        }

        private void ApplyContactDamage()
        {
            float tipDamage = state == State.Tapping ? 25f : 20f;
            var motion = animator.GetCurrentAnimatorStateInfo(0);
            if (state == State.Striking && motion.fullPathHash == activeState)
            {
                float phase = motion.normalizedTime;
                if (!strikeSoundPlayed && phase >= .57f)
                {
                    strikeSoundPlayed = true;
                    PlayImpact(1f);
                }
                if (phase >= .45f)
                    tipDamage = phase < .75f ? 200f : 25f;
            }
            else if (state == State.Engine) tipDamage = 200f;

            if (hitboxes.Length == 0 || Time.time < nextContact) return;
            Physics.SyncTransforms();
            if (hitboxes[^1].enabled && ApplyClawDamage(hitboxes[^1].transform, tipDamage)) return;
            for (int index = hitboxes.Length - 1; index >= 0; index--)
            {
                var bone = hitboxes[index];
                if (!bone.enabled) continue;
                Transform space = bone.transform;
                Vector3 scale = space.lossyScale;
                Vector3 axis = bone.direction == 0 ? space.right : bone.direction == 1 ? space.up : space.forward;
                float lengthScale = Mathf.Abs(scale[bone.direction]);
                float radius = bone.radius * Mathf.Max(Mathf.Abs(scale[(bone.direction + 1) % 3]), Mathf.Abs(scale[(bone.direction + 2) % 3]));
                Vector3 center = space.TransformPoint(bone.center);
                if (center.y + radius < transform.position.y) continue;
                Vector3 half = axis * Mathf.Max(0f, bone.height * lengthScale * .5f - radius);
                if (ApplyCapsuleDamage(center - half, center + half, radius, index >= hitboxes.Length - 3 ? tipDamage : 20f))
                    return;
            }
        }

        private bool ApplyCapsuleDamage(Vector3 start, Vector3 end, float radius, float damage)
        {
            if (Mathf.Max(start.y, end.y) + radius < transform.position.y) return false;
            int count = Physics.OverlapCapsuleNonAlloc(start, end, radius, contacts, ~0, QueryTriggerInteraction.Collide);
            var found = contacts;
            if (count == contacts.Length)
            {
                found = Physics.OverlapCapsule(start, end, radius, ~0, QueryTriggerInteraction.Collide);
                count = found.Length;
            }
            for (int i = 0; i < count; i++)
            {
                var contact = found[i];
                Transform target = AGrunt.HitTarget(contact);
                if (!AGrunt.IsAlive(target) || target.GetComponentInParent<Tentacle>() != null) continue;
                Vector3 point = contact.ClosestPoint((start + end) * .5f);
                Vector3 origin = transform.position;
                origin.y = Mathf.Max(origin.y + .05f, point.y);
                Vector3 direction = point - origin;
                float distance = direction.magnitude;
                if (distance > .05f && WorldClearDistance(origin, direction / distance, distance) < distance - .02f)
                    continue;
                DamageActor(target, damage);
                nextContact = Time.time + .5f;
                return true;
            }
            return false;
        }

        private void DamageActor(Transform target, float damage)
        {
            if (target.TryGetComponent<GNPC>(out var npc))
                npc.TakeDamage(damage, DamageType.Crush, Attacker);
            else if (target == GlobalGorillaTransform)
                GTHealth.Instance?.Damage(damage, DamageType.Crush, Attacker);
            else RetroPlayerTargets.DamageRemote(target, damage, Attacker, this, DamageType.Crush);
        }

        public override bool DeflectProjectiles() => !isDead;
        public override bool CanTakeDamageOfType(DamageType type) => type is DamageType.Blast or DamageType.Burn;
        public override void TakeDamage(float damage) { }
        public override bool CanBleed => false;
        public override void OnBleedEffect(Vector3 hit, float size = 1f) { }

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal)
        {
            if (isDead) return;
            if (CanTakeDamageOfType(type))
            {
                HearSound(point);
                base.TakeDamage(damage, type);
            }
            else if (ricochetFrame != Time.frameCount)
            {
                ricochetFrame = Time.frameCount;
                Usings.SpawnRic(point, normal.sqrMagnitude > .001f ? Quaternion.LookRotation(-normal) : Quaternion.identity);
            }
        }

        internal void ApplyReplicatedDamage(float damage, string attacker)
        {
            lastAttacker = attacker;
            base.TakeDamage(damage);
        }

        internal bool IsNearHitbox(Vector3 point, float distance)
        {
            if (hitboxes == null || isDead) return false;
            return hitboxes.Any(bone => bone.enabled && (bone.ClosestPoint(point) - point).sqrMagnitude <= distance * distance);
        }

        private const float LoweringEntryBlend = .22f;
        private const float RigResponse = 8f;
        private static readonly int PitIdleState = Animator.StringToHash("Base Layer." + PitIdle);
        private Transform[] motionRig = Array.Empty<Transform>();
        private RigPose[] rawRigPose, displayedRigPose, loweringEntry;
        private AnimationClip riseAnimation;
        private float loweringStarted = -1f;
        private float movementSmoothing;
        private bool restoreRigPose;

        private readonly struct RigPose
        {
            private readonly Vector3 position;
            private readonly Quaternion rotation;
            private readonly Vector3 scale;

            public RigPose(Transform bone) : this(bone.localPosition, bone.localRotation, bone.localScale) { }

            private RigPose(Vector3 position, Quaternion rotation, Vector3 scale)
            {
                this.position = position;
                this.rotation = rotation;
                this.scale = scale;
            }

            public void Apply(Transform bone)
            {
                bone.SetLocalPositionAndRotation(position, rotation);
                bone.localScale = scale;
            }

            public static RigPose Blend(RigPose from, RigPose to, float weight) =>
                new RigPose(Vector3.Lerp(from.position, to.position, weight), Quaternion.Slerp(from.rotation, to.rotation, weight),
                    Vector3.Lerp(from.scale, to.scale, weight));
        }

        private void InitializeMotionRig()
        {
            if (animator == null) return;
            motionRig = animator.GetComponentsInChildren<Transform>(true).Where(bone => bone != transform).ToArray();
            rawRigPose = new RigPose[motionRig.Length];
            displayedRigPose = new RigPose[motionRig.Length];
            loweringEntry = new RigPose[motionRig.Length];
        }

        private void SaveMotionPose()
        {
            for (int i = 0; i < motionRig.Length; i++) rawRigPose[i] = new RigPose(motionRig[i]);
            restoreRigPose = true;
        }

        private void RestoreMotionPose()
        {
            if (!restoreRigPose) return;
            for (int i = 0; i < motionRig.Length; i++) rawRigPose[i].Apply(motionRig[i]);
            restoreRigPose = false;
        }

        private void SmoothMovementPose()
        {
            float previous = movementSmoothing;
            movementSmoothing = Mathf.MoveTowards(previous, activeClip == HeightMove || state == State.Moving ? 1f : 0f, 6f * Time.deltaTime);
            if (movementSmoothing <= 0f) return;

            SaveMotionPose();
            float follow = 1f - Mathf.Exp(-RigResponse * Time.deltaTime);
            for (int i = 0; i < motionRig.Length; i++)
            {
                RigPose evaluated = rawRigPose[i];
                RigPose last = previous > 0f ? displayedRigPose[i] : evaluated;
                RigPose filtered = RigPose.Blend(last, evaluated, follow);
                displayedRigPose[i] = RigPose.Blend(evaluated, filtered, movementSmoothing);
                displayedRigPose[i].Apply(motionRig[i]);
            }
        }

        private void BeginLowering(State next)
        {
            for (int i = 0; i < motionRig.Length; i++)
                loweringEntry[i] = movementSmoothing > 0f ? displayedRigPose[i] : new RigPose(motionRig[i]);

            state = next;
            HandleStateChange();
            activeClip = RiseClip;
            clipEnd = 0f;
            loweringStarted = Time.time;
        }

        private bool UpdateLoweringPose()
        {
            if (loweringStarted < 0f) return false;

            SaveMotionPose();
            float elapsed = Time.time - loweringStarted;
            riseAnimation.SampleAnimation(animator.gameObject, Mathf.Max(0f, riseAnimation.length - elapsed));
            if (elapsed < LoweringEntryBlend)
            {
                float weight = Mathf.SmoothStep(0f, 1f, elapsed / LoweringEntryBlend);
                for (int i = 0; i < motionRig.Length; i++)
                    RigPose.Blend(loweringEntry[i], new RigPose(motionRig[i]), weight).Apply(motionRig[i]);
            }
            if (elapsed >= riseAnimation.length)
            {
                loweringStarted = -1f;
                activeClip = PitIdle;
                movementSmoothing = 0f;
                restoreRigPose = false;
                animator.speed = 1f;
                animator.Play(PitIdleState, 0, 0f);
            }
            return true;
        }

        private const float TapProbeRange = 9.8f;
        private const float ShortTapReach = .85f;
        private const float LongTapReach = 4.4f;
        private readonly RaycastHit[] worldHits = new RaycastHit[24];
        private float nextSong;

        protected internal override float PossessedAttackInterval => 1.35f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !animator || recovering || state == State.Dying || SequenceIsPlaying()) return false;
            var point = PossessionAimPoint(aim, TapProbeRange);
            ListenForPossessedStrike(point);
            return true;
        }

        private void ListenForPossessedStrike(Vector3 point)
        {
            var delta = point - transform.position;
            soundYaw = Mathf.DeltaAngle(spawnYaw, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
            if (!emerged)
            {
                emerged = true;
                aimHeight = desiredHeight = animationHeight = riseHeight;
                Play(State.Rising, RiseClip, speed: 1.2f);
                return;
            }
            Play(State.Striking, "HeightStrike");
        }

        private void ReactToSound()
        {
            desiredHeight = soundHeight;
            float angle = Mathf.Abs(soundYaw);
            bool rear = angle > MaxYaw * 2f;
            if (MoveToAimPose(state == State.Moving ? .12f : .25f) || StepRear(rear ? 2 : 0)) return;

            if (rear)
            {
                if (activeClip != "HeightRearIdle") Sound(searchSounds, .65f);
                Play(State.Rear, "HeightRearIdle");
            }
            else if (angle <= MaxYaw + 30f)
                Play(State.Striking, "HeightStrike");
            else
                PlayTap();
        }

        private void PlayTap()
        {
            Vector3 scale = transform.lossyScale;
            float floor = transform.position.y + aimHeight * scale.y;
            float low = TapDistance(floor - .08f * scale.y);
            float high = TapDistance(floor + .15f * scale.y);
            animator.SetFloat(TapReach, Mathf.InverseLerp(ShortTapReach, LongTapReach,
                Random.Range(Mathf.Min(low, high), Mathf.Max(low, high))));
            Play(State.Tapping, "HeightTap");
        }

        private float TapDistance(float height)
        {
            Vector3 origin = transform.position;
            origin.y = height;
            return WorldClearDistance(origin, transform.forward, TapProbeRange * transform.lossyScale.z)
                / Mathf.Abs(transform.lossyScale.z);
        }

        private float WorldClearDistance(Vector3 origin, Vector3 direction, float distance)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, worldHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var hits = worldHits;
            if (count == worldHits.Length)
            {
                hits = Physics.RaycastAll(origin, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider.transform.IsChildOf(transform) && AGrunt.HitTarget(hit.collider) == null)
                    distance = Mathf.Min(distance, hit.distance);
            }
            return distance;
        }

        private void IdleAtHeight()
        {
            if (StepRear(0) || MoveToAimPose(.25f)) return;
            if (Time.time >= nextSong)
            {
                Sound(songSounds, 1f);
                nextSong = Time.time + Random.Range(10f, 20f);
            }

            if (soundYaw != 0f)
                soundYaw = Mathf.MoveTowards(soundYaw, 0f, Random.Range(2f, 8f));

            if (Random.Range(0, 16) == 0)
            {
                desiredHeight = Random.Range(0f, HighestPose);
                if (MoveToAimPose(.25f)) return;
            }
            else if (Random.Range(0, 4) == 0)
            {
                PlayTap();
                return;
            }

            bool fidget = Random.Range(0, 4) == 0;
            if (fidget) Sound(roarSounds, .65f);
            Play(State.Idle, fidget ? "HeightFidget" : HeightIdle);
        }

        private bool UsesSoundTempo => state is State.Striking or State.Tapping or State.Rear or State.Idle;
        private float playbackVariation;

        private float SoundTempo()
        {
            float elapsed = Time.time - lastSoundTime;
            if (elapsed <= 2f) return 1.5f + playbackVariation;
            return 1f + Mathf.Clamp((5f - elapsed) / 2f, 0f, 1.5f) + playbackVariation;
        }
    }

    internal sealed class TentacleAnimationEvents : MonoBehaviour
    {
        internal Tentacle Owner;
        public void TentacleEvent(AnimationEvent evt) => Owner?.HandleAnimationEvent(evt);
    }
}
