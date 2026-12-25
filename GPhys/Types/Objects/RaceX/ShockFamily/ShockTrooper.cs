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
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.ShockFamily
{
    public sealed class ShockTrooper : GNPC
    {
        private enum Activity
        {
            Idle, Walk, Run, Shoot, Kick, Grenade, Reload, Signal,
            Flinch, Victory, Dead
        }

        internal const float Unit = .019f;

        internal const float WalkSpeed = 468f * Unit * 30f / 204f;            
        internal const float RunSpeed = 155.279f * Unit * 40f / 24f;             
        internal const float LimpWalkSpeed = 70.224f * Unit * 30f / 34f;   
        internal const float LimpRunSpeed = 121.267f * Unit * 30f / 24f;   

        private const float KickRange = 64f * Unit;
        private const float KickReach = 70f * Unit;
        private const float ShootRange = 2048f * Unit;
        private const float ShootInterval = .175f;
        private const float ShootDebounce = .11f;
        private const float BeamSpeed = 2000f * Unit;
        private const float GrenadeMinRange = 256f * Unit;
        private const float GrenadeCooldown = 6f;
        private const float LimpHealth = 20f;
        private const int ClipSize = 36;

        private const float HullRadius = 24f * Unit;
        private const float HullHeight = 72f * Unit;

        internal const float Health = 50f;
        internal const float KickDamage = 10f;
        internal const float BeamDamage = 10f;
        internal const float GrenadeSpeed = 600f * Unit;
        private const string Attacker = "Shock Trooper";

        private const float ShootTime = 12f / 30f;
        private const float KickTime = 36f / 30f;
        private const float GrenadeTime = 55f / 30f;
        private const float ReloadTime = 60f / 30f;
        private const float SignalTime = 25f / 30f;
        private const float FlinchTime = 12f / 30f;
        private const float VictoryTime = 60f / 30f;

        private const float ShootEvent = 3f / 12f;          
        private const float KickEvent = 14f / 36f;          
        private const float KickEventSecond = 25f / 36f;
        private const float GrenadeEvent = 40f / 55f;       
        private const float ReloadEvent = 60f / 60f;        
        private const float SignalEvent = 11f / 25f;        

        private const string AudioPath = "assets/bundledassets/gphys/audio/shocktrooper/";
        private const string WeaponPath = "assets/bundledassets/gphys/audio/weapons/";

        private readonly RaycastHit[] hits = new RaycastHit[32];

        private NavMeshAgent agent;
        private Animator animator;
        private AudioSource voice;
        private Transform enemy, attackTarget, muzzle;
        private Activity activity;
        private string sequence;

        private float nextLook, nextPath, nextIdle, actionEnd, eventAt, secondEventAt;
        private float lastShot, nextGrenadeCheck;
        private bool eventPending, secondEventPending, droppedGun;
        private int ammoLoaded = ClipSize;

        internal bool IsMapPrisoner { get; private set; }
        internal bool MapAIEnabled { get; private set; } = true;
        private bool CanAct => canThink && MapAIEnabled && !IsMapPrisoner && !IsDead;
        private bool OnMesh => agent && agent.enabled && agent.isOnNavMesh;
        private bool Moving => OnMesh && !agent.isStopped && agent.velocity.sqrMagnitude > .04f;
        private bool Limping => CurrentHealth <= LimpHealth;

        public override string NpcClass => "Race-X";
        public override string GetCurrentState() => activity.ToString();
        public override Vector3 EyePosition() => transform.position + Vector3.up * (56f * Unit);
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * (HullHeight * .5f);
        public override Color GetBloodColor() => new(.33f, .55f, .07f);
        public override Vector3 GetHullMins() => new(-HullRadius, 0f, -HullRadius);
        public override Vector3 GetHullMaxs() => new(HullRadius, HullHeight, HullRadius);

        internal int AmmoLoaded => ammoLoaded;

        internal void ConfigureMap(bool prisoner)
        {
            IsMapPrisoner = prisoner;
            isDangerous = !prisoner;
        }

        internal void SetMapAI(bool enabled)
        {
            MapAIEnabled = enabled;
            if (!enabled) InterruptMapCombat();
            else nextLook = 0f;
        }

        internal void InterruptMapCombat()
        {
            enemy = attackTarget = null;
            eventPending = secondEventPending = false;
            actionEnd = 0f;
            possessedAim = null;
            activity = Activity.Idle;
            sequence = null;
            if (agent) Stop();
        }

        protected override void InitializeGNPC()
        {
            maxHealth = Health;
            isDangerous = !IsMapPrisoner;
            deathCreatesRagdoll = false;

            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            voice = GetComponent<AudioSource>();
            if (agent)
            {
                agent.updateRotation = false;
                agent.autoTraverseOffMeshLink = false;
                agent.acceleration = 12f;
                // The prefab ships with its agent off, and GNPC.PlaceNavMeshAgent skips disabled agents.
                if (!IsNetworkReplica && !IsBarnacleCaptive && !SourceMapBlocksThinking) agent.enabled = true;
            }
            if (animator)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var relay = animator.GetComponent<AnimSoundRelay>();
                if (!relay) relay = animator.gameObject.AddComponent<AnimSoundRelay>();
                relay.owner = this;
            }

            muzzle = FindMuzzle();
            ammoLoaded = ClipSize;
            nextGrenadeCheck = Time.time;
            GibType = "StrooperGibs";

            Play("idle1");
            base.InitializeGNPC();
        }

        private Transform FindMuzzle()
        {
            foreach (var bone in GetComponentsInChildren<Transform>(true))
            {
                string name = bone.name.ToLowerInvariant();
                if (name.Contains("muzzle") || name.Contains("weapon") || name.Contains("gun") ||
                    name.Contains("roach")) return bone;
            }
            foreach (var bone in GetComponentsInChildren<Transform>(true))
                if (bone.name.ToLowerInvariant().Contains("r hand")) return bone;
            return transform;
        }

        internal sealed class AnimSoundRelay : MonoBehaviour
        {
            internal ShockTrooper owner;

            private void PlayAnimSound(string sound)
            {
                if (owner) owner.OnAnimSound(sound);
            }
        }

        internal void OnAnimSound(string sound)
        {
            if (string.IsNullOrEmpty(sound) || !voice) return;
            var clip = Plugin.Instance.LoadAsset<AudioClip>(AudioPath + sound + ".wav");
            if (clip) voice.PlayOneShot(clip);
        }

        private static bool Hostile(Transform target)
        {
            if (!AGrunt.IsAlive(target)) return false;
            if (!target.TryGetComponent<GNPC>(out var npc)) return RetroPlayerTargets.IsPlayer(target);
            return !IsShockFamily(npc);
        }

        private static readonly string[] ShockFamily =
            { "ShockTrooper", "ClassicShockTrooper", "Shockroach", "ShockRoach", "ClassicShockRoach", "PitDrone" };

        private static bool IsShockFamily(GNPC npc)
        {
            string name = npc.GetType().Name;
            foreach (string kin in ShockFamily)
                if (string.Equals(name, kin, StringComparison.Ordinal)) return true;
            return false;
        }

        private static Vector3 AimAt(Transform target) =>
            target.TryGetComponent<GNPC>(out var npc) ? npc.WorldSpaceCenter() : target.position;

        internal bool Trace(Vector3 start, Vector3 direction, float distance, float radius, out RaycastHit nearest)
        {
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(start, radius, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                : Physics.RaycastNonAlloc(start, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            nearest = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= best || !RetroPlayerTargets.IsAttackCollider(hit.collider) ||
                    hit.collider.transform.IsChildOf(transform)) continue;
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
                AGrunt.HitTarget(hit.collider) == target || hit.collider.transform.IsChildOf(target);
        }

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
                float priority = ShootRange - delta.magnitude;
                if (priority <= score || Vector3.Dot(transform.forward, delta.normalized) < .3f || !CanSee(candidate))
                    return;
                best = candidate;
                score = priority;
            }
        }

        private bool CheckMeleeAttack1(float dot, float distance) =>
            distance <= KickRange && dot >= .7f;

        private bool CheckRangeAttack1(float dot, float distance, bool visible)
        {
            if (Time.time - lastShot <= ShootInterval || !visible) return false;
            if (distance > ShootRange || dot < .5f) return false;
            if (distance <= KickRange && attackTarget && attackTarget.GetComponentInParent<GNPC>()) return false;
            if (ammoLoaded <= 0) return false;

            var origin = GunPosition();
            var delta = AimAt(attackTarget) - origin;
            return !Trace(origin, delta.normalized, delta.magnitude, 0f, out var hit) ||
                AGrunt.HitTarget(hit.collider) == attackTarget || hit.collider.transform.IsChildOf(attackTarget);
        }

        private bool CheckRangeAttack2(float distance)
        {
            if (Moving) return false;
            if (Time.time < nextGrenadeCheck) return false;
            if (distance <= GrenadeMinRange)
            {
                nextGrenadeCheck = Time.time + 1f;
                return false;
            }
            nextGrenadeCheck = Time.time + .3f;
            return true;
        }

        private Vector3 GunPosition() => muzzle ? muzzle.position : EyePosition();

        protected override void Think()
        {
            SetNextThink(.1f);
            if (!CanAct || Time.time < actionEnd) return;
            FinishAction();

            if (Time.time >= nextLook)
            {
                nextLook = Time.time + .25f;
                if (!Hostile(enemy) || (enemy.position - transform.position).sqrMagnitude > ShootRange * ShootRange)
                {
                    var found = Look();
                    if (found && found != enemy)
                    {
                        enemy = found;
                        attackTarget = found;
                        StartAction(Activity.Signal, "advance_signal", SignalTime, SignalEvent);
                        return;
                    }
                    enemy = found;
                }
            }

            if (!enemy)
            {
                Stop();
                SetGroundActivity();
                if (Time.time >= nextIdle)
                {
                    nextIdle = Time.time + Random.Range(8f, 16f);
                    Speak("ST_IDLE0");
                }
                return;
            }

            attackTarget = enemy;
            var delta = AimAt(enemy) - EyePosition();
            var flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            float dot = Vector3.Dot(transform.forward, flat.normalized);
            float distance = flat.magnitude;
            bool visible = CanSee(enemy);

            if (ammoLoaded <= 0)
            {
                StartAction(Activity.Reload, "reload_mp5", ReloadTime, ReloadEvent);
                return;
            }
            if (visible && CheckMeleeAttack1(dot, distance))
            {
                StartAction(Activity.Kick, "frontkick", KickTime, KickEvent, KickEventSecond);
                return;
            }
            if (visible && CheckRangeAttack2(distance))
            {
                StartAction(Activity.Grenade, "throwgrenade", GrenadeTime, GrenadeEvent);
                Speak("ST_GREN0");
                return;
            }
            if (CheckRangeAttack1(dot, distance, visible))
            {
                StartAction(Activity.Shoot, "standing_mp5_blend01", ShootTime, ShootEvent);
                return;
            }

            Move(enemy.position, Limping ? LimpRunSpeed : RunSpeed);
        }

        private void Move(Vector3 position, float speed)
        {
            if (Time.time < nextPath) return;
            nextPath = Time.time + .25f;
            if (!OnMesh)
            {
                if (!agent || !NavMesh.SamplePosition(transform.position, out var ground, .8f, NavMesh.AllAreas)) return;
                agent.enabled = true;
                if (!agent.Warp(ground.position)) return;
            }
            if (!NavMesh.SamplePosition(position, out var goal, 2f, NavMesh.AllAreas)) return;
            agent.speed = speed;
            agent.isStopped = false;
            agent.SetDestination(goal.position);
        }

        private void Stop()
        {
            if (!OnMesh || !agent.updatePosition) return;
            agent.ResetPath();
            agent.isStopped = true;
        }

        private void StartAction(Activity next, string clip, float duration, float impact = -1f, float second = -1f)
        {
            Stop();
            activity = next;
            actionEnd = Time.time + duration;
            eventPending = impact >= 0f;
            eventAt = Time.time + impact;
            secondEventPending = second >= 0f;
            secondEventAt = Time.time + second;
            Play(clip, true);
        }

        private Vector3? possessedAim;
        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => Time.time < actionEnd;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) =>
            sprint ? (Limping ? LimpRunSpeed : RunSpeed) : (Limping ? LimpWalkSpeed : WalkSpeed);

        private void FinishAction()
        {
            if (actionEnd <= 0f) return;
            eventPending = secondEventPending = false;
            actionEnd = 0f;
            activity = Activity.Idle;
            Play("idle1");
        }

        protected override void Update()
        {
            base.Update();

            bool possessed = isBeingMindControlled;
            if ((IsDead || !possessed) && possessedAim.HasValue) FinishAction();

            if (eventPending && Time.time >= eventAt)
            {
                eventPending = false;
                HandleAnimEvent();
            }
            if (secondEventPending && Time.time >= secondEventAt)
            {
                secondEventPending = false;
                HandleAnimEvent();
            }

            if (IsDead || (!CanAct && !possessed)) return;

            bool moving = Moving;
            var direction = moving ? agent.desiredVelocity : enemy ? enemy.position - transform.position : Vector3.zero;
            direction.y = 0f;
            if (!possessed && direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), 210f * Time.deltaTime);

            if (possessed && actionEnd > 0f && Time.time >= actionEnd) FinishAction();
            if (actionEnd > 0f) return;
            SetGroundActivity();
        }

        private void SetGroundActivity()
        {
            bool moving = Moving;
            var next = moving ? agent.speed >= RunSpeed - .01f || agent.speed >= LimpRunSpeed - .01f
                ? Activity.Run : Activity.Walk : Activity.Idle;
            if (activity == next) return;
            activity = next;
            HandleStateChange();
        }

        private void HandleAnimEvent()
        {
            switch (activity)
            {
                case Activity.Shoot: Shoot(); break;
                case Activity.Kick: Kick(); break;
                case Activity.Grenade: TossSpore(); break;
                case Activity.Reload: Reload(); break;
                case Activity.Signal: Speak("ST_ALERT"+ RandomInt(0,2)); break;
                case Activity.Dead: DropGun(); break;
            }
        }

        private void Shoot()
        {
            if ((!attackTarget && !possessedAim.HasValue) || ammoLoaded <= 0 || Time.time - lastShot <= ShootDebounce) return;

            var origin = GunPosition();
            ShootAlong(origin, ((possessedAim ?? AimAt(attackTarget)) - origin).normalized);
        }

        protected internal override float PossessedAttackInterval => .18f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (PossessedMovementLocked || reload && ammoLoaded >= ClipSize) return true;
            if (reload || ammoLoaded <= 0)
                StartAction(Activity.Reload, "reload_mp5", ReloadTime, ReloadEvent);
            else
                StartAction(Activity.Shoot, "standing_mp5_blend01", ShootTime, ShootEvent);
            possessedAim = PossessionAimPoint(aim, 65f);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (PossessedMovementLocked) return true;
            var point = PossessionAimPoint(aim, 16f);
            if ((point - transform.position).sqrMagnitude <= KickReach * KickReach)
                StartAction(Activity.Kick, "frontkick", KickTime, KickEvent, KickEventSecond);
            else if (Time.time >= nextGrenadeCheck)
                StartAction(Activity.Grenade, "throwgrenade", GrenadeTime, GrenadeEvent);
            else return true;
            possessedAim = point;
            return true;
        }

        private void ShootAlong(Vector3 origin, Vector3 direction)
        {
            lastShot = Time.time;
            ammoLoaded--;

            PlayWeapon("shock_fire");
            ShockTrooperEffects.MuzzleFlash(this, origin);

            var bolt = new GameObject("ShockBeam");
            bolt.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));
            if (gameObject.scene != bolt.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(bolt, gameObject.scene);
            var projectile = bolt.AddComponent<ShockTrooperEffects.ShockBeam>();
            projectile.owner = this;
            projectile.velocity = direction * BeamSpeed;
            Destroy(bolt, 3f);
        }

        private void Kick()
        {
            var start = transform.position + Vector3.up * (HullHeight * .5f);
            if (!Trace(start, transform.forward, KickReach, .3f, out var hit)) return;
            if (!DamageTarget(hit.collider, KickDamage, DamageType.Crush, this)) return;

            var force = (transform.forward * 100f + Vector3.up * 50f) * Unit;
            if (GameBindings.IsPlayer(hit.collider.gameObject) && GTHealth.Instance)
                GTHealth.Instance.DoLaunch(force);
            else if (hit.rigidbody && !hit.rigidbody.isKinematic)
                hit.rigidbody.AddForce(force, ForceMode.VelocityChange);
        }

        private void TossSpore()
        {
            nextGrenadeCheck = Time.time + GrenadeCooldown;
            if (!attackTarget && !possessedAim.HasValue) return;

            var origin = transform.position + Vector3.up * (98f * Unit);
            if (!TossVelocity(origin, possessedAim ?? attackTarget.position, out var velocity)) return;

            this.DelayedAction(0.75f, ()=>Spore.CreateSpore(origin, velocity, this, Spore.SporeType.Grenade, isAi: true, puked: false));
        }

        private static bool TossVelocity(Vector3 origin, Vector3 target, out Vector3 velocity)
        {
            velocity = Vector3.zero;
            var offset = target - origin;
            var flat = Vector3.ProjectOnPlane(offset, Vector3.up);
            float gravity = Mathf.Abs(Physics.gravity.y);
            float distance = flat.magnitude;
            if (distance < .01f) return false;

            float time = distance / GrenadeSpeed;
            if (time < .01f) return false;
            velocity = flat / time + Vector3.up * (offset.y / time + .5f * gravity * time);
            return true;
        }

        private void Reload() => ammoLoaded = ClipSize;

        private void DropGun()
        {
            if (droppedGun) return;
            droppedGun = true;
            var roach = Plugin.Instance.SpawnShockRoach(
                transform.position + Vector3.up * (48f * Unit), transform.rotation);
            if (roach && roach.TryGetComponent<Rigidbody>(out var body))
                body.linearVelocity = new Vector3(Random.Range(-20f, 20f), Random.Range(20f, 30f),
                    Random.Range(-20f, 20f)) * Unit;
            transform.FindBone("strooper_rifle_reference").gameObject.SetActive(false);
        }

        internal static bool DamageTarget(Collider hit, float damage, DamageType kind, GNPC source = null)
        {
            if (hit.GetComponentInParent<GNPC>() is GNPC npc && npc && !npc.IsDead)
            {
                npc.TakeDamage(damage, kind, Attacker);
                return true;
            }
            return RetroPlayerTargets.DamageHit(hit, damage, kind, Attacker, source);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0f || IsDead || CurrentHealth <= 0f) return;
            Speak("ST_PAIN");
            if (!CanAct || actionEnd > Time.time || damage < 10f) return;
            string clip = Random.Range(0, 5) switch
            {
                1 => "leftarmflinch",
                2 => "rightarmflinch",
                3 => "leftlegsmflinchh",
                4 => "rightlegsmflinch",
                _ => "smflinch"
            };
            StartAction(Activity.Flinch, clip, FlinchTime);
        }

        protected override void OnDie()
        {
            Stop();
            activity = Activity.Dead;
            eventPending = secondEventPending = false;

            var (clip, duration, drop) = Random.Range(0, 6) switch
            {
                1 => ("dieforward", 30f / 30f, 13f / 30f),
                2 => ("diesimple", 51f / 30f, 3f / 51f),
                3 => ("diebackwards", 22f / 30f, 6f / 22f),
                4 => ("dieheadshot", 51f / 30f, 1f / 51f),
                5 => ("diegutshot", 51f / 30f, 10f / 51f),
                _ => ("dieback1", 51f / 30f, 5f / 51f)
            };
            Play(clip, true);
            actionEnd = Time.time + duration;
            eventPending = true;
            eventAt = Time.time + drop * duration;
        }

        public override void HandleForceChangeState(string newState)
        {
            if (!CanAct || !Enum.TryParse<Activity>(newState, true, out var next)) return;
            switch (next)
            {
                case Activity.Idle:
                case Activity.Walk:
                case Activity.Run:
                    FinishAction();
                    activity = next;
                    HandleStateChange();
                    break;
                case Activity.Shoot: StartAction(next, "standing_mp5_blend01", ShootTime, ShootEvent); break;
                case Activity.Kick: StartAction(next, "frontkick", KickTime, KickEvent, KickEventSecond); break;
                case Activity.Grenade: StartAction(next, "throwgrenade", GrenadeTime, GrenadeEvent); break;
                case Activity.Reload: StartAction(next, "reload_mp5", ReloadTime, ReloadEvent); break;
                case Activity.Signal: StartAction(next, "advance_signal", SignalTime, SignalEvent); break;
                case Activity.Flinch: StartAction(next, "smflinch", FlinchTime); break;
                case Activity.Victory: StartAction(next, "victorydance", VictoryTime); break;
            }
        }

        protected override void HandleStateChange() =>
            Play(activity == Activity.Run ? Limping ? "limpingrun" : "run"
                : activity == Activity.Walk ? Limping ? "limpingwalk" : "walk1" : "idle1");

        private void Play(string clip, bool restart = false)
        {
            if (!animator) return;
            if (!restart && clip == sequence) return;
            sequence = clip;
            animator.CrossFadeInFixedTime("Base Layer." + clip, .1f, 0, 0f);
        }

        private void Speak(string group)
        {
            if (!voice || SuppressSourceIdleVoice) return;
            SentencesSystem.Instance?.PlaySentence(group, voice);
        }

        private void PlayWeapon(string name)
        {
            var clip = Plugin.Instance.LoadAsset<AudioClip>(WeaponPath + name + ".wav");
            if (voice && clip) voice.PlayOneShot(clip);
        }

        internal static float ScriptDuration(string clip, float importedDuration) => clip.ToLowerInvariant() switch
        {
            "walk1" => 204f / 30f,
            "run" => 24f / 40f,
            "limpingwalk" => 34f / 30f,
            "limpingrun" => 24f / 30f,
            "idle1" => 300f / 30f,
            "idle2" => 200f / 30f,
            "combatidle" => 1f / 30f,
            "crouching_idle" => 60f / 30f,
            "crouching_wait" => 6f / 30f,
            "victorydance" => 60f / 30f,
            "cower" => 60f / 30f,
            "smflinch" => 12f / 30f,
            "leftlegsmflinchh" => 12f / 30f,
            "rightlegsmflinch" => 12f / 30f,
            "rightarmflinch" => 12f / 30f,
            "leftarmflinch" => 12f / 30f,
            "throwgrenade" => 55f / 30f,
            "frontkick" => 36f / 30f,
            "reload_mp5" => 60f / 30f,
            "advance_signal" => 25f / 30f,
            "flank_signal" => 25f / 30f,
            "retreat_signal" => 25f / 30f,
            "drop_grenade" => 1f / 40f,
            "180l" => 12f / 30f,
            "180r" => 12f / 30f,
            "dieback1" => 51f / 30f,
            "dieforward" => 30f / 30f,
            "diesimple" => 51f / 30f,
            "diebackwards" => 22f / 30f,
            "dieheadshot" => 51f / 30f,
            "diegutshot" => 51f / 30f,
            "grab_scientist" => 100f / 35f,
            "standing_mp5_blend01" => 12f / 30f,
            "standing_mp5_blend02" => 12f / 30f,
            "crouching_mp5_blend01" => 12f / 30f,
            "crouching_mp5_blend02" => 12f / 30f,
            _ => importedDuration
        };

        internal static bool LoopingSequence(string clip) => clip.ToLowerInvariant()
            is "idle1" or "idle2" or "combatidle" or "crouching_idle" or "crouching_wait"
            or "walk1" or "run" or "limpingwalk" or "limpingrun";
    }
}
