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
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Objects
{
    public sealed class RetroOsprey : GNPC
    {
        private const float Clearance = 25f * .019f;
        private const float HullRadius = 1.25f;
        private const float DropHeight = 5f;
        private const int WaitForTrigger = 64;
        private const float CruiseSpeed = 8f;
        private const int SquadSize = 4;
        internal const string GibFolder = "Assets/BundledAssets/GPhys/Prefabs/Gibs/Osprey";
        private static readonly Vector3[] Cardinal = { Vector3.left, Vector3.right, Vector3.forward, Vector3.back };

        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly Collider[] overlaps = new Collider[32];
        private readonly List<Vector3> route = new();
        private readonly Vector3[] landings = new Vector3[SquadSize];
        private Vector3 velocity, goal;
        private AudioSource rotor;
        private CapsuleCollider hull;
        private int waypoint, nextTroop, landingCount;
        private float nextSearch, nextDrop, crashDeadline;
        private bool approaching, crashed;
        private GoldSrcEntityIO map;
        internal GoldSrcActor corner;
        private string nextCorner;
        private bool authoredRoute, mapFlightPlanned;
        private float mapSpeed = CruiseSpeed;

        internal void ConfigureMap(GoldSrcEntityIO io, MapEntity entity)
        {
            map = io;
            SetMapTarget(entity.Get("target"));
            disableThinking = entity.HasFlag(WaitForTrigger);
        }

        internal void SetMapTarget(string target)
        {
            nextCorner = target;
            authoredRoute = target.Length > 0;
            corner = null;
            approaching = mapFlightPlanned = false;
            velocity = Vector3.zero;
            nextSearch = Time.time;
        }

        internal void StartMapFlight()
        {
            if (IsDead || !disableThinking) return;
            disableThinking = false;
            nextSearch = Time.time;
        }

        public override string NpcClass => "HECU";
        public override bool CanBleed => false;
        public override bool DeflectProjectiles() => true;
        public override string GetCurrentState() => IsDead ? "Dead" :
            disableThinking ? "Waiting" : approaching ? nextTroop == 0 ? "Approaching" : "Deploying" :
            authoredRoute ? string.IsNullOrEmpty(nextCorner) ? "Holding" : "FlyingRoute" : "Searching";

        protected override void InitializeGNPC()
        {
            maxHealth = 400f;
            isDangerous = true;
            isMachineryOrPowerful = true;
            deathCreatesRagdoll = false;
            goal = transform.position;
            hull = GetComponent<CapsuleCollider>();
            var animator = GetComponentInChildren<Animator>();
            if (animator) animator.applyRootMotion = false;
            if (!TryGetComponent(out rotor)) rotor = gameObject.AddComponent<AudioSource>();
            rotor.clip = Plugin.Instance.LoadAsset<AudioClip>("Assets/BundledAssets/GPhys/Audio/Apache/retro/ap_rotor4.wav");
            rotor.loop = true;
            rotor.spatialBlend = 1f;
            rotor.minDistance = 4f;
            rotor.maxDistance = 100f;
            if (rotor.clip && !disableThinking) rotor.Play();
            else rotor.Stop();
            if (TryGetComponent<Rigidbody>(out var body)) body.isKinematic = true;
            base.InitializeGNPC();
        }

        protected override void Think()
        {
            if (!canThink || IsDead) return;
            SetNextThink(.25f);
            if (rotor && rotor.clip && !rotor.isPlaying) rotor.Play();
            if (approaching)
            {
                if ((transform.position - goal).sqrMagnitude > .10f || Time.time < nextDrop) return;
                if (nextTroop < landingCount && CanDeployAtHeight(landings[nextTroop], goal.y, out var spawn) &&
                    Plugin.Instance.SpawnHumanGrunt(spawn, transform.rotation) is HGrunt grunt)
                    grunt.BeginRepel(landings[nextTroop]);
                nextTroop++;
                nextDrop = Time.time + .8f;
                if (nextTroop < landingCount) return;
                approaching = false;
                nextSearch = authoredRoute ? Mathf.Max(nextSearch, Time.time + .5f) : Time.time + 12f;
                return;
            }
            if (authoredRoute)
            {
                FollowMapRoute();
                return;
            }
            if (Time.time < nextSearch) return;
            nextSearch = Time.time + 1.5f;

            Vector3 here = transform.position;
            var sample = PathFinder.GetRandomAirNode(here.y);
            if (sample != null && TryDeployment(sample.Position)) return;
            Vector2 offset = Random.insideUnitCircle * 20f;
            if (TryDeployment(here + new Vector3(offset.x, 0f, offset.y))) return;
            TryDeployment(here);
        }

        private void FollowMapRoute()
        {
            if (string.IsNullOrEmpty(nextCorner) || Time.time < nextSearch) return;
            if (!corner)
            {
                corner = map.Find(nextCorner);
                if (!corner || corner.Entity.ClassName != "path_corner")
                {
                    corner = null;
                    nextSearch = Time.time + 1f;
                    return;
                }
            }
            if (!mapFlightPlanned)
            {
                nextSearch = Time.time + .75f;
                mapFlightPlanned = PlanFlight(corner.transform.position);
                if (!mapFlightPlanned) return;
                float speed = corner.Entity.Number("speed", 400f);
                mapSpeed = speed > 0f ? speed * GoldSrcBsp.UnitsToMetres : 3.5f;
                nextSearch = Time.time;
            }
            if ((transform.position - goal).sqrMagnitude > .10f) return;

            var reached = corner;
            corner = null;
            nextCorner = reached.Entity.Get("target");
            mapFlightPlanned = false;
            velocity = Vector3.zero;
            nextSearch = Time.time + Mathf.Max(0f, reached.Entity.Number("wait"));
            if (reached.Entity.Number("speed", 400f) == 0f && FindLandings(goal, goal.y))
                BeginDeployment();

            string output = reached.Entity.Get("message");
            if (reached.Entity.HasFlag(4)) reached.Entity["message"] = "";
            if (output.Length > 0) map.Send(output, GoldSrcUse.Toggle, gameObject, reached);
        }

        protected internal override float PossessedAttackInterval => 4f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !FindGround(transform.position, out var ground) ||
                !FindLandingSpots(ground, transform.position.y)) return false;
            int slot = nextTroop++ % landingCount;
            Vector3 point = landings[slot];
            if (!CanDeployAtHeight(point, transform.position.y, out var spawn)) return false;
            if (Plugin.Instance.SpawnHumanGrunt(spawn, transform.rotation) is not HGrunt grunt) return false;
            grunt.BeginRepel(point);
            return true;
        }

        private bool TryDeployment(Vector3 from)
        {
            if (!FindGround(from, out var ground)) return false;
            Vector3 hover = ground + Vector3.up * DropHeight;
            if (!FindLandingSpots(ground, hover.y) || !PlanFlight(hover)) return false;
            BeginDeployment();
            return true;
        }

        private void BeginDeployment()
        {
            nextTroop = 0;
            nextDrop = Time.time;
            approaching = true;
        }

        private bool FindLandings(Vector3 from, float altitude) =>
            FindGround(from, out var ground) && FindLandingSpots(ground, altitude);

        private bool FindGround(Vector3 from, out Vector3 ground)
        {
            ground = default;
            if (!Trace(from, Vector3.down * 60f, 0f, out var floor) ||
                !NavMesh.SamplePosition(floor.point, out var sample, .75f, NavMesh.AllAreas)) return false;
            ground = sample.position;
            return true;
        }

        private bool FindLandingSpots(Vector3 ground, float altitude)
        {
            landingCount = 0;
            foreach (var direction in Cardinal)
            {
                Vector3 candidate = ground + direction * .95f;
                if (NavMesh.SamplePosition(candidate, out var spot, .35f, NavMesh.AllAreas) &&
                    CanDeployAtHeight(spot.position, altitude, out _))
                    landings[landingCount++] = spot.position;
            }
            return landingCount > 0;
        }

        private bool PlanFlight(Vector3 destination)
        {
            Vector3 start = transform.position;
            route.Clear();
            waypoint = 0;
            if (!CanFlyBetween(start, destination))
            {
                var result = PathFinder.FindAirRoute(start, destination, CanFlyBetween, "RetroOsprey");
                if (result == null) return false;
                foreach (var node in result.Path)
                    if ((node.Position - start).sqrMagnitude > .25f) route.Add(node.Position);
                if (route.Count == 0 || !CanFlyBetween(route[route.Count - 1], destination)) return false;
            }
            goal = destination;
            return true;
        }

        private bool CanDeployAtHeight(Vector3 landing, float altitude, out Vector3 spawn)
        {
            spawn = new Vector3(landing.x, altitude - .7f, landing.z);
            if (spawn.y - landing.y < 1.25f) return false;
            Vector3 torso = landing + Vector3.up * .65f;
            if (Trace(torso, spawn - torso, .23f, out _)) return false;
            int count = Physics.OverlapSphereNonAlloc(torso, .28f, overlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (!overlaps[i].transform.IsChildOf(transform)) return false;
            foreach (var direction in Cardinal)
                if (Trace(torso, direction * Clearance, 0f, out _)) return false;
            return true;
        }

        private bool CanFlyBetween(Vector3 from, Vector3 to) => !TraceHull(from, to - from, out _);

        private bool TraceHull(Vector3 from, Vector3 delta, out RaycastHit closest)
        {
            float distance = delta.magnitude;
            closest = default;
            if (distance < .001f) return false;
            if (!hull) return Trace(from, delta, HullRadius, out closest);
            Vector3 center = from + transform.TransformVector(hull.center);
            Vector3 axis = transform.TransformVector(Vector3.forward * (hull.height * .5f - hull.radius));
            float radius = hull.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            int count = Physics.CapsuleCastNonAlloc(center - axis, center + axis, radius, delta / distance,
                hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return NearestHit(count, out closest);
        }

        private bool Trace(Vector3 from, Vector3 delta, float radius, out RaycastHit closest)
        {
            closest = default;
            float distance = delta.magnitude;
            if (distance < .001f) return false;
            Vector3 direction = delta / distance;
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(from, radius, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(from, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return NearestHit(count, out closest);
        }

        private bool NearestHit(int count, out RaycastHit closest)
        {
            closest = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider || hit.transform.IsChildOf(transform) || hit.distance >= nearest) continue;
                closest = hit;
                nearest = hit.distance;
            }
            return closest.collider;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (crashed) return;
            float dt = Time.fixedDeltaTime;
            if (IsDead)
            {
                velocity += Physics.gravity * dt;
                Vector3 fall = velocity * dt;
                if (TraceHull(transform.position, fall, out var impact) || Time.time >= crashDeadline)
                {
                    if (impact.collider) transform.position += fall.normalized * impact.distance;
                    Crash();
                    return;
                }
                transform.position += fall;
                transform.Rotate(22f * dt, 28f * dt, 30f * dt, Space.Self);
                return;
            }
            if (!canThink || !approaching && !mapFlightPlanned) return;
            if (approaching && (goal - transform.position).sqrMagnitude <= .10f)
            {
                velocity = Vector3.zero;
                return;
            }
            if (waypoint < route.Count && (route[waypoint] - transform.position).sqrMagnitude < .36f) waypoint++;
            Vector3 offset = (waypoint < route.Count ? route[waypoint] : goal) - transform.position;
            Vector3 desired = offset.normalized * Mathf.Min(mapFlightPlanned ? mapSpeed : CruiseSpeed, Mathf.Sqrt(8f * offset.magnitude));
            FlyStep(desired, Vector3.ProjectOnPlane(desired, Vector3.up), offset.magnitude, dt);
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            FlyStep(input * CruiseSpeed * (sprint ? 1.4f : .8f), forward, float.PositiveInfinity, Time.fixedDeltaTime);
            return true;
        }

        private void FlyStep(Vector3 desired, Vector3 heading, float distance, float dt)
        {
            velocity = Vector3.MoveTowards(velocity, desired, 4f * dt);
            Vector3 step = Vector3.ClampMagnitude(velocity * dt, distance);
            if (TraceHull(transform.position, step, out _))
            {
                approaching = false;
                mapFlightPlanned = false;
                velocity = Vector3.zero;
                nextSearch = Time.time + 1f;
                return;
            }
            transform.position += step;
            if (heading.sqrMagnitude > .25f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(heading), 55f * dt);
        }

        protected override void OnDie()
        {
            if (rotor) rotor.Stop();
            crashDeadline = Time.time + 12f;
        }

        private void Crash()
        {
            crashed = true;
            var plugin = Plugin.Instance;
            var blast = plugin.LoadAsset<GameObject>("Assets/BundledAssets/GPhys/Models/retroapache/Effects/Retro Apache Blast.prefab");
            if (blast) Destroy(Instantiate(blast, transform.position, Quaternion.identity), 3f);
            var sound = plugin.LoadAsset<AudioClip>("Assets/BundledAssets/GPhys/Audio/Weapons/mortarhit.wav");
            if (sound) AudioSource.PlayClipAtPoint(sound, transform.position);
            foreach (var prefab in plugin.LoadAllAssetsFromFolder<GameObject>(GibFolder))
            {
                Vector3 fragmentPosition = transform.TransformPoint(prefab.transform.localPosition);
                var piece = Instantiate(prefab, fragmentPosition, transform.rotation);
                var body = piece.GetComponent<Rigidbody>();
                body.linearVelocity = velocity * .2f + Random.insideUnitSphere * 3f;
                body.angularVelocity = Random.insideUnitSphere * 4f;
                Destroy(piece, 12f);
            }
            Destroy(gameObject);
        }

        public override void HandleForceChangeState(string state)
        {
            if (string.Equals(state, "Start", System.StringComparison.OrdinalIgnoreCase)) StartMapFlight();
        }
        protected override void HandleStateChange() { }
    }
}
