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
using GorillaLocomotion;
using UnityEngine.XR;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public sealed class RetroBarnacle : GNPC
    {
        private const float Unit = .019f;
        private const float PullSpeed = 80f * Unit;
        private const float Reach = 2048f * Unit;
        private const string AudioFolder = "assets/bundledassets/gphys/audio/barnacle/retro/bcl_";
        private static readonly HashSet<Transform> Held = new();
        private static readonly Dictionary<string, AudioClip> Sounds = new();
        private readonly RaycastHit[] groundHits = new RaycastHit[32];
        private readonly Collider[] contacts = new Collider[32];
        private static readonly string[] RegularClips = { "barnacled1", "barnacled2", "barnacled3", "barnacled4" };
        private static readonly string[] BarneyClips = { "barnaclehit", "barnaclepull", "barnaclecrunch", "barnaclechew" };
        private readonly AnimationClip[] captiveClips = new AnimationClip[4];
        private PlayableGraph captiveGraph;
        private AnimationPlayableOutput captiveOutput;
        private AnimationClipPlayable captiveMotion;
        private Animator captiveAnimator;
        private bool captiveRootMotion;
        private int captivePhase;
        private Animator animator;
        private Transform tongue, prey;
        private GNPC captive;
        private NavMeshAgent captiveAgent;
        private Rigidbody captiveBody;
        private AudioSource voice;
        private Vector3 animatedTonguePosition;
        private float length, desiredLength, biteAt, nextIdle, nextGib, nextChew;
        private int gibs;
        private bool feeding, previousThinking, resumeAgent, previousKinematic, heldPlayer, poseApplied;
        private string clip;
        private Quaternion playerRotation;
        private LayerMask playerLocomotionLayers;
        private bool playerWasInVehicle, playerWasKinematic;

        private static bool PlayerAlive => GTHealth.Instance && GTHealth.Instance.currentHealth > 0f;

        private static bool IsPlayerCollider(Collider collider)
        {
            var tagger = GorillaTagger.Instance;
            return tagger != null && (collider == tagger.bodyCollider || collider == tagger.headCollider);
        }

        private static Vector3 PlayerHead(Transform root)
        {
            var camera = Camera.main;
            return camera ? camera.transform.position : GorillaTagger.Instance.headCollider
                ? GorillaTagger.Instance.headCollider.transform.position : root.position;
        }

        public override string NpcClass => "Xen-Barnacle";
        public override Vector3 WorldSpaceCenter() => transform.position - Vector3.up * .30f;
        public override string GetCurrentState() => IsDead ? "Dead" : !prey ? "Idle" : feeding ? "Feeding" : "Lifting";
        internal float TongueLength => length;
        internal Transform Captive => prey;

        protected override void InitializeGNPC()
        {
            maxHealth = 25f;
            isDangerous = true;
            deathCreatesRagdoll = false;
            animator = GetComponentInChildren<Animator>();
            animator.applyRootMotion = false;
            tongue = animator.transform.Find("barnacle.qc_skeleton/Bone14/Bone15");
            voice = GetComponent<AudioSource>();
            Play("idle1");
            base.InitializeGNPC();
        }

        protected override void Think()
        {
            SetNextThink(.1f);
            if (prey)
            {
                if (heldPlayer ? !PlayerAlive : !AGrunt.IsAlive(prey)) { Release(); return; }
                if (!feeding) return;
                if (Time.time >= biteAt)
                {
                    if (heldPlayer)
                    {
                        gibs = 3;
                        Release();
                        DeathMGR.KillPlayer();
                        return;
                    }
                    else if (captive)
                    {
                        StopCaptiveAnimation();
                        captive.TakeDamage(captive.CurrentHealth + 1f, DamageType.Slash, "Retro Barnacle");
                    }
                    gibs = 3;
                    Release();
                }
                else if (Time.time >= nextChew)
                {
                    Sound("chew" + Random.Range(1, 4));
                    nextChew = Time.time + Random.Range(2f, 8f);
                }
                return;
            }

            if (heldPlayer || !ReferenceEquals(prey, null)) Release();
            desiredLength = FloorLength();
            if (length + .02f >= desiredLength) FindPrey();
            if (prey) return;
            if (Time.time >= nextIdle)
            {
                string idle = "idle" + Random.Range(1, 4);
                Play(idle);
                nextIdle = Time.time + (idle == "idle3" ? 10f : 4f);
            }
            if (gibs > 0 && Time.time >= nextGib)
            {
                gibs--;
                EjectGib();
                Sound("chew" + Random.Range(1, 4));
                nextGib = Time.time + Random.Range(4f, 16f);
            }
        }

        private float FloorLength()
        {
            int count = Physics.RaycastNonAlloc(WorldSpaceCenter(), Vector3.down, groundHits, Reach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float floor = Reach;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<GNPC>() ||
                    IsPlayerCollider(hit.collider)) continue;
                floor = Mathf.Min(floor, hit.distance);
            }
            return floor;
        }

        private Vector3 headPosPlayer = Vector3.zero;

        protected internal override float PossessedAttackInterval => .6f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            desiredLength = FloorLength();
            if (!prey) FindPrey();
            else if (feeding && captive)
            {
                var victim = captive;
                Release();
                victim.TakeDamage(victim.CurrentHealth + 1f, DamageType.Slash, "Retro Barnacle");
            }
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            Release();
            return true;
        }

        private void FindPrey()
        {
            if (desiredLength < .05f) return;
            Vector3 origin = WorldSpaceCenter();
            float half = desiredLength * .5f;
            int count = Physics.OverlapBoxNonAlloc(origin + Vector3.down * half,
                new Vector3(8f * Unit, half, 8f * Unit), contacts, Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            float nearest = float.PositiveInfinity;
            Transform candidate = null;
            GNPC target = null;
            for (int i = 0; i < count; i++)
            {
                var hit = contacts[i];
                bool player = IsPlayerCollider(hit);
                if (player && isBeingMindControlled) continue;
                if (player && (GTPlayer.Instance == null || !PlayerAlive || Barnacle.isABarnacleAttackingAlready)) continue;
                var npc = player ? null : hit.GetComponentInParent<GNPC>();
                if (!player && (!npc || !npc.CanBeTargeted || npc is RetroBarnacle or Barnacle || npc.NpcClass.StartsWith("Xen-", StringComparison.Ordinal))) continue;
                var root = player ? GorillaTagger.Instance.transform : npc.transform;
                if (!AGrunt.IsAlive(root) || Held.Contains(root)) continue;
                float range = origin.y - (npc ? npc.EyePosition().y : PlayerHead(root).y);
                if (range < .02f || range >= nearest) continue;
                nearest = range;
                candidate = root;
                target = npc;
            }
            if (!candidate) return;
            prey = candidate;
            captive = target;
            heldPlayer = !target;
            Held.Add(prey);
            if (heldPlayer)
            {
                var player = GTPlayer.Instance;
                playerRotation = player.turnParent.transform.rotation;
                playerLocomotionLayers = player.locomotionEnabledLayers;
                playerWasInVehicle = GPhysGorTag.isInVehicle;
                var body = GorillaTagger.Instance.rigidbody;
                playerWasKinematic = body && body.isKinematic;
                Barnacle.isABarnacleAttackingAlready = true;
                GPhysGorTag.isInVehicle = true;
                if (XRSettings.isDeviceActive) player.locomotionEnabledLayers = 0;
                EZBHaptic.GPhysHaptics.PlayNPCHaptic("barnacle", "grab");
                headPosPlayer = PlayerHead(prey);
            }
            else if (captive)
            {
                previousThinking = captive.disableThinking;
                captive.disableThinking = true;
                captive.IsBarnacleCaptive = true;
                BindCaptiveAnimation();
                captiveAgent = captive.GetComponent<NavMeshAgent>();
                resumeAgent = captiveAgent && captiveAgent.enabled;
                if (resumeAgent) captiveAgent.enabled = false;
                captiveBody = captive.GetComponent<Rigidbody>();
                if (captiveBody)
                {
                    previousKinematic = captiveBody.isKinematic;
                    captiveBody.isKinematic = true;
                }
            }
            length = nearest;
            feeding = false;
            Sound("alert2");
            Play("attack1");
        }

        public override void FixedUpdate()
        {
            if (IsNetworkReplica) return;
            if (IsDead || (!canThink && !isBeingMindControlled)) { if (prey || heldPlayer) Release(); return; }
            if (!prey)
            {
                length = Mathf.MoveTowards(length, desiredLength, PullSpeed * Time.fixedDeltaTime);
                return;
            }
            if (captive && captive.IsDead) { Release(); return; }
            AdvanceCaptiveAnimation();
            if (heldPlayer && (GTPlayer.Instance == null || GorillaTagger.Instance == null)) { Release(); return; }
            Vector3 eye = heldPlayer ? headPosPlayer : captive ? captive.EyePosition() : prey.position;
            Vector3 mouth = transform.position - Vector3.up * (44f * Unit);
            Vector3 delta = Vector3.MoveTowards(Vector3.zero, mouth - eye, PullSpeed * Time.fixedDeltaTime);
            if (Physics.Linecast(eye, eye + delta, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(prey) && !IsPlayerCollider(hit.collider))
            {
                Release();
                return;
            }
            if (heldPlayer)
            {
                var player = GTPlayer.Instance;
                headPosPlayer += delta;
                Vector3 headOffset = Camera.main.transform.position - GTPlayer.Instance.transform.position;
                Vector3 tongueHeadPosition = (eye + delta) - headOffset;

                GTPlayer.Instance.transform.position = tongueHeadPosition;
                GTPlayer.Instance.lastHeadPosition = tongueHeadPosition;

                GTPlayer.Instance.turnParent.transform.rotation = playerRotation;
                GTHealth.Instance.DoLaunch(Vector3.zero);
            }
            else if (captiveBody) captiveBody.MovePosition(captiveBody.position + delta);
            else prey.position += delta;
            length = Mathf.Max(0, WorldSpaceCenter().y - (eye.y + delta.y));
            if (feeding || (mouth - eye - delta).sqrMagnitude > .0025f) return;
            feeding = true;
            PlayCaptivePhase(2);
            biteAt = Time.time + 10f;
            nextChew = Time.time + Random.Range(2f, 8f);
            Sound("bite3");
            Play("chewcycle");
        }

        private void BindCaptiveAnimation()
        {
            string[] names = captive switch
            {
                Barney => BarneyClips,
                Scientist or HGrunt => RegularClips,
                _ => null
            };
            if (names == null) return;
            var target = captive.GetComponentInChildren<Animator>();
            if (!target || !target.runtimeAnimatorController) return;
            foreach (var clip in target.runtimeAnimatorController.animationClips)
            {
                for (int i = 0; i < names.Length; i++)
                {
                    if (clip.name.Equals(names[i], StringComparison.OrdinalIgnoreCase) ||
                        clip.name.EndsWith("_" + names[i] + "Action", StringComparison.OrdinalIgnoreCase))
                        captiveClips[i] = clip;
                }
            }
            if (!captiveClips[0] && !captiveClips[1] && !captiveClips[2] && !captiveClips[3]) return;
            captiveAnimator = target;
            captiveRootMotion = target.applyRootMotion;
            target.applyRootMotion = false;
            captiveGraph = PlayableGraph.Create("Barnacle captive");
            captiveGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            captiveOutput = AnimationPlayableOutput.Create(captiveGraph, "Captive", target);
            PlayCaptivePhase(0);
            captiveGraph.Play();
        }

        private void PlayCaptivePhase(int phase)
        {
            if (!captiveGraph.IsValid()) return;
            if (!captiveClips[phase] && phase % 2 == 0) phase++;
            var clip = captiveClips[phase];
            if (!clip) return;
            if (captiveMotion.IsValid()) captiveGraph.DestroyPlayable(captiveMotion);
            captivePhase = phase;
            captiveMotion = AnimationClipPlayable.Create(captiveGraph, clip);
            captiveMotion.SetApplyFootIK(false);
            captiveOutput.SetSourcePlayable(captiveMotion);
        }

        private void AdvanceCaptiveAnimation()
        {
            if (!captiveMotion.IsValid()) return;
            double duration = captiveClips[captivePhase].length;
            double elapsed = captiveMotion.GetTime();
            if (duration <= 0 || elapsed < duration) return;
            if (captivePhase % 2 == 0) PlayCaptivePhase(captivePhase + 1);
            else if (!captiveClips[captivePhase].isLooping) captiveMotion.SetTime(elapsed % duration);
        }

        private void StopCaptiveAnimation()
        {
            if (captiveGraph.IsValid()) captiveGraph.Destroy();
            captiveMotion = default;
            if (captiveAnimator) captiveAnimator.applyRootMotion = captiveRootMotion;
            captiveAnimator = null;
            Array.Clear(captiveClips, 0, captiveClips.Length);
        }

        private void Release()
        {
            StopCaptiveAnimation();
            if (!ReferenceEquals(prey, null)) Held.Remove(prey);
            if (heldPlayer)
            {
                Barnacle.isABarnacleAttackingAlready = false;
                GPhysGorTag.isInVehicle = playerWasInVehicle;
                var player = GTPlayer.Instance;
                if (player != null)
                {
                    player.locomotionEnabledLayers = playerLocomotionLayers;
                    player.turnParent.transform.rotation = playerRotation;
                }
                var tagger = GorillaTagger.Instance;
                if (tagger != null && tagger.rigidbody) tagger.rigidbody.isKinematic = playerWasKinematic;
            }
            if (captive)
            {
                captive.IsBarnacleCaptive = false;
                captive.disableThinking = previousThinking;
                if (captiveBody) captiveBody.isKinematic = previousKinematic;
                if (resumeAgent && captiveAgent && !captive.IsDead && NavMesh.SamplePosition(captive.transform.position,
                    out var landing, .45f, NavMesh.AllAreas))
                {
                    captiveAgent.enabled = true;
                    captiveAgent.Warp(landing.position);
                }
                else if (!captive.IsDead && (resumeAgent || !captiveBody || previousKinematic))
                    captive.StartCoroutine(RebindAfterFall(captive, resumeAgent ? captiveAgent : null,
                        !captiveBody || previousKinematic, previousThinking));
            }
            prey = null;
            captive = null;
            captiveBody = null;
            captiveAgent = null;
            heldPlayer = feeding = false;
            nextGib = Time.time + Random.Range(4f, 16f);
            if (!IsDead) Play("idle1");
        }

        private static System.Collections.IEnumerator RebindAfterFall(GNPC npc, NavMeshAgent agent, bool manualFall, bool restoreThinking)
        {
            float deadline = Time.time + 8f;
            float speed = 0f;
            npc.disableThinking = true;
            while (npc && !npc.IsDead && Time.time < deadline && !Held.Contains(npc.transform))
            {
                if (agent && agent.enabled) break;
                if (agent && NavMesh.SamplePosition(npc.transform.position, out var point, .33f, NavMesh.AllAreas) &&
                    Mathf.Abs(point.position.y - npc.transform.position.y) < .2f)
                {
                    agent.enabled = true;
                    agent.Warp(point.position);
                    break;
                }
                if (manualFall)
                {
                    speed += -Physics.gravity.y * Time.deltaTime;
                    float step = speed * Time.deltaTime;
                    float soleOffset = npc.TryGetComponent<Collider>(out var hull)
                        ? Mathf.Max(0f, npc.transform.position.y - hull.bounds.min.y) : 0f;
                    var origin = npc.transform.position + Vector3.up * (.05f - soleOffset);
                    if (Physics.Raycast(origin, Vector3.down, out var floor, step + .05f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !floor.transform.IsChildOf(npc.transform))
                    {
                        npc.transform.position = floor.point + Vector3.up * soleOffset;
                        if (!agent) break;
                        manualFall = false;
                    }
                    else npc.transform.position += Vector3.down * step;
                }
                yield return null;
            }
            if (npc && !Held.Contains(npc.transform)) npc.disableThinking = restoreThinking;
        }

        protected override void Update()
        {
            if (IsNetworkReplica) return;
            base.Update();
            if (poseApplied && tongue) tongue.localPosition = animatedTonguePosition;
            poseApplied = false;
        }

        private void LateUpdate()
        {
            if (!tongue || IsDead) return;
            animatedTonguePosition = tongue.localPosition;
            tongue.localPosition += tongue.parent.InverseTransformVector(Vector3.down * Mathf.Max(0f, length - .24f));
            poseApplied = true;
        }

        private void Play(string name)
        {
            if (!animator || name == clip) return;
            clip = name;
            animator.CrossFadeInFixedTime("Base Layer." + name, .08f);
        }

        private void Sound(string name)
        {
            if (!Sounds.TryGetValue(name, out var sound))
                Sounds[name] = sound = Plugin.Instance.LoadAsset<AudioClip>(AudioFolder + name + ".wav");
            if (voice && sound) voice.PlayOneShot(sound);
        }

        public override void TakeDamage(float damage, DamageType type) =>
            base.TakeDamage(type == DamageType.Crush && damage > 0f ? CurrentHealth : damage, type);

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal) =>
            base.TakeDamage(type == DamageType.Crush && damage > 0f ? CurrentHealth : damage, type, point, normal);

        protected override void OnTakeDamage(float damage)
        {
            if (!prey && damage > 0f && CurrentHealth > 0f) { Play("flinch_sm"); nextIdle = Time.time + .5f; }
        }

        protected override void OnDie()
        {
            Release();
            Sound(Random.value < .5f ? "die1" : "die3");
            Play("death");
            if (TryGetComponent<Collider>(out var body)) body.enabled = false;
            Invoke(nameof(EjectGib), 11f / 15f);
            Invoke(nameof(EjectGib), 29f / 15f);
            Invoke(nameof(EjectGib), 32f / 15f);
            Invoke(nameof(EjectGib), 36f / 15f);
        }

        private void EjectGib() => GibSystem.SpawnGibExplosion("GorillaGib", WorldSpaceCenter(), 1, 1f, 5f);

        protected override void OnDestroy()
        {
            if (!ReferenceEquals(prey, null) || heldPlayer) Release();
            base.OnDestroy();
        }

        public override void HandleForceChangeState(string state)
        {
            if (string.Equals(state, "Idle", StringComparison.OrdinalIgnoreCase)) Release();
        }

        protected override void HandleStateChange() { }
    }
}
