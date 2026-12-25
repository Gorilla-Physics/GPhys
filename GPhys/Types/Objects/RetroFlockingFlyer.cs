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
using UnityEngine;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public abstract class RetroFlockingFlyer : GNPC
    {
        internal const float Unit = .019f;
        private const float Cruise = 125f * Unit;
        private const float LookAhead = 192f * Unit;
        private const float Separation = 100f * Unit;
        private const float CatchUp = 256f * Unit;
        private const float RecruitRadius = 1024f * Unit;
        private const float FlightRadius = 5f * Unit;
        private const string SoundPath = "assets/bundledassets/gphys/audio/boid/boid_";
        private static readonly Dictionary<string, AudioClip> Clips = new();
        private static readonly Vector3 HullOffset = Vector3.up * .05f;
        private readonly RaycastHit[] hits = new RaycastHit[24];
        private List<RetroFlockingFlyer> flock;
        private AudioSource voice;
        private Animator animator;
        private string animation;
        private Vector3 velocity, course, obstacleCourse;
        private float yaw, yawRate, bank, pitch, speed, filteredSpeed, lastBlocked, fakeBlockedUntil, alertUntil, nextSound, hitUntil;
        private bool started, waitForPlayer, obstacleAdjusting, onGround;

        protected abstract bool HasFlightAnimations { get; }
        public override string NpcClass => "Xen-Social";
        public override string GetCurrentState() => IsDead ? (onGround ? "Crashed" : "Falling") :
            !started ? "Idle" : Time.time < hitUntil ? "Hit" : CurrentHealth <= maxHealth * .5f ? "Wounded" :
            Leader == this ? "Leader" : "Follower";
        internal RetroFlockingFlyer Leader => flock != null && flock.Count > 0 ? flock[0] : this;
        internal IReadOnlyList<RetroFlockingFlyer> Members => flock;
        internal Vector3 FlightVelocity => velocity;
        internal bool AvoidingObstacle => obstacleAdjusting;
        internal string FlightClip => animation;

        internal void WaitForMapPlayer() => waitForPlayer = true;

        internal void JoinFlock(RetroFlockingFlyer leader)
        {
            if (!leader || leader == this || flock == leader.flock && flock != null) return;
            LeaveFlock(false);
            leader.flock ??= new List<RetroFlockingFlyer> { leader };
            flock = leader.flock;
            flock.Add(this);
        }

        private void LeaveFlock(bool alert)
        {
            if (flock == null) return;
            flock.Remove(this);
            if (alert)
                foreach (var flyer in flock)
                    if (flyer) flyer.alertUntil = Time.time + 15f;
            flock = null;
        }

        protected override void InitializeGNPC()
        {
            maxHealth = HasFlightAnimations ? 10f : 1f;
            deathCreatesRagdoll = false;
            voice = GetComponent<AudioSource>();
            animator = GetComponentInChildren<Animator>();
            animator.applyRootMotion = false;
            yaw = transform.eulerAngles.y;
            Play("idle");
            base.InitializeGNPC();
        }

        private void FormFlock()
        {
            if (flock != null) return;
            flock = new List<RetroFlockingFlyer> { this };
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                if (npc is RetroFlockingFlyer flyer && flyer && flyer != this && flyer.GetType() == GetType() &&
                    flyer.gameObject.scene == gameObject.scene && flyer.waitForPlayer == waitForPlayer && flyer.flock == null && !flyer.IsDead && !flyer.disableThinking &&
                    (flyer.transform.position - transform.position).sqrMagnitude <= RecruitRadius * RecruitRadius)
                    flyer.JoinFlock(this);
        }

        protected override void Think()
        {
            SetNextThink(.1f);
            if (!canThink || IsDead) return;
            if (!started)
            {
                if (waitForPlayer && !CanSeeAnyPlayer()) return;
                FormFlock();
                StartFlight();
            }

            var leader = Leader;
            if (leader == this || !leader.started) Lead();
            else Follow(leader);
            AnimateFlight();
        }

        private bool CanSeeAnyPlayer()
        {
            if (GlobalGorillaTransform && CanSeePlayer(GlobalGorillaTransform.position)) return true;
            foreach (var head in RetroPlayerTargets.RemoteHeads())
                if (CanSeePlayer(head.position)) return true;
            return false;
        }

        private bool CanSeePlayer(Vector3 point)
        {
            var delta = point - transform.position;
            return delta.sqrMagnitude <= 40f * 40f && Clearance(delta, delta.magnitude, 0f) >= delta.magnitude - .05f;
        }

        private void StartFlight()
        {
            started = true;
            lastBlocked = Time.time;
            nextSound = Time.time + Random.Range(1f, 3f);
            speed = Cruise;
            course = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (course == Vector3.zero) course = Vector3.forward;
            velocity = course * speed;
            if (HasFlightAnimations)
                velocity += new Vector3(Random.Range(-20f, 20f), Random.Range(50f, 100f), Random.Range(-20f, 20f)) * Unit;
        }

        private void Lead()
        {
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            bool blocked = Time.time < fakeBlockedUntil || AheadBlocked(forward);
            if (!blocked && Time.time - lastBlocked > 6f)
            {
                fakeBlockedUntil = Time.time + Random.Range(1, 4);
                blocked = true;
            }
            if (blocked)
            {
                lastBlocked = Time.time;
                if (!obstacleAdjusting)
                {
                    float left = Clearance(-right, LookAhead);
                    float rightSpace = Clearance(right, LookAhead);
                    yawRate = (Mathf.Abs(rightSpace - left) < .01f ? (Random.value < .5f ? -1 : 1) :
                        rightSpace > left ? 1 : -1) * 75f;
                }
                speed = Mathf.MoveTowards(speed, Cruise * .65f, .3f);
                if (flock != null)
                    foreach (var member in flock)
                    {
                        if (!member || member == this) continue;
                        Vector3 separation = member.transform.position - transform.position;
                        if (separation.sqrMagnitude > .0001f && separation.sqrMagnitude <= Separation * Separation)
                            member.velocity = Vector3.Lerp(member.velocity, separation.normalized * member.velocity.magnitude, .5f);
                    }
                if (Time.time >= nextSound)
                {
                    Call(Time.time < alertUntil);
                    nextSound = Time.time + Random.Range(1f, 3f);
                }
            }
            else
            {
                yawRate = 0f;
                speed = Mathf.MoveTowards(speed, Cruise, 5f * Unit);
            }
            obstacleAdjusting = blocked;
            course = forward;
        }

        private void Follow(RetroFlockingFlyer leader)
        {
            Vector3 delta = leader.transform.position - transform.position;
            float range = delta.magnitude;
            Vector3 forward = leader.course.normalized;
            if (forward == Vector3.zero) forward = leader.transform.forward;
            float targetSpeed = leader.speed;
            if (range < Separation || Vector3.Dot(forward, delta.normalized) < .2f) targetSpeed *= .5f;
            else if (range > CatchUp) targetSpeed *= 1.5f;
            speed = Mathf.MoveTowards(speed, Mathf.Min(targetSpeed, Cruise * 2f), 10f * Unit);

            Vector3 desired = velocity.sqrMagnitude > .001f ? velocity.normalized : forward;
            desired = (desired + forward).normalized;
            if (range > CatchUp) desired = (desired + delta.normalized).normalized;
            foreach (var member in flock)
            {
                if (!member || member == this) continue;
                var away = transform.position - member.transform.position;
                float distance = away.magnitude;
                if (distance > .005f && distance < Separation)
                    desired += away.normalized * (1f - distance / Separation);
            }
            desired = desired.normalized;
            if (HasFlightAnimations && AheadBlocked(desired))
            {
                if (!obstacleAdjusting || Clearance(obstacleCourse, LookAhead) < FlightRadius * 3f)
                {
                    var right = Vector3.Cross(Vector3.up, desired).normalized;
                    if (right == Vector3.zero) right = transform.right;
                    obstacleCourse = Clearance(right, LookAhead) > Clearance(-right, LookAhead) ? right : -right;
                    if (Clearance(obstacleCourse, LookAhead) < FlightRadius * 3f && Clearance(Vector3.up, LookAhead) > FlightRadius * 3f)
                        obstacleCourse = Vector3.up;
                }
                obstacleAdjusting = true;
                desired = obstacleCourse;
            }
            else obstacleAdjusting = false;
            course = desired.sqrMagnitude > .001f ? desired : forward;
            var flat = Vector3.ProjectOnPlane(course, Vector3.up);
            yawRate = flat.sqrMagnitude > .001f
                ? Mathf.Clamp(Mathf.DeltaAngle(yaw, Quaternion.LookRotation(flat).eulerAngles.y) * 4f, -75f, 75f) : 0f;
        }

        private bool AheadBlocked(Vector3 forward) => Clearance(forward, LookAhead, .23f) < LookAhead;

        private float Clearance(Vector3 direction, float range, float radius = FlightRadius)
        {
            if (range <= .001f || direction.sqrMagnitude <= .001f) return range;
            var origin = transform.position + HullOffset;
            direction.Normalize();
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(origin, radius, direction, hits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(origin, direction, hits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = range;
            for (int i = 0; i < count; i++)
                if (hits[i].collider && !hits[i].transform.IsChildOf(transform) &&
                    !hits[i].collider.GetComponentInParent<GNPC>() && !Maps.GoldSrc.GameBindings.IsPlayer(hits[i].collider.gameObject))
                    nearest = Mathf.Min(nearest, hits[i].distance);
            return nearest;
        }

        public override void FixedUpdate()
        {
            if (IsDead)
            {
                if (!onGround) Fall();
                return;
            }
            if (!started || !canThink) return;
            float dt = Time.fixedDeltaTime;
            yaw += yawRate * dt;
            Vector3 desired = Leader == this ? Quaternion.Euler(0f, yaw, 0f) * Vector3.forward : course;
            FlyStep(desired * speed, dt);
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (!started) return false;
            float dt = Time.fixedDeltaTime;
            float heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            yawRate = Mathf.MoveTowards(yawRate, Mathf.Clamp(Mathf.DeltaAngle(yaw, heading) * 4f, -65f, 65f), 150f * dt);
            yaw += yawRate * dt;
            speed = input.magnitude * Cruise * (sprint ? 1.45f : 1f);
            FlyStep(input * Cruise * (sprint ? 1.45f : 1f), dt);
            AnimateFlight();
            return true;
        }

        private void FlyStep(Vector3 desired, float dt)
        {
            velocity = Vector3.MoveTowards(velocity, desired, 3.8f * dt);
            if (velocity.y < 0f && Clearance(Vector3.down, 16f * Unit) < 16f * Unit) velocity.y = 0f;
            Vector3 step = velocity * dt;
            float range = step.magnitude;
            float clear = Clearance(step, range, FlightRadius * .70f);
            transform.position += step.normalized * Mathf.Max(0f, clear - (clear < range ? .012f : 0f));
            pitch = Mathf.MoveTowards(pitch, Mathf.Clamp(-velocity.y * 8f, -18f, 15f), 45f * dt);
            bank = Mathf.MoveTowards(bank, Mathf.Clamp(-yawRate * .45f, -32f, 32f), 90f * dt);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, bank);
        }

        private void AnimateFlight()
        {
            if (!HasFlightAnimations) return;
            float flaps = Mathf.Clamp(Mathf.Abs(speed - filteredSpeed) / (10f * Unit), .25f, 1.9f);
            filteredSpeed = Mathf.Lerp(filteredSpeed, speed, .2f);
            animator.speed = Time.time < hitUntil ? 1f : flaps;
            Play(Time.time < hitUntil ? "hit" : CurrentHealth <= maxHealth * .5f ? "wounded" :
                yawRate > 24f ? "bankR" : yawRate < -24f ? "bankL" : speed > Cruise * 1.15f ? "fly2" : "fly");
        }

        private void Play(string state)
        {
            if (animation == state) return;
            animation = state;
            animator.CrossFadeInFixedTime("Base Layer." + state, .1f, 0, 0f);
        }

        private void Call(bool alert)
        {
            string path = SoundPath + (alert ? "alert" : "idle") + Random.Range(1, 3) + ".wav";
            if (!Clips.TryGetValue(path, out var clip))
                Clips[path] = clip = Plugin.Instance.LoadAsset<AudioClip>(path);
            if (voice && clip) voice.PlayOneShot(clip);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (!HasFlightAnimations || damage <= 0 || CurrentHealth <= 0) return;
            hitUntil = Time.time + 49f / 30f;
            alertUntil = Time.time + 15f;
            Call(true);
            animator.speed = 1f;
            Play("hit");
        }

        protected override void OnDie()
        {
            LeaveFlock(true);
            animator.speed = HasFlightAnimations ? 1f : 0f;
            if (HasFlightAnimations) Play("crash");
        }

        private void Fall()
        {
            velocity += Physics.gravity * Time.fixedDeltaTime;
            Vector3 step = velocity * Time.fixedDeltaTime;
            float range = step.magnitude;
            float clear = Clearance(step, range);
            transform.position += step.normalized * Mathf.Max(0f, clear - (clear < range ? .01f : 0f));
            if (clear >= range) return;
            if (Clearance(Vector3.down, .22f) < .22f)
            {
                velocity = Vector3.zero;
                onGround = true;
            }
            else velocity = Vector3.Project(velocity, Vector3.up);
        }

        protected override void OnDestroy()
        {
            LeaveFlock(false);
            base.OnDestroy();
        }

        public override void HandleForceChangeState(string state)
        {
            if (!canThink || IsDead || started || !string.Equals(state, "Fly", StringComparison.OrdinalIgnoreCase)) return;
            FormFlock();
            StartFlight();
        }

        protected override void HandleStateChange() { }
    }

    public sealed class RetroBoid : RetroFlockingFlyer
    {
        protected override bool HasFlightAnimations => false;
        public override bool CanBleed => false;
        public override bool CanTakeDamageOfType(DamageType type) => false;
        protected override void ApplyDamageAmount(float amount, string context) { }
    }

    public sealed class RetroAFlock : RetroFlockingFlyer
    {
        protected override bool HasFlightAnimations => true;
    }
}
