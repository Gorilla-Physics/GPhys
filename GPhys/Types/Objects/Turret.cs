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
using System.Linq;
using GPhys.Abstracts;
using UnityEngine;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;
using GPhys.PhysNetwork;

namespace GPhys.Types.Objects
{
    public sealed class Turret : GNPC
    {
        public enum TurretKind { Large, Mini, Sentry }
        private enum State { Dormant, AutoSearch, Deploy, Search, Active, Retire, Dying, Dead }

        public TurretKind Kind;
        public bool AutoActivate = true;
        public bool StartInactive;
        public bool ceilingMounted;
        public float detectionRange = 30.48f;
        public float maxWaitTime = 15f;
        public float maxSpinTime = 5f;
        public float baseTurnRate = 30f;

        public override bool CanBleed => false;
        public override string NpcClass => "United States";
        private State state;
        private Animator animator;
        private BoxCollider hull;
        private Vector3 deployedHullCenter, deployedHullSize;
        private Transform yawPivot, pitchPivot, muzzle;
        private Quaternion animatedYaw, animatedPitch;
        private readonly Dictionary<string, float> lengths = new Dictionary<string, float>();
        private readonly RaycastHit[] sightHits = new RaycastHit[64];
        private Transform enemy;
        private Vector3 lastSight;
        private string sequence;
        private float stateUntil, lastContact, searchUntil, spinUntil, spinStarted, spin, nextShot, nextPing;
        private float yaw, pitch, goalYaw, goalPitch, turnRate;
        private bool appliedAim, autoStart, berserk, retracting, sentryTriggered, trackingTarget;

        private bool On => state is State.Deploy or State.Search or State.Active or State.Retire;
        private float MinimumPitch => Kind == TurretKind.Sentry ? -60f : -15f;
        private float MaximumPitch => Kind == TurretKind.Sentry ? 60f : 90f;
        private Vector3 GunPosition => muzzle != null ? muzzle.position : transform.position + transform.up * .55f;

        protected override void InitializeGNPC()
        {
            maxHealth = Kind == TurretKind.Large ? 50f : 40f;
            deathCreatesRagdoll = false;
            isMachineryOrPowerful = true;
            isDangerous = true;
            base.InitializeGNPC();
            animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                    lengths[clip.name] = clip.length;
            }
            var bones = GetComponentsInChildren<Transform>(true);
            string yawBone = Kind == TurretKind.Mini ? "Bone01" : "Dummy02";
            string pitchBone = Kind == TurretKind.Large ? "Dummy05" : Kind == TurretKind.Mini ? "Bone03" : "Dummy04";
            yawPivot = bones.FirstOrDefault(bone => bone.name == yawBone);
            pitchPivot = bones.FirstOrDefault(bone => bone.name == pitchBone);
            muzzle = bones.FirstOrDefault(bone => bone.name == "TurretMuzzle");
            hull = GetComponent<BoxCollider>();
            if (hull != null) { deployedHullCenter = hull.center; deployedHullSize = hull.size; }
            if (TryGetComponent<Rigidbody>(out var body))
            {
                body.isKinematic = true;
                body.useGravity = false;
                body.constraints = RigidbodyConstraints.FreezeAll;
            }
            ceilingMounted = Vector3.Dot(transform.up, Vector3.down) > .5f;
            baseTurnRate = Mathf.Max(1f, baseTurnRate);
            turnRate = baseTurnRate;
            if (Kind == TurretKind.Sentry) maxWaitTime = maxSpinTime = 1e6f;
            autoStart = AutoActivate && !StartInactive;
            InitializeEffects();
            Begin(autoStart ? State.AutoSearch : State.Dormant);
            SetNextThink(.3f);
        }

        protected override void Think()
        {
            if (IsDead) return;
            SetNextThink(state == State.AutoSearch ? .3f : .1f);
            switch (state)
            {
                case State.AutoSearch: AutoSearchThink(); break;
                case State.Deploy: Deploy(); break;
                case State.Search: SearchThink(); break;
                case State.Active: ActiveThink(); break;
                case State.Retire: Retire(); break;
            }
        }

