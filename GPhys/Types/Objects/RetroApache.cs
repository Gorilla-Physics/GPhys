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
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public sealed class RetroApache : GNPC
    {
        private const float Unit = .019f;
        private const float CornerRadius = 128f * Unit;
        private const float CruiseSpeed = 800f * Unit;
        private const float SightRange = 4092f * Unit;
        internal const string Effects = "Assets/BundledAssets/GPhys/Models/retroapache/Effects/";
        internal const string Audio = "Assets/BundledAssets/GPhys/Audio/Apache/Retro/";
        private static readonly Vector3 HullOffset = Vector3.down * (32f * Unit);
        private static readonly Vector3 Hull = Vector3.one * (31f * Unit);
        private static readonly float[] DetourTurns = { -28f, 28f, -60f, 60f, -100f, 100f };
        private readonly RaycastHit[] castHits = new RaycastHit[32];
        private readonly List<Vector3> route = new();
        private List<Transform> ignored;
        private Animator animator;
        private AudioSource rotor, weapons;
        private GameObject rocket, smoke, blast, gibs;
        private AudioClip gunSound, explosionSound;
        private Transform gun;
        private Transform enemy;
        private Vector3 gunAxis, gunDirection, lastTarget, velocity, goal, detourGoal;
        private GoldSrcEntityIO map;
        private GoldSrcActor corner;
        private int waypoint, rockets = 10, smokePuffs, rocketSide = 1;
        private float yaw, yawRate, pitch, bank;
        private float speed, nextRoute, waitUntil, firstSeen, lastSeen = -100f, nextRocket, crashAt, nextCrashFx;
        private bool authored, routeEnded, noWreckage = false, wrecked, burstPending, acquired;

        public override string NpcClass => "HECU";
        public override bool CanBleed => false;
        public override bool DeflectProjectiles() => true;
        public override Vector3 WorldSpaceCenter() => transform.position + HullOffset;
        public override Vector3 EyePosition() => WorldSpaceCenter();
        public override string GetCurrentState() =>
            wrecked ? "Wrecked" : IsDead ? "Crashing" : !canThink ? "Waiting" : corner ? "Route" :
            enemy ? "Hunt" : routeEnded ? "Hover" : "Patrol";

        internal string LastCorner { get; private set; }
        internal int CornersReached { get; private set; }
        internal string NextCorner => corner ? corner.Entity.Get("targetname") : string.Empty;

        internal void ConfigureMap(GoldSrcEntityIO io, MapEntity entity)
        {
            map = io;
            string target = entity.Get("target");
            authored = target.Length > 0;
            corner = FindCorner(target);
            noWreckage = entity.HasFlag(8);
            disableThinking = entity.HasFlag(4) || entity.HasFlag(64);
            waitUntil = Time.time + (disableThinking ? 0f : 1f);
        }

        internal void StartMapFlight()
        {
            if (!disableThinking || IsDead) return;
            disableThinking = false;
            waitUntil = Time.time + .1f;
        }

        private GoldSrcActor FindCorner(string name)
        {
            var actor = name.Length > 0 ? map?.Find(name) : null;
            return actor && actor.Entity.ClassName == "path_corner" ? actor : null;
        }

        protected override void InitializeGNPC()
        {
            maxHealth = 250f;
            isDangerous = true;
            deathCreatesRagdoll = false;
            animator = GetComponentInChildren<Animator>();
            gun = transform.FindBone("Bone05");
            gunAxis = gun ? gun.InverseTransformDirection(transform.forward) : Vector3.forward;
            rotor = GetComponent<AudioSource>();
            rotor.clip = Plugin.Instance.LoadAsset<AudioClip>(Audio + "ap_rotor2.wav");
            rotor.loop = true;
            rotor.dopplerLevel = .5f;
            weapons = gameObject.AddEmitter();
            weapons.spatialBlend = 1f;
            weapons.minDistance = 4f;
            weapons.maxDistance = 140f;
            ignored = new List<Transform> { transform };
            gunSound = Plugin.Instance.LoadAsset<AudioClip>("Assets/BundledAssets/GPhys/Audio/Turret/turr_tu_fire1.wav");
            explosionSound = Plugin.Instance.LoadAsset<AudioClip>("Assets/BundledAssets/GPhys/Audio/Weapons/mortarhit.wav");
            rocket = Plugin.Instance.LoadAsset<GameObject>(Effects + "Retro Apache Rocket.prefab");
            smoke = Plugin.Instance.LoadAsset<GameObject>(Effects + "Retro Apache Smoke.prefab");
            blast = Plugin.Instance.LoadAsset<GameObject>(Effects + "Retro Apache Blast.prefab");
            gibs = Plugin.Instance.LoadAsset<GameObject>(Effects + "Retro Apache Debris.prefab");
            goal = transform.position;
            yaw = transform.eulerAngles.y;
            if (animator) animator.Play("loop", 0, Random.value);
            base.InitializeGNPC();
        }

        private static bool Hostile(Transform candidate)
        {
            if (!AGrunt.IsAlive(candidate)) return false;
            if (!candidate.TryGetComponent<GNPC>(out var npc)) return RetroPlayerTargets.IsPlayer(candidate);
            return npc.NpcClass is not ("HECU");
        }

        private static Vector3 AimAt(Transform target) =>
            target.TryGetComponent<GNPC>(out var npc) ? npc.WorldSpaceCenter() : target.position;

        public override bool CanSee(Transform target)
        {
            if (!target) return false;
            return !Trace(EyePosition(), AimAt(target) - EyePosition(), Vector3.zero, false, out var hit) ||
                hit.transform.IsChildOf(target) || AGrunt.HitTarget(hit.collider) == target || AGrunt.HitTarget(hit.collider) == target ||
                (target == GlobalGorillaTransform && GameBindings.IsPlayer(hit.collider.gameObject));
        }

        public override Transform Look()
        {
            Transform closest = null;
            float distance = SightRange;
            Consider(GlobalGorillaTransform);
            foreach (var head in RetroPlayerTargets.RemoteHeads()) Consider(head);
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc && npc != this) Consider(npc.transform);
            return closest;

            void Consider(Transform target)
            {
                if (!Hostile(target)) return;
                var delta = AimAt(target) - EyePosition();
                if (delta.magnitude >= distance || Vector3.Dot(transform.forward, delta.normalized) < -.707f || !CanSee(target)) return;
                closest = target;
                distance = delta.magnitude;
            }
        }

        protected override void Think()
        {
            SetNextThink(.1f);
            if (Time.time < waitUntil) return;
            if (rotor.clip && !rotor.isPlaying) rotor.Play();
            if (smokePuffs > 0 || CurrentHealth < 100f && Random.Range(0, 100) > CurrentHealth)
            {
                SpawnEffect(smoke, WorldSpaceCenter(), 1.35f);
                if (smokePuffs > 0) smokePuffs--;
            }
            enemy = Look();
            if (enemy)
            {
                if (!acquired || Time.time - lastSeen > 5f) firstSeen = Time.time;
                acquired = true;
                lastTarget = AimAt(enemy);
                lastSeen = Time.time;
            }
            SelectGoal();
            if (enemy && Time.time >= firstSeen + 2f) FireGun();
            if (Time.time >= nextRocket && (burstPending || CanFireRocket())) FireRocket();
        }

        private void SelectGoal()
        {
            if (corner)
            {
                goal = corner.transform.position;
                if ((goal - transform.position).sqrMagnitude > CornerRadius * CornerRadius) return;
                LastCorner = corner.Entity.Get("targetname");
                CornersReached++;
                corner = FindCorner(corner.Entity.Get("target"));
                routeEnded = !corner;
                goal = routeEnded ? transform.position : corner.transform.position;
                nextRoute = 0f;
                return;
            }
            if (authored || routeEnded) return;
            if (enemy)
            {
                Vector3 away = Vector3.ProjectOnPlane(transform.position - lastTarget, Vector3.up).normalized;
                if (away == Vector3.zero) away = -transform.forward;
                goal = lastTarget + Vector3.up * (300f * Unit) + away * (520f * Unit);
            }
            else if ((goal - transform.position).sqrMagnitude < CornerRadius * CornerRadius && Time.time >= nextRoute)
            {
                var node = PathFinder.GetRandomAirNode(transform.position.y);
                if (node != null) goal = node.Position;
            }
        }

        private Vector3 SteerPoint()
        {
            Vector3 at = transform.position;
            if (CanFlyBetween(at, goal)) return goal;
            if (waypoint < route.Count && (route[waypoint] - at).sqrMagnitude < 1.3f * 1.3f) waypoint++;
            if (waypoint < route.Count && (detourGoal - goal).sqrMagnitude < 4f && CanFlyBetween(at, route[waypoint]))
                return route[waypoint];
            if (Time.time < nextRoute) return at;
            nextRoute = Time.time + .75f;
            waypoint = 0;
            route.Clear();
            detourGoal = goal;
            var air = PathFinder.FindAirRoute(at, goal, CanFlyBetween, "RetroApache");
            if (air != null)
            {
                foreach (var node in air.Path)
                    if ((node.Position - at).sqrMagnitude > 1.3f * 1.3f) route.Add(node.Position);
                if (route.Count > 0) return route[0];
            }

            Vector3 toward = (goal - at).normalized;
            Vector3 best = at;
            float cost = float.PositiveInfinity;
            foreach (float turn in DetourTurns)
                Consider(Quaternion.AngleAxis(turn, Vector3.up) * toward);
            Consider((toward + Vector3.up * .9f).normalized);
            Consider((toward - Vector3.up * .65f).normalized);
            if (best != at) route.Add(best);
            return best;

            void Consider(Vector3 direction)
            {
                Vector3 candidate = at + direction * 7f;
                float score = (candidate - goal).sqrMagnitude;
                if (score >= cost || !CanFlyBetween(at, candidate)) return;
                cost = score;
                best = candidate;
            }
        }

        private bool CanFlyBetween(Vector3 from, Vector3 to) =>
            !Trace(from + HullOffset, to - from, Hull, true, out _);

        private bool Trace(Vector3 from, Vector3 delta, Vector3 halfExtents, bool terrain, out RaycastHit closest)
        {
            closest = default;
            float length = delta.magnitude;
            if (length < .001f) return false;
            int count = halfExtents != Vector3.zero
                ? Physics.BoxCastNonAlloc(from, halfExtents, delta / length, castHits, Quaternion.identity, length,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(from, delta / length, castHits, length,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = castHits[i];
                if (!hit.collider || hit.distance >= nearest || hit.transform.IsChildOf(transform) ||
                    terrain && (hit.collider.GetComponentInParent<GNPC>() || GameBindings.IsPlayer(hit.collider.gameObject) ||
                        hit.collider.GetComponentInParent<VRRig>())) continue;
                closest = hit;
                nearest = hit.distance;
            }
            return closest.collider;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (wrecked) return;
            if (IsDead)
            {
                Fall();
                return;
            }
            if (!canThink || Time.time < waitUntil) return;

            float dt = Time.fixedDeltaTime;
            Vector3 next = SteerPoint() - transform.position;
            bool firing = Time.time - lastSeen < .2f && Time.time > firstSeen + 2f;
            speed = Mathf.MoveTowards(speed, firing ? CruiseSpeed * .5f : CruiseSpeed, (firing ? 4f : .95f) * dt);
            var heading = Vector3.ProjectOnPlane(next, Vector3.up);
            var facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float alignment = heading.sqrMagnitude > .025f ? Vector3.Dot(facing, heading.normalized) : 1f;
            float turnSpeed = corner ? Mathf.Lerp(.22f, 1f, Mathf.Clamp01((alignment + .3f) / 1.3f)) : 1f;
            Vector3 desiredVelocity = next.normalized * Mathf.Min(speed * turnSpeed, Mathf.Sqrt(2f * 5f * next.magnitude));
            if (routeEnded) heading = Vector3.zero;
            else if (heading.sqrMagnitude < .025f && corner)
                heading = Vector3.ProjectOnPlane(corner.Entity.Rotation * Vector3.forward, Vector3.up);
            if (!corner && firing)
                heading = Vector3.ProjectOnPlane(lastTarget - transform.position, Vector3.up);
            FlyStep(desiredVelocity, heading, facing, dt);
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            var facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            FlyStep(input * CruiseSpeed * (sprint ? 1.4f : .8f), forward, facing, Time.fixedDeltaTime);
            return true;
        }

        private void FlyStep(Vector3 desiredVelocity, Vector3 heading, Vector3 facing, float dt)
        {
            velocity = Vector3.MoveTowards(velocity, desiredVelocity, 5f * dt);
            Vector3 step = velocity * dt;
            if (Trace(transform.position + HullOffset, step, Hull, true, out var impact))
            {
                transform.position += step.normalized * Mathf.Max(0f, impact.distance - .025f);
                velocity = Vector3.ProjectOnPlane(velocity, impact.normal) * .6f;
                nextRoute = 0f;
            }
            else transform.position += step;

            UpdateAttitude(heading, facing, desiredVelocity, dt);
        }

        private void UpdateAttitude(Vector3 heading, Vector3 facing, Vector3 desiredVelocity, float dt)
        {
            const float yawAcceleration = 80f;
            float error = heading.sqrMagnitude > .025f ? Vector3.SignedAngle(facing, heading, Vector3.up) : 0f;
            if (Mathf.Abs(error) > 175f && Mathf.Abs(yawRate) > 2f)
                error = Mathf.Abs(error) * Mathf.Sign(yawRate);
            float turnRate = Mathf.Sign(error) * Mathf.Min(60f, Mathf.Sqrt(2f * yawAcceleration * Mathf.Abs(error)));
            yawRate = Mathf.MoveTowards(yawRate, turnRate, yawAcceleration * dt);
            yaw = Mathf.Repeat(yaw + yawRate * dt, 360f);
            float desiredPitch = Mathf.Clamp(Vector3.Dot(facing, desiredVelocity) * 1.15f - desiredVelocity.y * 2f, -24f, 23f);
            pitch = Mathf.MoveTowards(pitch, desiredPitch, 36f * dt);
            bank = Mathf.MoveTowards(bank, -yawRate * .45f, 44f * dt);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, bank);
        }

        private void LateUpdate()
        {
            if (!gun || !canThink || IsDead) return;
            Vector3 target = enemy ? (lastTarget - gun.position).normalized : transform.forward;
            if (gunDirection.sqrMagnitude < .01f) gunDirection = transform.forward;
            if (Vector3.Dot(target, transform.forward) < -.15f) target = transform.forward;
            gunDirection = Vector3.RotateTowards(gunDirection, target, 120f * Mathf.Deg2Rad * Time.deltaTime, 0f);
            gun.rotation = Quaternion.FromToRotation(gun.TransformDirection(gunAxis), gunDirection) * gun.rotation;
        }

        private void FireGun()
        {
            Vector3 start = gun ? gun.position : WorldSpaceCenter();
            Vector3 target = (lastTarget - start).normalized;
            if (Vector3.Dot(gunDirection, target) <= .98f || !CanSee(enemy)) return;
            FireGunAlong(start, gunDirection);
        }

        protected internal override float PossessedAttackInterval => .12f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            FireGunAlong(gun ? gun.position : WorldSpaceCenter(), aim);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (Time.time >= nextRocket) FireRocketAlong(aim);
            return true;
        }

        private void FireGunAlong(Vector3 start, Vector3 direction)
        {
            var shots = ShootLibrary.Instance;
            var config = shots?.GetBulletConfig(BulletType.Defense);
            if (config != null && config.damage > 0f)
                shots.FireShot(BulletType.Defense, start, start + direction * (8192f * Unit), transform,
                    null, 10f / config.damage, ignored);
            if (gunSound) weapons.PlayOneShot(gunSound);
        }

        private bool CanFireRocket()
        {
            if (!enemy || Time.time < firstSeen + 2f || Vector3.Dot(velocity, transform.forward) < -100f * Unit) return false;
            Vector3 flight = (transform.forward * CruiseSpeed + velocity).normalized;
            return Vector3.Dot((lastTarget - transform.position).normalized, flight) > .965f && CanSee(enemy);
        }

        private void FireRocket() => FireRocketAlong(transform.forward);

        private void FireRocketAlong(Vector3 direction)
        {
            if (!rocket || IsNetworkReplica) return;
            Vector3 muzzle = transform.TransformPoint(new Vector3(rocketSide * (105f * Unit), -118.5f * Unit, 31.5f * Unit));
            rocketSide = -rocketSide;
            var projectile = Instantiate(rocket, muzzle, Quaternion.LookRotation(direction));
            projectile.AddComponent<RetroApacheRocket>().Launch(this, velocity);
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "apacherocket", muzzle, direction, velocity);
            rockets--;
            burstPending = (rockets & 1) != 0;
            nextRocket = Time.time + (burstPending ? .1f : .5f);
            if (rockets > 0) return;
            rockets = 10;
            nextRocket = Time.time + 10f;
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect != "apacherocket" || !rocket || direction.sqrMagnitude is < .98f or > 1.02f ||
                extra.sqrMagnitude > 10000f) return;
            var projectile = Instantiate(rocket, point, Quaternion.LookRotation(direction));
            projectile.AddComponent<RetroApacheRocket>().Launch(this, extra, false);
        }

        internal void RocketImpact(Vector3 point, bool authoritative)
        {
            SpawnEffect(blast, point, 2f);
            if (explosionSound) AudioSource.PlayClipAtPoint(explosionSound, point);
            if (authoritative) DamageNear(point, 150f, 4f);
        }

        private void DamageNear(Vector3 point, float damage, float radius)
        {
            if (IsNetworkReplica) return;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType.ToArray())
            {
                if (!npc || npc == this || npc.IsDead) continue;
                float falloff = 1f - Vector3.Distance(npc.WorldSpaceCenter(), point) / radius;
                if (falloff > 0f && !Trace(point, npc.WorldSpaceCenter() - point, Vector3.zero, true, out _))
                    npc.TakeDamage(damage * falloff, DamageType.Blast, "Retro Apache");
            }
            foreach (var head in RetroPlayerTargets.RemoteHeads())
            {
                float falloff = 1f - Vector3.Distance(head.position, point) / radius;
                if (falloff > 0f && !Trace(point, head.position - point, Vector3.zero, true, out _))
                    RetroPlayerTargets.DamageRemote(head, damage * falloff, "Retro Apache", this, DamageType.Blast);
            }
            var player = GlobalGorillaTransform;
            if (!player || !GTHealth.Instance) return;
            float scalar = 1f - Vector3.Distance(player.position, point) / radius;
            if (scalar > 0f && !Trace(point, player.position - point, Vector3.zero, true, out _))
                GTHealth.Instance.Damage(damage * scalar, DamageType.Blast, "Retro Apache");
        }

        public override void TakeDamage(float damage, DamageType type) =>
            base.TakeDamage(type == DamageType.Blast ? damage * 2f : damage, type);

        public override void TakeDamage(float damage, DamageType type, Vector3 hitPoint, Vector3 hitNormal) =>
            base.TakeDamage(type == DamageType.Blast ? damage * 2f : damage, type, hitPoint, hitNormal);

        protected override void OnTakeDamage(float damage)
        {
            if (damage > 0f) smokePuffs = 3 + Mathf.FloorToInt(damage / 5f);
        }

        protected override void OnDie()
        {
            if (rotor) rotor.Stop();
            crashAt = Time.time + (noWreckage ? 4f : 15f);
            nextCrashFx = Time.time;
        }

        private void Fall()
        {
            float dt = Time.fixedDeltaTime;
            velocity += Physics.gravity * (.3f * dt);
            Vector3 step = velocity * dt;
            if (Trace(transform.position + HullOffset, step, Hull, true, out var impact) || Time.time >= crashAt)
            {
                if (impact.collider) transform.position += step.normalized * Mathf.Max(0f, impact.distance - .04f);
                Crash();
                return;
            }
            transform.position += step;
            transform.Rotate(new Vector3(22f, 54f, 73f) * dt, Space.Self);
            if (Time.time < nextCrashFx) return;
            nextCrashFx = Time.time + .23f;
            SpawnEffect(smoke, WorldSpaceCenter() + Random.insideUnitSphere * 1.1f, 1.5f);
        }

        private void Crash()
        {
            wrecked = true;
            Vector3 point = WorldSpaceCenter();
            SpawnEffect(blast, point, 2.5f);
            if (explosionSound) AudioSource.PlayClipAtPoint(explosionSound, point);
            DamageNear(point, 300f, 7f);
            if (gibs)
            {
                var debris = Instantiate(gibs, point, transform.rotation);
                debris.transform.localScale *= 0.019f;
                foreach (var part in debris.GetComponentsInChildren<Rigidbody>())
                {
                    part.linearVelocity = velocity * .2f + Random.insideUnitSphere * 5f + Vector3.up * 3f;
                    part.angularVelocity = Random.insideUnitSphere * 5f;
                }
                Destroy(debris, 12f);
            }
            if (noWreckage) Destroy(gameObject);
            else
            {
                if (animator) animator.enabled = false;
                Destroy(gameObject, 15f);
            }
        }

        private static void SpawnEffect(GameObject prefab, Vector3 position, float lifetime)
        {
            if (prefab) Destroy(Instantiate(prefab, position, Quaternion.identity), lifetime);
        }

        public override void HandleForceChangeState(string state)
        {
            if (state.Equals("Start", StringComparison.OrdinalIgnoreCase)) StartMapFlight();
        }

        protected override void HandleStateChange() { }
    }

    internal sealed class RetroApacheRocket : MonoBehaviour
    {
        private RetroApache owner;
        private Vector3 velocity, forward;
        private float expires, nextAcceleration;
        private AudioSource engine;
        private readonly RaycastHit[] hits = new RaycastHit[12];

        private bool authoritative;

        internal void Launch(RetroApache apache, Vector3 inherited, bool authoritative = true)
        {
            owner = apache;
            this.authoritative = authoritative;
            engine = GetComponent<AudioSource>();
            forward = transform.forward;
            velocity = inherited + forward * 1.9f;
            expires = Time.time + 6f;
            nextAcceleration = Time.time + .1f;
        }

        private void FixedUpdate()
        {
            if (Time.time >= expires || !owner) { Destroy(gameObject); return; }
            if (Time.time >= nextAcceleration)
            {
                if (engine && engine.clip && !engine.isPlaying) engine.Play();
                nextAcceleration += .1f;
                velocity = Vector3.ClampMagnitude(velocity + forward * 3.8f, 34.2f);
            }
            Vector3 step = velocity * Time.fixedDeltaTime;
            int count = Physics.SphereCastNonAlloc(transform.position, .065f, step.normalized, hits, step.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float distance = float.PositiveInfinity;
            RaycastHit closest = default;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider || hit.distance >= distance || hit.transform.IsChildOf(owner.transform)) continue;
                closest = hit;
                distance = hit.distance;
            }
            if (closest.collider)
            {
                owner.RocketImpact(closest.point + closest.normal * .07f, authoritative);
                Destroy(gameObject);
                return;
            }
            transform.position += step;
            if (velocity.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(velocity);
        }
    }
}
