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
using Random = UnityEngine.Random;
using GPhys.PhysNetwork;
using UnityEngine.Rendering;
using DamageType = GPhys.Types.GTHealth.DamageType;

namespace GPhys.Types.Objects
{
    public sealed class Controller : GNPC
    {
        internal const float Unit = .019f;
        private const float SightRange = 2048f * Unit;
        private const float RouteTolerance = 32f * Unit;
        private enum State { Idle, Hunt, Strafe, TakeCover, HeadBall, Volley, Flinch, Failed, Scripted, Dead }
        private static readonly float[] DetourAngles = { -45f, 45f, -90f, 90f };
        private readonly List<Vector3> route = new List<Vector3>();
        private readonly RaycastHit[] flightHits = new RaycastHit[24];
        private readonly Dictionary<string, float> sequenceTimes = new Dictionary<string, float>(StringComparer.Ordinal);
        private Rigidbody body;
        private CapsuleCollider hull;
        private Animator animator;
        private Transform enemy;
        private Transform eye;
        private Transform headOrigin;
        private Vector3 velocity;
        private Vector3 lastKnown;
        private Vector3 lastEnemyPosition;
        private Vector3 enemyVelocity;
        private Vector3 flightGoal;
        private Vector3 coverGoal;
        private float lastEnemySample;
        private float sightUntil;
        private float stateUntil;
        private float nextRoute;
        private float nextIdleSound;
        private float nextFlinch;
        private float coverUntil;
        private float speed = 100f * Unit;
        private int waypoint;
        private State state;
        private string sequence;
        private bool visible;

        public override string NpcClass => "Xen-AlienForces";
        public override Vector3 EyePosition() => eye != null ? eye.position : transform.position + Vector3.up;
        public override Color GetBloodColor() => new Color(.5f, .77f, .12f);
        public override void OnBleedEffect(Vector3 hit, float size = 1f) =>
            BloodSystem.SplashBlood(hit, size, new[] { .5f, .77f, .12f });

        protected override void InitializeGNPC()
        {
            maxHealth = 60f;
            deathCreatesRagdoll = false;
            animator = GetComponentsInChildren<Animator>().FirstOrDefault(a => a.enabled);
            hull = GetComponent<CapsuleCollider>();
            body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.applyRootMotion = false;
                animator.gameObject.AddComponent<ControllerAnimationEvents>().Owner = this;
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                {
                    string name = clip.name.Replace("controller.qc_skeleton_", "").Replace("Action", "");
                    float originalRate = name == "shoot" ? 30f :
                        name is "throw" or "flinch1" or "flinch2" or "die1" ? 20f : 15f;
                    sequenceTimes[name] = clip.length * clip.frameRate / originalRate;
                }
            }
            eye = Bone("Bip01 Head");
            headOrigin = Bone("HeadBallOrigin") ?? eye ?? transform;
            InitializeEffects();
            Play("up");
            base.InitializeGNPC();
        }

        private Transform Bone(string name) =>
            GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        internal static bool IsHostile(Transform target)
        {
            if (!AGrunt.IsAlive(target))
                return false;
            return !target.TryGetComponent<GNPC>(out var npc) ||
                !npc.NpcClass.StartsWith("Xen-AlienForces", StringComparison.OrdinalIgnoreCase);
        }