        private void AutoSearchThink()
        {
            enemy = Look();
            if (enemy == null) return;
            Sound(alertSound);
            Begin(State.Deploy);
        }

        private void Deploy()
        {
            if (Time.time < stateUntil) return;
            goalPitch = 0f;
            searchUntil = Time.time + maxWaitTime;
            Begin(State.Search);
        }

        private void SearchThink()
        {
            if (berserk) { Begin(State.Active); return; }
            if (!Hostile(enemy) || !CanSee(enemy)) enemy = Look();
            if (enemy != null)
            {
                lastSight = AGrunt.AimPoint(enemy);
                lastContact = Time.time;
                Begin(State.Active);
                return;
            }
            Ping();
            if (Time.time >= searchUntil) { Begin(State.Retire); return; }
            if (Kind == TurretKind.Large && Time.time >= spinUntil) SpinDownCall();
        }

        private void ActiveThink()
        {
            bool visible = Hostile(enemy) && CanSee(enemy);
            trackingTarget = visible;
            if (visible)
            {
                lastSight = AGrunt.AimPoint(enemy);
                lastContact = Time.time;
            }
            else if (!berserk && Time.time - lastContact > .5f)
            {
                enemy = null;
                searchUntil = Time.time + maxWaitTime;
                Begin(State.Search);
                return;
            }
            Vector3 direction = lastSight - GunPosition;
            if (berserk && Random.Range(0, 10) == 0)
            {
                goalYaw = Random.Range(0f, 360f);
                goalPitch = Random.Range(0f, MaximumPitch);
                TakeDamage(1f, DamageType.Normal);
                if (IsDead) return;
            }
            SpinUpCall();
            Vector3 forward = transform.TransformDirection(Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward);
            bool aligned = muzzle != null && direction.sqrMagnitude > .0001f && Vector3.Dot(forward, direction.normalized) > .866f;
            if (spin >= 1f && (aligned || berserk))
            {
                Play("fire", spin);
                if (Time.time >= nextShot)
                {
                    pendingShot = true;
                    nextShot = Time.time + .1f;
                }
            }
            else Play("spin", spin);
            EyeOn();
        }

        private void SpinUpCall()
        {
            if (Kind != TurretKind.Large) { spin = 1f; return; }
            if (spin >= 1f) return;
            if (spinStarted <= 0f)
            {
                spinStarted = Time.time;
                spin = Mathf.Max(spin, .1f);
                Sound(spinUpSound, .5f);
            }
            if (Time.time - spinStarted < 1f) return;
            spin = Mathf.Min(1f, spin + .075f);
            if (spin >= 1f) StartHum();
        }

        private void SpinDownCall()
        {
            spinStarted = 0f;
            if (spin <= 0f) return;
            if (hum != null && hum.isPlaying) { hum.Stop(); Sound(spinDownSound, .5f); }
            spin = Mathf.Max(0f, spin - .02f);
            Play("spin", spin);
        }

