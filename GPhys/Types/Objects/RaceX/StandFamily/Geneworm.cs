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

using GPhys.PhysNetwork;
using System;
using System.Collections.Generic;
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.SceneManagement;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.StandFamily
{
    public sealed class Geneworm : GNPC
    {
        private enum Activity { Entry, Idle, Slash, Spit, Spawn, Pain, EyePain, Mad, Scream, Dead }

        internal const float Unit = .019f;

        private static readonly Vector3 HullMin = new(-436.67f * Unit, -331.74f * Unit, -720.49f * Unit);
        private static readonly Vector3 HullMax = new(425.29f * Unit, 355.68f * Unit, 164.85f * Unit);
        private const float EyeOffset = 300f * Unit;

        internal const float Health = 90f;
        internal const float SpitDamage = 20f;
        private const string Attacker = "Gene Worm";

        private const float SlashLeftDamage = 30f;
        private const float SlashRightDamage = 30f;
        private const float SlashCenterDamage = 30f;
        private const float SlashReach = 420f * Unit;

        private const float SpitDuration = 2f;
        private const float CloudSpeed = 1000f * Unit;
        private const float CloudInterval = .1f;
        private const float HeadYawLimit = 10f;

        private const float EntryTime = 180f / 13f;
        private const float IdleTime = 120f / 30f;
        private const float Melee1Time = 74f / 45f;
        private const float Melee2Time = 90f / 35f;
        private const float Melee3Time = 50f / 27f;
        private const float DAttackTime = 132f / 25f;
        private const float EyePainTime = 60f / 28f;
        private const float BigPain1Time = 75f / 30f;
        private const float BigPain2Time = 140f / 20f;
        private const float BigPain3Time = 130f / 23f;
        private const float BigPain4Time = 165f / 25f;
        private const float MadTime = 60f / 35f;
        private const float ScreamTime = 132f / 25f;
        private const float DeathTime = 163f / 8f;

        private const float Melee1On = 40f / 74f, Melee1Off = 48f / 74f;
        private const float Melee2On = 50f / 90f, Melee2Off = 58f / 90f;
        private const float Melee3On = 30f / 50f, Melee3Off = 38f / 50f;
        private const float SpitStart = 48f / 132f;          
        private const float LaunchSpawnEvent = 105f / 165f;       
        private const float HitWallEvent = 34f / 60f;             

        private const string AudioPath = "assets/bundledassets/gphys/audio/geneworm/";

        private const string HeadControlBone = "Bone07";
        private const string MouthBone = "Bone95";            
        private const string OrificeBone = "orfice_attach";       
        private const string RightEyeBone = "Bone132";            
        private const string LeftEyeBone = "Bone134";             

        private const float EyeLightRadius = 48f;
        private static readonly Color32 EyeLightColour = new(128, 255, 128, 255);

        private const float PartRadius = 70f * Unit;

        private RaycastHit[] hits = new RaycastHit[32];

        private Animator animator;
        private AudioSource voice;
        private Transform enemy, mouth, orifice, leftEye, rightEye, headControl;
        private Activity activity;
        private string sequence;
        private GameObject leftEyeGlow, rightEyeGlow;

        private float actionEnd, eventAt, secondEventAt, nextIdle, nextAttack;
        private bool eventPending, secondEventPending;
        private bool spitting;
        private float spitStart, nextCloud;
        private float headYaw;
        private Vector3 targetPosition;
        private GenewormSpawn orificeGlow;
        private int slashSide;

        private bool leftEyeHit, rightEyeHit, orificeHit, getMad, hasEntered, spawningTrooper;
        private float orificeOpenTime, takeHitTime, madDelayTime, nextMeleeTime, nextRangeTime;
        private float lastSparkTime = -1f;
        private int hitTimes;

        internal const int MaxHitTimes = 4;
        internal const float OrificeOpenDuration = 20f;

        internal bool LeftEyeHit => leftEyeHit;
        internal bool RightEyeHit => rightEyeHit;
        internal int HitTimes => hitTimes;

        internal bool OrificeOpen =>
            leftEyeHit && rightEyeHit && !orificeHit && Time.time <= orificeOpenTime;

        public override string NpcClass => "Race-X";
        public override string GetCurrentState() => activity.ToString();
        public override Vector3 EyePosition() => mouth ? mouth.position : transform.position + Vector3.up * EyeOffset;
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * (EyeOffset * .5f);
        public override Color GetBloodColor() => new(.33f, .55f, .07f);
        public override Vector3 GetHullMins() => HullMin;
        public override Vector3 GetHullMaxs() => HullMax;

        public override void OnHitByObject(float mass, Vector3 basePos) { }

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
            FindAttachments();
            GenewormEffects.Precache();
            LightEyes();

            GibType = "AlienGib";
            targetPosition = transform.position + transform.forward * 10f;

            PlayVoice("geneworm_entry");
            StartAction(Activity.Entry, "entry", EntryTime);
            base.InitializeGNPC();
        }

        private void FindAttachments()
        {
            foreach (var bone in GetComponentsInChildren<Transform>(true))
            {
                switch (bone.name)
                {
                    case HeadControlBone: headControl = bone; break;
                    case MouthBone: mouth = bone; break;
                    case OrificeBone: orifice = bone; break;
                    case LeftEyeBone: leftEye = bone; break;
                    case RightEyeBone: rightEye = bone; break;
                }
            }
            if (!mouth) mouth = transform;
            if (!orifice) orifice = mouth;
            if (!leftEye) leftEye = mouth;
            if (!rightEye) rightEye = mouth;
        }

        private void LightEyes()
        {
            if (!leftEyeGlow && leftEye) leftEyeGlow = EyeGlow("GeneWormLeftEye", leftEye);
            if (!rightEyeGlow && rightEye) rightEyeGlow = EyeGlow("GeneWormRightEye", rightEye);
        }

        private GameObject EyeGlow(string name, Transform anchor)
        {
            var glow = new GameObject(name);
            glow.transform.SetParent(anchor, false);
            glow.transform.localPosition = Vector3.zero;
            GenewormEffects.ELight(glow, EyeLightRadius, EyeLightColour, 6f);
            return glow;
        }

        internal sealed class AnimSoundRelay : MonoBehaviour
        {
            internal Geneworm owner;

            private void PlayAnimSound(string sound)
            {
                if (owner) owner.PlayVoice(sound);
            }
        }

        private static bool Hostile(Transform target)
        {
            if (!AGrunt.IsAlive(target)) return false;
            if (!target.TryGetComponent<GNPC>(out var npc)) return RetroPlayerTargets.IsPlayer(target);
            return !(npc is Geneworm);
        }

        private static Vector3 AimAt(Transform target) =>
            target.TryGetComponent<GNPC>(out var npc) ? npc.WorldSpaceCenter() : target.position;

        internal bool Trace(Vector3 start, Vector3 direction, float distance, float radius, out RaycastHit nearest)
        {
            int count;
            while (true)
            {
                count = radius > 0f
                    ? Physics.SphereCastNonAlloc(start, radius, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    : Physics.RaycastNonAlloc(start, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (count < hits.Length) break;
                Array.Resize(ref hits, hits.Length * 2);
            }
            nearest = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider || hit.distance >= best || OwnsCollider(hit.collider)) continue;
                best = hit.distance;
                nearest = hit;
            }
            return nearest.collider;
        }

        internal bool OwnsCollider(Collider collider) =>
            collider.transform.IsChildOf(transform) ||
            (collider.attachedRigidbody && collider.attachedRigidbody.transform.IsChildOf(transform));

        internal void DamageAttackHit(Collider collider, float damage, DamageType type)
        {
            if (!collider || OwnsCollider(collider)) return;
            var npc = collider.GetComponentInParent<GNPC>();
            if (npc)
            {
                if (npc != this && !npc.IsDead) npc.TakeDamage(damage, type, Attacker);
                return;
            }
            RetroPlayerTargets.DamageHit(collider, damage, type, Attacker);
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
                float priority = 80f - delta.magnitude;
                if (priority <= score) return;
                best = candidate;
                score = priority;
            }
        }

        protected override void Think()
        {
            SetNextThink(.1f);
            if (IsDead || !canThink) return;
            if (Time.time < actionEnd) return;
            FinishAction();

            if (getMad)
            {
                getMad = false;
                StartAction(Activity.Mad, "mad", MadTime, HitWallEvent);
                return;
            }

            if (leftEyeHit && rightEyeHit)
            {
                if (Time.time <= orificeOpenTime && !orificeHit)
                {
                    PlayVoice("geneworm_final_pain2");
                    StartAction(Activity.Pain, "bigpain2", BigPain2Time);
                    return;
                }

                orificeOpenTime = Time.time;

                if (!spawningTrooper)
                {
                    spawningTrooper = true;
                    PlayVoice("geneworm_final_pain4");
                    StartAction(Activity.Spawn, "bigpain4", BigPain4Time, LaunchSpawnEvent);
                    return;
                }

                leftEyeHit = rightEyeHit = orificeHit = false;
                spawningTrooper = false;
                LightEyes();
            }

            if (!Hostile(enemy)) enemy = Look();

            if (enemy)
            {
                targetPosition = enemy.position + Vector3.up * (24f * Unit);
                if (ClawAttack()) return;

                if (hitTimes > 1 && Time.time > madDelayTime &&
                    Random.Range(0, Mathf.Max(1, MaxHitTimes - hitTimes)) == 0 && CanSee(enemy))
                {
                    madDelayTime = Time.time + 15f;
                    StartAction(Activity.Mad, "mad", MadTime, HitWallEvent);
                    return;
                }
            }

            EnterIdle();
            if (Time.time < nextIdle) return;
            nextIdle = Time.time + 6f;
            PlayVoice("geneworm_idle" + Random.Range(1, 5), Random.Range(95, 106) / 100f);
        }

        private void EnterIdle()
        {
            activity = Activity.Idle;
            Play(IdleSequence());
        }

        private string IdleSequence() => hitTimes switch
        {
            0 => "idlepain",
            1 => "idlepain2",
            2 => "idlepain3",
            _ => "idle"
        };

        protected internal override float PossessedAttackInterval => DAttackTime;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || Time.time < actionEnd || IsDead) return false;
            targetPosition = PossessionAimPoint(aim, 55f);
            PlayVoice("geneworm_beam_attack");
            StartAction(Activity.Spit, "dattack1", DAttackTime, SpitStart);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (Time.time >= actionEnd && !IsDead) Slash();
            return true;
        }

        private bool ClawAttack()
        {
            if (!enemy || Time.time < nextMeleeTime || !CanSee(enemy)) return false;

            var flat = Vector3.ProjectOnPlane(AimAt(enemy) - transform.position, Vector3.up);
            float yawDelta = Mathf.DeltaAngle(transform.eulerAngles.y,
                Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg);

            if (Time.time > nextRangeTime)
            {
                string spit = yawDelta >= 10f ? "dattack2" : yawDelta > -10f ? "dattack1" : "dattack3";
                PlayVoice("geneworm_beam_attack");
                StartAction(Activity.Spit, spit, DAttackTime, SpitStart);
                nextRangeTime = Time.time + Random.Range(10f, 15f);
                nextMeleeTime = Time.time + Random.Range(3f, 5f);
                return true;
            }

            if (flat.magnitude >= SlashReach) return false;

            if (AimAt(enemy).y <= transform.position.y)
            {
                slashSide = 0;
                StartAction(Activity.Slash, "melee3", Melee3Time, Melee3On, Melee3Off);
            }
            else if (yawDelta >= 10f)
            {
                slashSide = -1;
                PlayVoice("geneworm_attack_mounted_rocket");
                StartAction(Activity.Slash, "melee1", Melee1Time, Melee1On, Melee1Off);
            }
            else if (yawDelta > -2f)
            {
                slashSide = 0;
                PlayVoice("geneworm_big_attack_forward");
                StartAction(Activity.Slash, "melee3", Melee3Time, Melee3On, Melee3Off);
            }
            else
            {
                slashSide = 1;
                PlayVoice("geneworm_attack_mounted_gun");
                StartAction(Activity.Slash, "melee2", Melee2Time, Melee2On, Melee2Off);
            }

            nextMeleeTime = Time.time + Random.Range(3f, 5f);
            return true;
        }

        private void Slash()
        {
            switch (Random.Range(0, 3))
            {
                case 1:
                    slashSide = 1;
                    PlayVoice("geneworm_attack_mounted_gun");
                    StartAction(Activity.Slash, "melee2", Melee2Time, Melee2On, Melee2Off);
                    break;
                case 2:
                    slashSide = 0;
                    PlayVoice("geneworm_big_attack_forward");
                    StartAction(Activity.Slash, "melee3", Melee3Time, Melee3On, Melee3Off);
                    break;
                default:
                    slashSide = -1;
                    PlayVoice("geneworm_attack_mounted_rocket");
                    StartAction(Activity.Slash, "melee1", Melee1Time, Melee1On, Melee1Off);
                    break;
            }
        }

        private void HandleAnimEvent()
        {
            switch (activity)
            {
                case Activity.Spit:
                    spitting = true;
                    spitStart = Time.time;
                    break;
                case Activity.Slash: SlashHit(); break;
                case Activity.Spawn: LaunchSpawn(); break;
                case Activity.Mad: HitWall(); break;
            }
        }

        private void SlashHit()
        {
            var origin = transform.position + Vector3.up * (EyeOffset * .5f);
            var direction = (transform.forward + transform.right * (slashSide * .6f)).normalized;
            float damage = slashSide < 0 ? SlashLeftDamage : slashSide > 0 ? SlashRightDamage : SlashCenterDamage;
            if (!Trace(origin, direction, SlashReach, 3f, out var hit)) return;

            DamageAttackHit(hit.collider, damage, DamageType.Crush);
        }

        private void HitWall()
        {
            var player = GlobalGorillaTransform;
            var local = GorillaLocomotion.GTPlayer.Instance;
            if (player && local && local.headCollider) player = local.headCollider.transform;
            if (player && GTHealth.Instance &&
                (player.position - transform.position).sqrMagnitude <= 2048f * Unit * (2048f * Unit))
                GTHealth.Instance.DoLaunch(Vector3.up * .6f);
        }

        private void LaunchSpawn()
        {
            if (!orificeGlow || orificeGlow.Launched) return;
            var clip = GenewormEffects.Debris("beamstart7");
            if (clip && voice) { voice.pitch = Random.Range(95, 106) / 100f; voice.PlayOneShot(clip); }

            orificeGlow.Launch(orificeGlow.transform.position, transform.forward,
                (Random.Range(0, 51) + 300f) * Unit, 2f);
            orificeGlow = null;
        }

        protected override void Update()
        {
            base.Update();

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

            if (IsDead) return;
            if (!hasEntered && activity != Activity.Entry) hasEntered = true;
            TrackHead();

            if (!spitting) return;
            if (Time.time - spitStart > SpitDuration) { spitting = false; return; }
            if (Time.time < nextCloud) return;
            nextCloud = Time.time + CloudInterval;

            var origin = EyePosition();
            var aim = isBeingMindControlled ? (targetPosition - origin).normalized : enemy
                ? (AimAt(enemy) - origin).normalized + new Vector3(0f, Random.Range(-.01f, .01f), 0f)
                : transform.forward;
            aim = aim.normalized;
            SpawnCloud(origin, aim * CloudSpeed);
            GenewormEffects.Spray(this, origin, aim, 3, 300f * Unit);
        }

        private void TrackHead()
        {
            var origin = EyePosition();
            var flat = Vector3.ProjectOnPlane(targetPosition - origin, Vector3.up);
            if (flat.sqrMagnitude < .0001f) return;
            float wanted = Mathf.DeltaAngle(transform.eulerAngles.y,
                Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg);
            headYaw = Mathf.MoveTowards(headYaw, Mathf.Clamp(wanted, -HeadYawLimit, HeadYawLimit),
                45f * Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (IsDead || !headControl || headControl == transform) return;
            headControl.localRotation *= Quaternion.Euler(0f, headYaw, 0f);
        }

        private GeneWormCloud SpawnCloud(Vector3 origin, Vector3 velocity)
        {
            GenewormEffects.Precache();
            return GenewormEffects.Cloud
                ? GeneWormCloud.Create(this, origin, velocity)
                : null;
        }

        internal sealed class GeneWormCloud : MonoBehaviour
        {
            private const float FadeTime = 35f;
            private const float StartScale = .5f;
            private const float EndScale = 4.5f;
            private const float Tick = .1f;
            private const float FadeSteps = 16f;
            private static readonly Color32 Colour = new(0, 255, 0, 255);

            internal float damage = SpitDamage;

            private Geneworm owner;
            private Transform sprite;
            private MeshFilter surface;
            private Vector3 velocity;
            private float scale = StartScale;
            private float alpha = 1f;
            private float nextTick;
            private bool spent;

            internal static GeneWormCloud Create(Geneworm owner, Vector3 origin, Vector3 velocity)
            {
                var obj = new GameObject("GeneWormCloud");
                obj.transform.position = origin;
                if (owner.gameObject.scene != obj.scene)
                    SceneManager.MoveGameObjectToScene(obj, owner.gameObject.scene);

                var cloud = obj.AddComponent<GeneWormCloud>();
                cloud.owner = owner;
                cloud.velocity = velocity;
                cloud.nextTick = Time.time;

                var billboard = GenewormEffects.Sprite("Sprite", GenewormEffects.Cloud,
                    GenewormEffects.BallSmokeWidth * StartScale, obj.transform, Colour);
                cloud.sprite = billboard.transform;
                cloud.surface = billboard.GetComponent<MeshFilter>();
                return cloud;
            }

            private void FixedUpdate()
            {
                if (spent) return;
                if (!owner) { Destroy(gameObject); return; }

                float step = velocity.magnitude * Time.fixedDeltaTime;
                if (step > 0f &&
                    owner.Trace(transform.position, velocity.normalized, step, .15f, out var hit))
                {
                    Splash(hit);
                    return;
                }
                transform.position += velocity * Time.fixedDeltaTime;

                if (Time.time < nextTick) return;
                nextTick = Time.time + Tick;
                RunCloud();
            }

            private void RunCloud()
            {
                scale += (EndScale - 2f) / FadeTime;
                alpha = Mathf.Max(7f / 255f, alpha - (255f - 7f) / 255f / FadeTime);

                if (scale >= EndScale) { Destroy(gameObject); return; }

                if (sprite)
                    GenewormEffects.SetUnitScale(sprite, GenewormEffects.BallSmokeWidth * scale);
                if (surface)
                {
                    var faded = (Color)Colour;
                    faded.a = Mathf.Round(alpha * FadeSteps) / FadeSteps;
                    surface.sharedMesh = GenewormEffects.Quad(faded);
                }
            }

            private void Splash(RaycastHit hit)
            {
                if (owner.OwnsCollider(hit.collider)) return;
                spent = true;
                owner.DamageAttackHit(hit.collider, damage, DamageType.Acid);

                GenewormEffects.Spray(owner, hit.point, hit.normal, 6, 220f * Unit);
                DecalSystem.Project(hit, "scorch" + Random.Range(1, 3), 64f * Unit);
                Destroy(gameObject);
            }
        }

        private void StartAction(Activity next, string clip, float duration, float impact = -1f, float second = -1f)
        {
            activity = next;
            actionEnd = Time.time + duration;
            eventPending = impact >= 0f;
            eventAt = Time.time + impact * duration;
            secondEventPending = second >= 0f;
            secondEventAt = Time.time + second * duration;
            Play(clip, true);
        }

        private void FinishAction()
        {
            if (actionEnd <= 0f) return;
            eventPending = secondEventPending = false;
            actionEnd = 0f;
            EnterIdle();
        }

        internal enum HitPart { Body, LeftEye, RightEye, Orifice }

        internal void DamagePart(HitPart part, float damage) =>
            DamagePart(part, damage, AttachmentOf(part));

        internal void DamagePart(HitPart part, float damage, Vector3 point)
        {
            if (IsDead || !(damage > 0f) || float.IsInfinity(damage)) return;
            string context = FormattableString.Invariant($"{(int)part};{point.x};{point.y};{point.z}");
            if (!PhysNetworking.RouteDamageToPossession(this, damage, DamageType.Normal, Attacker, context))
                ApplyPartDamage(part, damage, point);
        }

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (context == null) { ApplyPartDamage(HitPart.Body, amount, WorldSpaceCenter()); return; }
            var fields = context.Split(';');
            if (fields.Length == 4 && int.TryParse(fields[0], out int part) && part is >= 0 and <= (int)HitPart.Orifice &&
                PhysNetworking.TryParseNetworkFloat(fields[1], out float x) &&
                PhysNetworking.TryParseNetworkFloat(fields[2], out float y) &&
                PhysNetworking.TryParseNetworkFloat(fields[3], out float z))
                ApplyPartDamage((HitPart)part, amount, new Vector3(x, y, z));
        }

        private void ApplyPartDamage(HitPart part, float damage, Vector3 point)
        {
            if (IsDead || !(damage > 0f) || float.IsInfinity(damage)) return;
            if (part == HitPart.Body)
            {
                Ricochet(point);
                return;
            }

            if (Time.time <= takeHitTime) return;

            if (part != HitPart.Orifice)
            {
                if (!hasEntered) { Ricochet(point); return; }
                if (leftEyeHit && rightEyeHit || getMad) return;
            }

            switch (part)
            {
                case HitPart.LeftEye:
                    if (leftEyeHit) { Ricochet(point); return; }
                    leftEyeHit = true;
                    EyePutOut(point);
                    return;

                case HitPart.RightEye:
                    if (rightEyeHit) { Ricochet(point); return; }
                    rightEyeHit = true;
                    EyePutOut(point);
                    return;

                case HitPart.Orifice:
                    if (!OrificeOpen) return;
                    SetHealth(CurrentHealth - damage);
                    BloodSystem.SplashBlood(point, .6f);
                    if (CurrentHealth > 0f) return;
                    OrificeEmptied(point);
                    return;
            }
        }

        private void Ricochet(Vector3 point)
        {
            if (Mathf.Approximately(lastSparkTime, Time.time)) return;
            lastSparkTime = Time.time;
            GenewormEffects.Sparks(this, point);
        }

        private void EyePutOut(Vector3 point)
        {
            BloodSystem.SplashBlood(point, 1.2f);
            if (leftEyeHit && leftEyeGlow) { Destroy(leftEyeGlow); leftEyeGlow = null; }
            if (rightEyeHit && rightEyeGlow) { Destroy(rightEyeGlow); rightEyeGlow = null; }

            PlayVoice("geneworm_shot_in_eye");

            if (leftEyeHit && rightEyeHit)
            {
                orificeHit = false;
                orificeOpenTime = Time.time + OrificeOpenDuration;
                LightOrifice();
                takeHitTime = Time.time + BigPain1Time;
                PlayVoice("geneworm_final_pain1");
                StartAction(Activity.Pain, "bigpain1", BigPain1Time);
            }
            else
            {
                getMad = true;
                takeHitTime = Time.time + EyePainTime;
                StartAction(Activity.EyePain, rightEyeHit ? "eyepain2" : "eyepain1", EyePainTime);
            }
        }

        private void OrificeEmptied(Vector3 point)
        {
            orificeHit = true;
            hitTimes++;
            BloodSystem.SplashBlood(point, 2f);
            SetHealth(maxHealth);

            if (hitTimes >= MaxHitTimes)
            {
                SetHealth(0f);
                ForceKill(Attacker);
                return;
            }

            takeHitTime = Time.time + BigPain3Time;
            PlayVoice("geneworm_final_pain3");
            StartAction(Activity.Pain, "bigpain3", BigPain3Time);
        }

        public override void TakeDamage(float damage, DamageType type, string damager) =>
            DamagePart(HitPart.Body, damage, WorldSpaceCenter());

        public override void TakeDamage(float damage, DamageType type) => TakeDamage(damage, type, Attacker);

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal) =>
            TakeDamage(damage, type, point, normal, Attacker);

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal, string damager) =>
            DamagePart(PartAt(point), damage, point);

        internal Vector3 AttachmentOf(HitPart part) => part switch
        {
            HitPart.LeftEye => leftEye ? leftEye.position : transform.position,
            HitPart.RightEye => rightEye ? rightEye.position : transform.position,
            HitPart.Orifice => orifice ? orifice.position : transform.position,
            _ => WorldSpaceCenter()
        };

        internal HitPart PartAt(Vector3 point)
        {
            var part = HitPart.Body;
            float best = PartRadius * PartRadius;
            foreach (var candidate in new[] { HitPart.LeftEye, HitPart.RightEye, HitPart.Orifice })
            {
                float distance = (AttachmentOf(candidate) - point).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                part = candidate;
            }
            return part;
        }

        protected override void OnTakeDamage(float damage) { }

        private void LightOrifice()
        {
            if (orificeGlow) return;
            orificeGlow = GenewormSpawn.Create(this, orifice ? orifice : transform);
        }

        internal void ForgetOrifice(GenewormSpawn spawn)
        {
            if (orificeGlow == spawn) orificeGlow = null;
        }

        protected override void OnDie()
        {
            activity = Activity.Dead;
            eventPending = secondEventPending = false;
            spitting = false;
            if (orificeGlow) Destroy(orificeGlow.gameObject);
            orificeGlow = null;
            if (leftEyeGlow) Destroy(leftEyeGlow);
            if (rightEyeGlow) Destroy(rightEyeGlow);
            leftEyeGlow = rightEyeGlow = null;
            foreach (var cloud in FindObjectsByType<GeneWormCloud>(FindObjectsSortMode.None))
                if (cloud) Destroy(cloud.gameObject);
            PlayVoice("geneworm_death");
            Play("death", true);
            actionEnd = Time.time + DeathTime;
        }

        public override void HandleForceChangeState(string newState)
        {
            if (IsDead || !Enum.TryParse<Activity>(newState, true, out var next)) return;
            switch (next)
            {
                case Activity.Idle: FinishAction(); break;
                case Activity.Entry: StartAction(next, "entry", EntryTime); break;
                case Activity.Slash: Slash(); break;
                case Activity.Spit:
                    StartAction(next, "dattack" + Random.Range(1, 4), DAttackTime, SpitStart);
                    break;
                case Activity.Spawn:
                    LightOrifice();
                    StartAction(next, "bigpain4", BigPain4Time, LaunchSpawnEvent);
                    break;
                case Activity.Mad: StartAction(next, "mad", MadTime, HitWallEvent); break;
                case Activity.Scream:
                    StartAction(next, Random.value < .5f ? "scream1" : "scream2", ScreamTime);
                    break;
                case Activity.EyePain:
                    StartAction(next, Random.value < .5f ? "eyepain1" : "eyepain2", EyePainTime);
                    break;
                case Activity.Pain: StartAction(next, "bigpain1", BigPain1Time); break;
            }
        }

        protected override void HandleStateChange()
        {
            if (activity == Activity.Idle) EnterIdle();
        }

        private void Play(string clip, bool restart = false)
        {
            if (!animator) return;
            if (!restart && clip == sequence) return;
            sequence = clip;
            animator.CrossFadeInFixedTime("Base Layer." + clip, .2f, 0, 0f);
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
            "idlepain" => 120f / 35f,
            "idlepain2" => 120f / 45f,
            "idlepain3" => 120f / 60f,
            "melee1" => Melee1Time,
            "melee2" => Melee2Time,
            "melee3" => Melee3Time,
            "dattack1" => DAttackTime,
            "dattack2" => DAttackTime,
            "dattack3" => DAttackTime,
            "eyepain1" => EyePainTime,
            "eyepain2" => EyePainTime,
            "bigpain1" => BigPain1Time,
            "bigpain2" => BigPain2Time,
            "bigpain3" => BigPain3Time,
            "bigpain4" => BigPain4Time,
            "mad" => MadTime,
            "scream1" => ScreamTime,
            "scream2" => ScreamTime,
            "death" => DeathTime,
            "entry" => EntryTime,
            _ => importedDuration
        };

        internal static bool LoopingSequence(string clip) => clip.ToLowerInvariant()
            is "idle" or "idlepain" or "idlepain2" or "idlepain3";
    }
}