        private IEnumerable<Transform> Targets()
        {
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc != null && IsHostile(npc.transform))
                    yield return npc.transform;
            if (IsHostile(GlobalGorillaTransform))
                yield return GlobalGorillaTransform;
            if (GlobalPlayerManager.Instance == null)
                yield break;
            foreach (var rig in GlobalPlayerManager.Instance.ActiveRigs)
                if (rig != null && !rig.isLocal && rig.headMesh != null)
                    yield return rig.headMesh.transform;
        }

        public override Transform Look()
        {
            Transform best = null;
            float nearest = SightRange * SightRange;
            foreach (var target in Targets())
            {
                float distance = (target.position - transform.position).sqrMagnitude;
                if (distance >= nearest || !CanSee(target))
                    continue;
                best = target;
                nearest = distance;
            }
            return best;
        }

        public override bool CanSee(Transform target) =>
            IsHostile(target) && ClearShot(EyePosition(), target);

        private bool ClearShot(Vector3 origin, Transform target) =>
            !TryTrace(origin, AGrunt.AimPoint(target), transform, out var hit) || AGrunt.HitTarget(hit.collider) == target;

        protected override void Think()
        {
            float now = Time.time;
            if (state == State.Scripted && now < stateUntil)
                return;

            visible = CanSee(enemy);
            if (!visible)
            {
                var target = Look();
                if (target != null)
                {
                    enemy = target;
                    enemyVelocity = Vector3.zero;
                    lastEnemySample = 0;
                    visible = true;
                    PlayVoice(alertSounds);
                    nextRoute = 0f;
                }
            }
            if (visible)
            {
                Vector3 position = AGrunt.AimPoint(enemy);
                if (lastEnemySample > 0f && now > lastEnemySample)
                    enemyVelocity = Vector3.Lerp(enemyVelocity, (position - lastEnemyPosition) / (now - lastEnemySample), .5f);
                lastEnemySample = now;
                lastEnemyPosition = lastKnown = position;
                sightUntil = now + 7f;
            }
            else
            {
                enemyVelocity *= .8f;
            }

            if (state == State.Flinch && now < stateUntil)
                return;
            if (!IsHostile(enemy) || now >= sightUntil)
            {
                enemy = null;
                state = State.Idle;
                ClearRoute();
                if (now >= nextIdleSound)
                {
                    PlayVoice(idleSounds);
                    nextIdleSound = now + Random.Range(5f, 10f);
                }
                Play("up");
                return;
            }

            bool attacking = (state == State.HeadBall || state == State.Volley) && (now < stateUntil || now < shootEnd);
            Vector3 direction = lastKnown - WorldSpaceCenter();
            float distance = direction.magnitude;
            var horizontal = Vector3.ProjectOnPlane(direction, Vector3.up);
            float facing = horizontal.sqrMagnitude < .01f ? 1f : Vector3.Dot(transform.forward, horizontal.normalized);
            if (!attacking && visible && facing > .5f && distance > 64f * Unit && distance <= SightRange)
            {
                bool head = distance > 256f * Unit;
                if (head || ClearShot(handAnchors[0].position, enemy))
                {
                    StartAttack(head);
                    attacking = true;
                }
            }

            if (now >= nextRoute)
            {
                Vector3 goal = coverUntil > now ? coverGoal : AttackPosition(distance);
                if (!PlanRoute(goal))
                {
                    nextRoute = now + 1.3f;
                    if (!attacking) state = State.Failed;
                }
                else if (!attacking)
                {
                    state = coverUntil > now ? State.TakeCover : visible ? State.Strafe : State.Hunt;
                }
            }
            if (!attacking)
                Play(LookupFloat());
        }

        private Vector3 AttackPosition(float distance)
        {
            Vector3 away = Vector3.ProjectOnPlane(transform.position - lastKnown, Vector3.up).normalized;
            if (away == Vector3.zero) away = -transform.forward;
            float standOff = visible && distance < 6f ? 3.6f : 128f * Unit;
            Vector3 goal = lastKnown + Vector3.up * .6f + away * standOff;
            if (visible && distance < 6f)
                goal += Vector3.Cross(Vector3.up, away) * ((GetInstanceID() & 1) == 0 ? 1.7f : -1.7f);
            return goal;
        }

        private bool PlanRoute(Vector3 goal)
        {
            nextRoute = Time.time + .7f;
            Vector3 position = body.position;
            if (waypoint < route.Count && (flightGoal - goal).sqrMagnitude < 1f && CanFlyBetween(position, route[waypoint]))
                return true;

            ClearRoute();
            flightGoal = goal;
            if (CanFlyBetween(position, goal))
                route.Add(goal);
            else
            {
                var air = PathFinder.FindAirRoute(position, goal, CanFlyBetween, "Controller");
                if (air != null)
                {
                    foreach (var node in air.Path)
                        route.Add(node.Position);
                    route.Add(goal);
                }
                else
                {
                    Vector3 toward = (goal - position).normalized;
                    TryLocalDetour(position, toward, goal);
                }
            }
            return route.Count > 0;
        }

        private void TryLocalDetour(Vector3 position, Vector3 toward, Vector3 goal)
        {
            Vector3 best = position;
            float cost = (goal - position).sqrMagnitude;
            foreach (float angle in DetourAngles)
            {
                Vector3 candidate = position + Quaternion.AngleAxis(angle, Vector3.up) * toward * 2f;
                float candidateCost = (goal - candidate).sqrMagnitude;
                if (candidateCost < cost && CanFlyBetween(position, candidate))
                {
                    best = candidate;
                    cost = candidateCost;
                }
            }
            if (best != position)
                route.Add(best);
        }

        private bool CanFlyBetween(Vector3 start, Vector3 end)
        {
            Vector3 delta = end - start;
            float length = delta.magnitude;
            if (length < .001f) return true;
            Vector3 center = start + transform.rotation * (hull != null ? hull.center : Vector3.up * .52f);
            float radius = hull != null ? hull.radius : .31f;
            float halfAxis = Mathf.Max(0f, (hull != null ? hull.height * .5f : .755f) - radius);
            Vector3 axis = Vector3.up * halfAxis;
            int count = Physics.CapsuleCastNonAlloc(center - axis, center + axis, radius, delta / length,
                flightHits, length, groundLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (flightHits[i].transform != null && !flightHits[i].transform.IsChildOf(transform))
                    return false;
            return true;
        }

        private void ClearRoute()
        {
            route.Clear();
            waypoint = 0;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isDead || body == null || isBeingMindControlled) return;
            if (!canThink)
            {
                velocity = Vector3.zero;
                ClearRoute();
                nextRoute = 0f;
                return;
            }

            Vector3 position = body.position;
            while (waypoint < route.Count &&
                   Vector3.Distance(position, route[waypoint]) <= (waypoint == route.Count - 1 ? RouteTolerance : .18f))
                waypoint++;
            Vector3 desired = Vector3.zero;
            if (waypoint < route.Count && state != State.Flinch)
            {
                Vector3 delta = route[waypoint] - position;
                float targetSpeed = delta.magnitude > 128f * Unit ? 400f * Unit : 100f * Unit;
                speed = Mathf.MoveTowards(speed, targetSpeed, (targetSpeed > speed ? 100f : 400f) * Unit * Time.fixedDeltaTime);
                desired = delta.normalized * Mathf.Min(speed, delta.magnitude / Time.fixedDeltaTime);
            }
            FlyStep(position, desired, enemy ? lastKnown - position : desired);
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (!body) return false;
            FlyStep(body.position, input * ((sprint ? 400f : 200f) * Unit), forward);
            return true;
        }

        private void FlyStep(Vector3 position, Vector3 desired, Vector3 heading)
        {
            velocity = Vector3.Lerp(velocity, desired, 1f - Mathf.Pow(.8f, Time.fixedDeltaTime / .1f));
            Vector3 next = position + velocity * Time.fixedDeltaTime;
            if (CanFlyBetween(position, next))
                body.MovePosition(next);
            else
            {
                velocity = Vector3.zero;
                ClearRoute();
                nextRoute = 0f;
            }
            Vector3 aim = Vector3.ProjectOnPlane(heading, Vector3.up);
            if (aim.sqrMagnitude > .001f)
                body.MoveRotation(Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(aim), 120f * Time.fixedDeltaTime));
        }

        private string LookupFloat()
        {
            if (velocity.magnitude < 32f * Unit) return "up";
            Vector3 local = transform.InverseTransformDirection(velocity);
            float x = Mathf.Abs(local.x), y = Mathf.Abs(local.y), z = Mathf.Abs(local.z);
            if (z >= x && z >= y) return local.z >= 0 ? "forward" : "backward";
            if (x >= y) return local.x >= 0 ? "right" : "left";
            return local.y >= 0 ? "up" : "down";
        }

        private void StartAttack(bool head)
        {
            burstActive = false;
            shootEnd = 0f;
            state = head ? State.HeadBall : State.Volley;
            stateUntil = Time.time + (head ? 70f / 30f : 50f / 15f);
            Play(head ? "shoot" : Random.value < .5f ? "attack1" : "attack2", true);
            if (!head) FindCover();
        }

        private void Play(string clip, bool restart = false)
        {
            if (!restart && clip == sequence) return;
            sequence = clip;
            int hash = Animator.StringToHash("Base Layer." + clip);
            if (animator != null && animator.HasState(0, hash))
                animator.CrossFadeInFixedTime(hash, .06f, 0, 0);
        }

        public override string GetCurrentState() => state.ToString();
        protected override void HandleStateChange() => ClearRoute();

        public override void HandleForceChangeState(string value)
        {
            if (isDead || string.IsNullOrWhiteSpace(value)) return;
            switch (value.ToLowerInvariant())
            {
                case "dead": ForceKill(); return;
                case "idle":
                    enemy = null;
                    state = State.Idle;
                    ClearRoute();
                    Play("up");
                    return;
                case "hunt":
                case "strafe":
                case "alert":
                    enemy = Look();
                    nextRoute = 0;
                    return;
                case "headball":
                case "head_ball_attack":
                    enemy = enemy ?? Look();
                    StartAttack(true);
                    return;
                case "volley":
                case "rangeattack":
                    enemy = enemy ?? Look();
                    StartAttack(false);
                    return;
                case "takecover":
                    FindCover();
                    return;
            }
            string clip = value.ToLowerInvariant();
            if (!sequenceTimes.TryGetValue(clip, out float duration)) return;
            state = State.Scripted;
            stateUntil = Time.time + duration;
            ClearRoute();
            Play(clip, true);
        }

        private void FindCover()
        {
            if (!IsHostile(enemy)) return;
            Vector3 away = (transform.position - lastKnown).normalized;
            foreach (float angle in DetourAngles)
            {
                Vector3 point = transform.position + Quaternion.AngleAxis(angle, Vector3.up) * away * 4f;
                if (!TryTrace(lastKnown, point, enemy, out var hit) || hit.transform.IsChildOf(transform) || !PlanRoute(point)) continue;
                coverGoal = point;
                coverUntil = Time.time + 2f;
                return;
            }
        }

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0 || currentHealth <= 0) return;
            if (Random.value < 1f / 3f) PlayVoice(painSounds);
            if (damage >= 20f && Time.time >= nextFlinch)
            {
                nextFlinch = Time.time + 2f;
                state = State.Flinch;
                stateUntil = Time.time + .4f;
                shootEnd = 0;
                SetCharge(0, 0, .25f);
                FindCover();
                Play("flinch1", true);
            }
        }

        protected override void OnDie()
        {
            state = State.Dead;
            ClearRoute();
            shootEnd = 0;
            PlayVoice(deathSounds);
            SetCharge(0, 0, .45f);
            body.isKinematic = false;
            body.useGravity = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.linearVelocity = velocity;
            Play("die1", true);
            Destroy(gameObject, 16f);
        }

        private const float BallSpeed = 800f * Unit;
        private const float ShotInterval = .2f;
        private AudioSource voice;
        private AudioClip[] idleSounds, alertSounds, attackSounds, painSounds, deathSounds;
        private AudioClip zapSound;
        private Material energySprite, impactSprite, beamMaterial;
        private readonly Transform[] handAnchors = new Transform[2];
        private readonly MeshRenderer[] handSprites = new MeshRenderer[2];
        private readonly Light[] handLights = new Light[2];
        private readonly float[] brightness = new float[2];
        private readonly float[] chargeFrom = new float[2];
        private readonly float[] chargeTo = new float[2];
        private MaterialPropertyBlock properties;
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private static readonly Color Warm = new Color(1f, .75f, .25f);
        private float chargeStart;
        private float chargeDuration = .001f;
        private float nextShot;
        private float shootEnd;
        private bool burstActive;

        private void InitializeEffects()
        {
            properties = new MaterialPropertyBlock();
            voice = GetComponent<AudioSource>();
            if (voice == null) voice = gameObject.AddComponent<AudioSource>();
            voice.spatialBlend = 1f;
            idleSounds = Clips("con_idle", 5);
            alertSounds = Clips("con_alert", 3);
            attackSounds = Clips("con_attack", 3);
            painSounds = Clips("con_pain", 3);
            deathSounds = Clips("con_die", 2);
            zapSound = Plugin.Instance.LoadAsset<AudioClip>("controller_electro4");
            energySprite = Plugin.Instance.LoadAsset<Material>("Controller Energy Sprite");
            impactSprite = Plugin.Instance.LoadAsset<Material>("Controller Impact Sprite");
            beamMaterial = Plugin.Instance.LoadAsset<Material>("Controller Zap Beam");
            handAnchors[0] = Bone("LeftEnergyOrigin") ?? Bone("Bip01 L Hand") ?? transform;
            handAnchors[1] = Bone("RightEnergyOrigin") ?? Bone("Bip01 R Hand") ?? transform;
            for (int i = 0; i < handAnchors.Length; i++)
            {
                handSprites[i] = CreateSprite("Controller hand glow", energySprite, handAnchors[i].position, .48f);
                if (handSprites[i] != null)
                    handSprites[i].transform.SetParent(transform, true);
                var emitter = new GameObject("Controller hand light");
                emitter.transform.SetParent(transform, false);
                handLights[i] = emitter.AddComponent<Light>();
                handLights[i].type = LightType.Point;
                handLights[i].color = Warm;
                handLights[i].enabled = false;
            }
        }

        private static AudioClip[] Clips(string prefix, int count) =>
            Enumerable.Range(1, count).Select(i => Plugin.Instance.LoadAsset<AudioClip>(prefix + i))
                .Where(clip => clip != null).ToArray();

        private void PlayVoice(AudioClip[] sounds)
        {
            if (voice != null && sounds.Length > 0)
                voice.PlayOneShot(sounds[Random.Range(0, sounds.Length)]);
        }

        internal void HandleAnimationEvent(AnimationEvent evt)
        {
            if (isDead || (!canThink && state != State.Scripted) ||
                (state != State.HeadBall && state != State.Volley && state != State.Scripted))
                return;
            if (evt.isFiredByAnimator && evt.animatorClipInfo.clip != null &&
                evt.animatorClipInfo.clip.name != "controller.qc_skeleton_" + sequence + "Action")
                return;

            float duration = int.TryParse(evt.stringParameter, out int frames) ? frames / 15f : 0f;
            switch (evt.intParameter)
            {
                case 1:
                    SetCharge(192, 255, duration);
                    PulseHead(1.5f);
                    break;
                case 2:
                    if (IsHostile(enemy))
                        Launch(headOrigin.position, Vector3.up * (32f * Unit), true);
                    SetCharge(0, 0, .15f);
                    PulseHead(.9f);
                    break;
                case 3:
                    PlayVoice(attackSounds);
                    nextShot = Time.time;
                    shootEnd = nextShot + duration;
                    burstActive = true;
                    break;
                case 4:
                    SetCharge(255, 255, duration);
                    break;
                case 5:
                    SetCharge(192, 192, duration);
                    break;
            }
        }

        private void PulseHead(float life)
        {
            var obj = new GameObject("Controller head light");
            obj.transform.SetParent(transform, false);
            obj.transform.position = headOrigin.position;
            var light = obj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Warm;
            light.intensity = 1.2f;
            light.range = 1.6f;
            Destroy(obj, life);
        }

        private void SetCharge(float left, float right, float duration)
        {
            brightness.CopyTo(chargeFrom, 0);
            chargeTo[0] = left;
            chargeTo[1] = right;
            chargeStart = Time.time;
            chargeDuration = Mathf.Max(.001f, duration);
        }

        protected override void Update()
        {
            base.Update();
            if (isDead || !canThink)
            {
                burstActive = false;
                return;
            }
            if (!burstActive) return;

            float now = Time.time;
            while (nextShot < shootEnd - .0001f && nextShot <= now)
            {
                if (IsHostile(enemy))
                {
                    Vector3 origin = handAnchors[0].position - velocity * (now - nextShot);
                    Vector3 direction = Intercept(origin, visible ? AGrunt.AimPoint(enemy) : lastKnown, enemyVelocity, BallSpeed);
                    direction = (direction + Random.insideUnitSphere * .0349f).normalized;
                    Launch(origin, direction * BallSpeed, false);
                }
                nextShot += ShotInterval;
            }
            if (now >= shootEnd)
            {
                burstActive = false;
                SetCharge(64, 64, .1f);
            }
        }

        internal static Vector3 Intercept(Vector3 origin, Vector3 target, Vector3 targetVelocity, float speed)
        {
            Vector3 delta = target - origin;
            float a = targetVelocity.sqrMagnitude - speed * speed;
            float b = 2f * Vector3.Dot(delta, targetVelocity);
            float c = delta.sqrMagnitude;
            float time = 0f;
            float discriminant = b * b - 4f * a * c;
            if (Mathf.Abs(a) < .0001f)
            {
                if (Mathf.Abs(b) > .0001f) time = -c / b;
            }
            else if (discriminant >= 0)
            {
                float root = Mathf.Sqrt(discriminant);
                float first = (-b - root) / (2f * a);
                float second = (-b + root) / (2f * a);
                time = first > 0f && (second <= 0f || first < second) ? first : second;
            }
            return (delta + targetVelocity * Mathf.Clamp(time, 0f, 10f)).normalized;
        }

        private void LateUpdate()
        {
            for (int i = 0; i < handAnchors.Length; i++)
            {
                if (handAnchors[i] == null) continue;
                brightness[i] = Mathf.Lerp(chargeFrom[i], chargeTo[i], (Time.time - chargeStart) / chargeDuration);
                float level = brightness[i] / 255f;
                Vector3 position = handAnchors[i].position;
                var sprite = handSprites[i];
                if (sprite != null)
                {
                    sprite.transform.position = position;
                    OrientSprite(sprite.transform);
                    sprite.enabled = level > .005f;
                    properties.SetColor(Tint, new Color(1f, 1f, 1f, level));
                    sprite.SetPropertyBlock(properties);
                }
                handLights[i].transform.position = position;
                handLights[i].range = .6f + level;
                handLights[i].intensity = level * 1.2f;
                handLights[i].enabled = level > .005f;
            }
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            Launch(EyePosition() + aim * .3f, aim * 12f, false);
            return true;
        }

        private void Launch(Vector3 origin, Vector3 initialVelocity, bool homing)
        {
            var obj = new GameObject(homing ? "Controller Head Ball" : "Controller Energy Ball");
            obj.transform.position = origin;
            obj.AddComponent<ControllerProjectile>().Launch(transform, enemy, initialVelocity, homing,
                energySprite, impactSprite, beamMaterial, zapSound);
        }

        internal static bool TryTrace(Vector3 start, Vector3 end, Transform ignore, out RaycastHit nearest, float radius = 0f)
        {
            Vector3 delta = end - start;
            nearest = default;
            if (delta.sqrMagnitude < .000001f) return false;
            float length = delta.magnitude;
            var hits = radius > 0
                ? Physics.SphereCastAll(start, radius, delta / length, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastAll(start, delta / length, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if (hit.distance >= best || (ignore != null && hit.transform.IsChildOf(ignore)))
                    continue;
                nearest = hit;
                best = hit.distance;
            }
            return nearest.collider != null;
        }

        internal static MeshRenderer CreateSprite(string name, Material material, Vector3 position, float size)
        {
            if (material == null) return null;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.position = position;
            quad.transform.localScale = Vector3.one * size;
            var collider = quad.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            OrientSprite(quad.transform);
            return renderer;
        }

        internal static void OrientSprite(Transform sprite)
        {
            var camera = Camera.main;
            if (camera != null) sprite.rotation = camera.transform.rotation;
        }

        internal static void DealDamage(Transform target, float amount, DamageType type, GNPC source = null)
        {
            if (!IsHostile(target)) return;
            const string attacker = "Alien Controller";
            if (target.TryGetComponent<GNPC>(out var npc))
                npc.TakeDamage(amount, type, attacker);
            else if (target == GlobalGorillaTransform && GTHealth.Instance != null)
                GTHealth.Instance.Damage(amount, type, attacker);
            else RetroPlayerTargets.DamageRemote(target, amount, attacker, source, type);
        }
    }

    internal sealed class ControllerAnimationEvents : MonoBehaviour
    {
        internal Controller Owner;
        public void OnControllerEvent(AnimationEvent evt) => Owner?.HandleAnimationEvent(evt);
    }

    internal sealed class ControllerProjectile : MonoBehaviour
    {
        private Transform owner, target;
        private MeshRenderer sprite;
        private Light glow;
        private Material impact, beam;
        private AudioClip sound;
        private Vector3 velocity;
        private bool homing, spent;
        private float expires, nextTrack;
        private MaterialPropertyBlock properties;
        private static readonly int Tint = Shader.PropertyToID("_Tint");

        internal void Launch(Transform sender, Transform enemy, Vector3 initialVelocity, bool home,
            Material energy, Material impactMaterial, Material beamMaterial, AudioClip zap)
        {
            properties = new MaterialPropertyBlock();
            owner = sender;
            target = enemy;
            velocity = initialVelocity;
            homing = home;
            impact = impactMaterial;
            beam = beamMaterial;
            sound = zap;
            expires = Time.time + 5f;
            nextTrack = Time.time + .1f;
            sprite = Controller.CreateSprite("Energy sprite", energy, transform.position, home ? .9f : .26f);
            if (sprite != null) sprite.transform.SetParent(transform, true);
            if (home)
            {
                glow = gameObject.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.range = 1.5f;
                glow.intensity = 1f;
            }
        }

        private void FixedUpdate()
        {
            if (spent) return;
            if (Time.time >= expires || (!homing && velocity.magnitude < 10f * Controller.Unit)
                || (homing && (owner == null || !Controller.IsHostile(target))))
            {
                Destroy(gameObject);
                return;
            }
            Vector3 position = transform.position;
            if (homing && Time.time >= nextTrack)
            {
                nextTrack = Time.time + .1f;
                Vector3 aim = AGrunt.AimPoint(target);
                Vector3 offset = aim - position;
                velocity = Vector3.ClampMagnitude(velocity, 400f * Controller.Unit) + offset.normalized * (100f * Controller.Unit);
                if (offset.sqrMagnitude <= Mathf.Pow(64f * Controller.Unit, 2f))
                {
                    bool hit = Controller.TryTrace(position, aim, owner, out var trace);
                    if (!hit || AGrunt.HitTarget(trace.collider) == target)
                    {
                        Controller.DealDamage(target, 25f, DamageType.Shock, owner ? owner.GetComponentInParent<Controller>() : null);
                        Zap(hit ? trace.point : aim);
                        return;
                    }
                }
            }
            Vector3 next = position + velocity * Time.fixedDeltaTime;
            if (Controller.TryTrace(position, next, owner, out var surface, .045f))
            {
                if (homing)
                {
                    velocity = Vector3.Reflect(velocity, surface.normal);
                    transform.position = position + (next - position).normalized * Mathf.Max(0f, surface.distance - .025f);
                    return;
                }
                var victim = AGrunt.HitTarget(surface.collider);
                if (Controller.IsHostile(victim))
                    Controller.DealDamage(victim, 4f, DamageType.EnergyBeam, owner ? owner.GetComponentInParent<Controller>() : null);
                if (sound != null && victim != null) AudioSource.PlayClipAtPoint(sound, surface.point, .3f);
                ShowImpact(surface.point);
                Destroy(gameObject);
                return;
            }
            transform.position = next;
        }

        private void Zap(Vector3 point)
        {
            spent = true;
            if (beam != null)
            {
                var line = gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial = beam;
                line.positionCount = 2;
                line.SetPosition(0, transform.position);
                line.SetPosition(1, point);
                line.startWidth = line.endWidth = .16f;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
            }
            if (sound != null) AudioSource.PlayClipAtPoint(sound, point, .5f);
            ShowImpact(point);
            Destroy(gameObject, .3f);
        }

        private void ShowImpact(Vector3 point)
        {
            var effect = Controller.CreateSprite("Controller impact spark", impact, point, homing ? .45f : .22f);
            if (effect != null) Destroy(effect.gameObject, .18f);
        }

        private void LateUpdate()
        {
            if (sprite == null) return;
            Controller.OrientSprite(sprite.transform);
            if (!homing) return;
            float level = Mathf.Lerp(.12f, 1f, (expires - Time.time) / 5f);
            properties.SetColor(Tint, new Color(1f, 1f, 1f, level));
            sprite.SetPropertyBlock(properties);
            glow.intensity = level;
        }
    }
}