        private void Retire()
        {
            goalPitch = goalYaw = 0f;
            if (retracting)
            {
                if (Time.time >= stateUntil) Begin(autoStart ? State.AutoSearch : State.Dormant);
                return;
            }
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, 0f)) > .01f || Mathf.Abs(pitch) > .01f) return;
            if (Kind == TurretKind.Large && spin > 0f) { SpinDownCall(); return; }
            spin = 0f;
            Play("retire");
            Sound(deploySound, .5f, 1.2f);
            stateUntil = Time.time + ClipLength("retire");
            retracting = true;
        }

        private void MoveTurret()
        {
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, goalYaw)) < .001f && Mathf.Abs(pitch - goalPitch) < .001f)
            {
                turnRate = baseTurnRate;
                return;
            }
            turnRate = Mathf.MoveTowards(turnRate, baseTurnRate * 10f, baseTurnRate * 10f * Time.deltaTime);
            float step = turnRate * Time.deltaTime;
            yaw = Mathf.MoveTowardsAngle(yaw, goalYaw, step);
            pitch = Mathf.MoveTowards(pitch, goalPitch, step);
        }

        private void Begin(State next)
        {
            state = next;
            trackingTarget = next == State.Active && enemy != null && !berserk;
            HandleStateChange();
            switch (next)
            {
                case State.AutoSearch:
                case State.Dormant:
                    spin = spinStarted = 0f;
                    SetHull(false);
                    Play("idle_off");
                    break;
                case State.Deploy:
                    SetHull(true);
                    Play("deploy");
                    stateUntil = Time.time + ClipLength("deploy");
                    Sound(deploySound, .5f);
                    break;
                case State.Search:
                    spinUntil = Time.time + maxSpinTime;
                    nextPing = Time.time + 1f;
                    Play("spin", spin);
                    break;
                case State.Active:
                case State.Retire:
                    Play("spin", spin);
                    break;
            }
        }

        protected override void HandleStateChange() { pendingShot = retracting = false; }
        public override string GetCurrentState() => state.ToString();
        public void Use() => SetEnabled(!On);

        private void SetHull(bool deployed)
        {
            if (hull == null || Kind == TurretKind.Sentry) return;
            Vector3 size = deployedHullSize, center = deployedHullCenter;
            if (!deployed) { size.y *= .5f; center.y *= .5f; }
            hull.size = size;
            hull.center = center;
        }

        public void SetEnabled(bool enabled)
        {
            if (IsDead || sentryTriggered) return;
            if (enabled)
            {
                autoStart = AutoActivate;
                if (!On || state == State.Retire) Begin(State.Deploy);
            }
            else
            {
                enemy = null;
                autoStart = false;
                if (On) Begin(State.Retire);
                else Begin(State.Dormant);
            }
        }

        public override void HandleForceChangeState(string next)
        {
            switch (next.ToLowerInvariant())
            {
                case "on": case "deploy": SetEnabled(true); break;
                case "off": case "retire": SetEnabled(false); break;
                case "toggle": Use(); break;
                case "search":
                    if (!IsDead) { searchUntil = Time.time + maxWaitTime; Begin(State.Search); }
                    break;
            }
        }

        public override Vector3 EyePosition() => state is State.Dormant or State.AutoSearch
            ? transform.position + transform.up * (Kind == TurretKind.Sentry ? .92f : .42f) : GunPosition;
        public override Vector3 WorldSpaceCenter() => GetComponent<Collider>() is Collider hull ? hull.bounds.center : GunPosition;

        private bool Hostile(Transform target)
        {
            if (!AGrunt.IsAlive(target) || target.IsChildOf(transform)) return false;
            if (target == GlobalGorillaTransform) return true;
            if (target.TryGetComponent<GNPC>(out var npc)) return npc.NpcClass != NpcClass;
            var rig = target.GetComponentInParent<VRRig>();
            return rig != null && !rig.isLocal;
        }

        public override Transform Look()
        {
            Transform closest = null;
            float range = detectionRange * detectionRange;
            void Consider(Transform target)
            {
                if (!Hostile(target)) return;
                float distance = (AGrunt.AimPoint(target) - EyePosition()).sqrMagnitude;
                if (distance >= range || !CanSee(target)) return;
                closest = target;
                range = distance;
            }
            Consider(GlobalGorillaTransform);
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc != null && npc != this) Consider(npc.transform);
            var players = GlobalPlayerManager.Instance?.ActiveRigs;
            if (players != null)
                foreach (var rig in players)
                    if (rig != null && !rig.isLocal && rig.headMesh != null) Consider(rig.headMesh.transform);
            return closest;
        }

        public override bool CanSee(Transform target)
        {
            if (!Hostile(target)) return false;
            Vector3 origin = EyePosition();
            Vector3 delta = AGrunt.AimPoint(target) - origin;
            if (delta.sqrMagnitude > detectionRange * detectionRange) return false;
            int mask = ~LayerMask.GetMask("Ignore Raycast", "Gorilla Trigger");
            int count = Physics.RaycastNonAlloc(origin, delta.normalized, sightHits, delta.magnitude, mask, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = sightHits;
            if (count == hits.Length) { hits = Physics.RaycastAll(origin, delta.normalized, delta.magnitude, mask, QueryTriggerInteraction.Ignore); count = hits.Length; }
            float nearest = float.PositiveInfinity;
            Collider obstruction = null;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest) continue;
                nearest = hit.distance;
                obstruction = hit.collider;
            }
            return obstruction == null || obstruction.transform.IsChildOf(target) || AGrunt.HitTarget(obstruction) == target;
        }

        protected override void Update()
        {
            if (appliedAim)
            {
                yawPivot.localRotation = animatedYaw;
                pitchPivot.localRotation = animatedPitch;
                appliedAim = false;
            }
            base.Update();
        }

        public override void FixedUpdate() { }

        private void LateUpdate()
        {
            if (IsDead) { TurretDeath(); return; }
            if (!canThink) { pendingShot = false; if (hum != null) hum.Stop(); return; }
            if (state == State.Active && trackingTarget && Hostile(enemy))
            {
                lastSight = AGrunt.AimPoint(enemy);
                Vector3 origin = pitchPivot != null ? pitchPivot.position : GunPosition;
                Vector3 local = transform.InverseTransformDirection(lastSight - origin);
                goalYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                goalPitch = Mathf.Clamp(Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, MinimumPitch, MaximumPitch);
            }
            if (state == State.Search) goalYaw = Mathf.Repeat(goalYaw + baseTurnRate * Time.deltaTime, 360f);
            if (state is State.Active or State.Search or State.Retire) MoveTurret();
            ApplyAim();
            UpdateEye();
            if (!pendingShot) return;
            pendingShot = false;
            Shoot();
        }

        private void ApplyAim()
        {
            if (yawPivot == null || pitchPivot == null) return;
            animatedYaw = yawPivot.localRotation;
            animatedPitch = pitchPivot.localRotation;
            Quaternion rotation = Quaternion.AngleAxis(yaw, transform.up);
            yawPivot.rotation = rotation * yawPivot.rotation;
            pitchPivot.rotation = Quaternion.AngleAxis(-pitch, rotation * transform.right) * pitchPivot.rotation;
            appliedAim = true;
        }

        private float ClipLength(string clip) => lengths.TryGetValue(clip, out float length) ? length : .5f;

        private void Play(string clip, float speed = 1f)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            animator.speed = Mathf.Max(0f, speed);
            if (sequence == clip) return;
            float phase = sequence is "fire" or "spin" && clip is "fire" or "spin"
                ? animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f : 0f;
            sequence = clip;
            animator.Play(Animator.StringToHash("Base Layer." + clip), 0, phase);
        }

        public override bool CanTakeDamageOfType(DamageType type) => true;
        public override bool DeflectProjectiles() => false;
        public override void OnBleedEffect(Vector3 hit, float size = 1f) => Ricochet(hit, transform.up);

        public override void TakeDamage(float damage) { if (!IsDead) base.TakeDamage(ScaleDamage(damage)); }
        public override void TakeDamage(float damage, DamageType type) { if (!IsDead) base.TakeDamage(ScaleDamage(damage), type); }
        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal)
        {
            if (IsDead) return;
            if (damage > 0f) Ricochet(point, normal);
            base.TakeDamage(ScaleDamage(damage), type, point, normal);
        }

        private float ScaleDamage(float damage)
        {
            if (Kind == TurretKind.Sentry && !On && damage >= 0f) TriggerSentry();
            return !On && Kind != TurretKind.Sentry ? damage * .1f : damage;
        }

        protected override void OnTakeDamage(float damage)
        {
            if (CurrentHealth <= 0f || damage <= 0f) return;
            if (On && Kind != TurretKind.Sentry && CurrentHealth <= 10f) berserk = true;
            Ricochet(GunPosition, transform.up);
        }

        private void TriggerSentry()
        {
            if (sentryTriggered || IsDead) return;
            sentryTriggered = true;
            Begin(State.Deploy);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsNetworkReplica) return;
            if (Kind != TurretKind.Sentry || On) return;
            var other = collision.transform;
            if (other.GetComponentInParent<GNPC>() != null || other.GetComponentInParent<VRRig>() != null ||
                GlobalGorillaTransform != null && other.root == GlobalGorillaTransform.root) TriggerSentry();
        }

        public override void Gib() { if (!IsDead) ForceKill(); }

        private const string AudioRoot = "assets/bundledassets/gphys/audio/turret/";
        private const string EffectsRoot = "assets/bundledassets/gphys/models/turrets/effects/";
        private AudioSource machine, weapon, hum;
        private AudioClip alertSound, deploySound, pingSound, spinUpSound, spinDownSound, activeSound;
        private AudioClip[] fireSounds, deathSounds;
        private Material flashMaterial, smokeMaterial;
        private MeshRenderer eye;
        private float eyeBrightness, diedAt, nextDeathEffect;
        private int ricochetFrame = -1;
        private bool pendingShot;
        private MaterialPropertyBlock eyeProperties;
        private static readonly int Tint = Shader.PropertyToID("_Tint");

        private void InitializeEffects()
        {
            eyeProperties = new MaterialPropertyBlock();
            AudioClip Clip(string name) => Plugin.Instance.LoadAsset<AudioClip>(AudioRoot + "turr_" + name + ".wav");
            machine = SoundSource();
            weapon = SoundSource();
            hum = SoundSource();
            hum.loop = true;
            hum.volume = .5f;
            alertSound = Clip("tu_alert");
            deploySound = Clip("tu_deploy");
            pingSound = Clip("tu_ping");
            spinUpSound = Clip("tu_spinup");
            spinDownSound = Clip("tu_spindown");
            activeSound = Clip("tu_active2");
            fireSounds = Kind == TurretKind.Large ? new[] { Clip("tu_fire1") } : Enumerable.Range(1, 3)
                .Select(i => Plugin.Instance.LoadAsset<AudioClip>(AudioRoot + "hks" + i + ".wav")).ToArray();
            deathSounds = new[] { Clip("tu_die"), Clip("tu_die2"), Clip("tu_die3") };
            flashMaterial = Plugin.Instance.LoadAsset<Material>(EffectsRoot + "muzzleflash.mat");
            smokeMaterial = Plugin.Instance.LoadAsset<Material>(EffectsRoot + "smoke.mat");
            if (Kind != TurretKind.Large) return;
            var anchor = GetComponentsInChildren<Transform>(true).FirstOrDefault(bone => bone.name == "TurretEye");
            var material = Plugin.Instance.LoadAsset<Material>(EffectsRoot + "flare3.mat");
            if (anchor == null || material == null) return;
            eye = Controller.CreateSprite("Turret eye glow", material, anchor.position, .13f);
            eye.transform.SetParent(anchor, true);
            eye.enabled = false;
        }

        private AudioSource SoundSource()
        {
            var source = gameObject.AddEmitter();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 2f;
            source.maxDistance = 45f;
            return source;
        }

        private void Sound(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null || machine == null) return;
            machine.pitch = pitch;
            machine.PlayOneShot(clip, volume);
        }

        private void StartHum()
        {
            if (hum == null || activeSound == null || hum.isPlaying) return;
            hum.clip = activeSound;
            hum.Play();
        }

        private void Ping()
        {
            if (Time.time < nextPing) { eyeBrightness = Mathf.MoveTowards(eyeBrightness, 0f, .12f); return; }
            nextPing = Time.time + 1f;
            Sound(pingSound);
            EyeOn();
        }

        private void EyeOn() => eyeBrightness = 1f;

        private void UpdateEye()
        {
            if (eye == null) return;
            eye.enabled = eyeBrightness > .01f;
            Controller.OrientSprite(eye.transform);
            eyeProperties.SetColor(Tint, new Color(1f, 0f, 0f, eyeBrightness));
            eye.SetPropertyBlock(eyeProperties);
        }

        protected internal override float PossessedAttackInterval => .11f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !muzzle) return false;
            if (!On) Deploy();
            ShootAlong(aim);
            return true;
        }

        private void Shoot()
        {
            if (muzzle) ShootAlong(muzzle.forward);
        }

        private void ShootAlong(Vector3 direction)
        {
            var shooting = ShootLibrary.Instance;
            var config = shooting?.GetBulletConfig(BulletType.Defense);
            if (config == null || muzzle == null || !On) return;
            var ignored = new List<Transform> { transform };
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                if (npc != null && npc != this && !Hostile(npc.transform)) ignored.Add(npc.transform);
            float damage = Kind == TurretKind.Large ? 10f : Kind == TurretKind.Mini ? 5f : 4f;
            shooting.FireShot(BulletType.Defense, muzzle.position, muzzle.position + direction, transform,
                (hit, amount, _) => RetroPlayerTargets.DamageRemote(hit, amount, Kind.ToString() + " Turret", this, GTHealth.DamageType.Bullet),
                damage / config.damage, ignored);
            var sound = fireSounds[Random.Range(0, fireSounds.Length)];
            if (sound != null) weapon.PlayOneShot(sound);
            var flash = Controller.CreateSprite("Turret muzzle flash", flashMaterial, muzzle.position + muzzle.forward * .02f, .22f);
            if (flash != null) Destroy(flash.gameObject, .045f);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, GunPosition, 1f, .25f, true);
        }

        private void Ricochet(Vector3 position, Vector3 normal)
        {
            if (ricochetFrame == Time.frameCount) return;
            ricochetFrame = Time.frameCount;
            Usings.SpawnRic(position, normal.sqrMagnitude > .001f ? Quaternion.LookRotation(normal) : Quaternion.identity);
        }

        protected override void OnDie()
        {
            state = State.Dying;
            enemy = null;
            pendingShot = false;
            diedAt = Time.time;
            hum?.Stop();
            Sound(deathSounds[Random.Range(0, deathSounds.Length)]);
            goalPitch = ceilingMounted ? 90f : -15f;
            if (Kind == TurretKind.Sentry)
            {
                yaw = pitch = goalYaw = goalPitch = 0f;
                transform.Rotate(0f, Random.Range(0, 3) * 120f, 0f, Space.Self);
                foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
            }
            Play("die");
            EyeOn();
        }

        private void TurretDeath()
        {
            if (state == State.Dead) return;
            float age = Time.time - diedAt;
            pitch = Mathf.MoveTowards(pitch, goalPitch, 30f * Time.deltaTime);
            ApplyAim();
            eyeBrightness = Mathf.MoveTowards(eyeBrightness, 0f, 1.2f * Time.deltaTime);
            UpdateEye();
            if (Time.time >= nextDeathEffect)
            {
                nextDeathEffect = Time.time + .15f;
                if (age < Random.Range(0f, Kind == TurretKind.Sentry ? 8f : 5f)) Ricochet(GunPosition, Random.onUnitSphere);
                if (age < Random.Range(0f, 2f))
                {
                    var smoke = Controller.CreateSprite("Turret smoke", smokeMaterial, GunPosition + Random.insideUnitSphere * .12f, .4f);
                    if (smoke != null) smoke.gameObject.AddComponent<TurretSmoke>().Initialize(smoke);
                }
            }
            if (age < Mathf.Max(5f, ClipLength("die")) || Mathf.Abs(pitch - goalPitch) > .01f) return;
            state = State.Dead;
            if (animator != null) animator.speed = 0f;
        }
    }

    internal sealed class TurretSmoke : MonoBehaviour
    {
        private MeshRenderer sprite;
        private float expires;
        private MaterialPropertyBlock properties;
        internal void Initialize(MeshRenderer renderer) { sprite = renderer; expires = Time.time + 1.5f; properties = new MaterialPropertyBlock(); }
        private void Update()
        {
            if (Time.time >= expires) { Destroy(gameObject); return; }
            transform.position += Vector3.up * (.25f * Time.deltaTime);
            transform.localScale += Vector3.one * (.22f * Time.deltaTime);
            Controller.OrientSprite(transform);
            properties.SetColor("_Tint", new Color(.3f, .3f, .3f, (expires - Time.time) / 1.5f));
            sprite.SetPropertyBlock(properties);
        }
    }
}
