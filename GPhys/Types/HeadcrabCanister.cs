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
using GPhys.PhysNetwork;
using GPhys.Types.Objects;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    [System.Flags]
    public enum HeadcrabCanisterFlags
    {
        NoImpactSound = 1,
        NoLaunchSound = 2,
        StartImpacted = 4096,
        LandAtInitialPosition = 8192,
        WaitForInputToOpen = 16384,
        WaitForInputToSpawnHeadcrabs = 32768,
        NoSmoke = 65536,
        NoShake = 131072,
        RemoveOnImpact = 262144,
        NoImpactEffects = 524288
    }

    // env_headcrabcanister.cpp. valve's drops out of the sky in a dead straight line, spinning, and does not care what is in the way.
    public class HeadcrabCanister : MonoBehaviour
    {
        const float HU = HL2Props.HU;
        const float ROTATION_SPEED = 90f, INNER_RADIUS_FRACTION = .25f, ENV_HEADCRABCANISTER_INCOMING_SOUND_TIME = 1f, ENV_HEADCRABCANISTER_TRAIL_TIME = 3f;

        public static GConsole.ConVar sk_env_headcrabcanister_shake_amplitude = new GConsole.ConVar("sk_env_headcrabcanister_shake_amplitude", "50", "How hard a landing headcrab canister shakes the screen.");
        public static GConsole.ConVar sk_env_headcrabcanister_shake_radius = new GConsole.ConVar("sk_env_headcrabcanister_shake_radius", "1024", "How far away a landing headcrab canister is felt on foot.");
        public static GConsole.ConVar sk_env_headcrabcanister_shake_radius_vehicle = new GConsole.ConVar("sk_env_headcrabcanister_shake_radius_vehicle", "2500", "How far away a landing headcrab canister is felt in a vehicle.");

        public static AudioClip launchSound;
        public static AudioClip explosionSound;
        public static AudioClip incomingSound;
        public static AudioClip openSound;
        public static AudioClip afterLandingSound;

        // the fgd defaults, in hammer units.
        public HeadcrabType headcrabType = HeadcrabType.Normal;
        public int headcrabCount = 6;
        public float damage = 150f, damageRadius = 750f, flightSpeed = 3000f, flightTime = 5f, smokeLifetime = 30f;
        public HeadcrabCanisterFlags canisterFlags;
        public Vector3 impactPosition;

        // everybody watches their own copy fall. only whoever called it in hurts npcs and lets crabs out.
        internal bool HasImpactAuthority = true;
        internal bool RemoveAfterLanding;

        internal bool Landed { get; private set; }
        internal bool Opened { get; private set; }
        internal Vector3 Direction { get; private set; }

        public event System.Action OnLaunched;
        public event System.Action OnImpacted;
        public event System.Action OnOpened;

        GameObject intactModel, brokenModel;
        Transform headcrabPoint;
        Collider solid;
        AudioSource body, everywhere;
        TrailRenderer trail;
        HL2FXLibrary.SmokeTrail smoke;
        Quaternion landedRotation;
        float launchTime = -1f, radius;
        bool incomingStarted, spawnedHeadcrabs, didInit;
        readonly HashSet<Object> struck = new HashSet<Object>();
        static readonly Collider[] hits = new Collider[256];

        static int WorldMask => LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

        void Awake() => InitializeCanister();

        public void InitializeCanister()
        {
            if (didInit) return;
            didInit = true;
            if (TryGetComponent<Rigidbody>(out var rb)) Destroy(rb);
            solid = GetComponent<Collider>();
            intactModel = transform.FindBone("NonExploded").gameObject;
            brokenModel = transform.FindBone("Exploded").gameObject;
            headcrabPoint = transform.Find("headcrabPoint") ? transform.Find("headcrabPoint") : transform;
            radius = solid is CapsuleCollider capsule ? capsule.height * .5f : 1.7f;
            solid.enabled = false;
            intactModel.SetActive(true);
            brokenModel.SetActive(false);

            body = TryGetComponent<AudioSource>(out var found) ? found : gameObject.AddComponent<AudioSource>();
            body.playOnAwake = false;
            body.spatialBlend = 1f;
            body.rolloffMode = AudioRolloffMode.Logarithmic;
            body.minDistance = 1f;
            // soundlevel 0: you hear it from anywhere, you just also hear where it is.
            everywhere = gameObject.AddEmitter();
            everywhere.outputAudioMixerGroup = body.outputAudioMixerGroup;
            everywhere.playOnAwake = false;
            everywhere.spatialBlend = 1f;
            everywhere.dopplerLevel = 0f;
            everywhere.rolloffMode = AudioRolloffMode.Linear;
            everywhere.minDistance = 5000f;
            everywhere.maxDistance = 10000f;
        }

        // a mapper aims these by hand. here it leans 55 degrees and comes from whichever side has open sky,
        // worked out from the landing spot alone so everyone in the room sees it come from the same way.
        static Vector3 SkyDirection(Vector3 at)
        {
            int seed = Mathf.RoundToInt(at.x * 4f) * 73856093 ^ Mathf.RoundToInt(at.z * 4f) * 19349663;
            float first = (seed & 1023) / 1024f * 360f, best = -1f;
            Vector3 found = Vector3.up;
            for (int i = 0; i < 8; i++)
            {
                Vector3 up = Quaternion.Euler(0f, first + i * 45f, 0f) * Quaternion.Euler(-55f, 0f, 0f) * Vector3.forward;
                float open = Physics.Raycast(at + up * (100f * HU), up, out var hit, 10000f * HU, WorldMask, QueryTriggerInteraction.Ignore) ? hit.distance : float.MaxValue;
                if (open <= best) continue;
                best = open;
                found = up;
                if (open == float.MaxValue) break;
            }
            return found;
        }

        public void LaunchCanister()
        {
            if (launchTime >= 0f) return;
            InitializeCanister();
            launchTime = Time.time;
            Vector3 up = SkyDirection(impactPosition);
            Direction = -up;
            landedRotation = Quaternion.LookRotation(Direction) * Quaternion.Euler(0f, 90f, 0f); // the model's nose is -x
            if (HasFlag(HeadcrabCanisterFlags.StartImpacted))
            {
                Land();
                return;
            }
            PlaceAt(0f);
            if (!HasFlag(HeadcrabCanisterFlags.NoLaunchSound) && launchSound) everywhere.PlayOneShot(launchSound, .75f);
            CreateTrail();
            OnLaunched?.Invoke();
        }

        // CEnvHeadcrabCanisterShared::GetPositionAtTime, launched from outside the world.
        void PlaceAt(float time)
        {
            float left = flightTime - Mathf.Min(time, flightTime);
            transform.SetPositionAndRotation(impactPosition - Direction * (left * flightSpeed * HU), landedRotation * Quaternion.AngleAxis(-left * ROTATION_SPEED, Vector3.right));
        }

        void Update()
        {
            if (Landed || launchTime < 0f) return;
            float time = Time.time - launchTime;
            Vector3 from = transform.position;
            PlaceAt(time);
            if (!incomingStarted && flightTime - time <= ENV_HEADCRABCANISTER_INCOMING_SOUND_TIME && !HasFlag(HeadcrabCanisterFlags.NoImpactSound))
            {
                incomingStarted = true;
                if (incomingSound)
                {
                    everywhere.Stop();
                    everywhere.PlayOneShot(incomingSound, .75f);
                }
            }
            TestForCollisionsAgainstEntities(from, transform.position);
            if (time < flightTime) return;
            Detonate();
        }

        void TestForCollisionsAgainstEntities(Vector3 from, Vector3 to)
        {
            int count = Physics.OverlapCapsuleNonAlloc(from, to, radius, hits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) Hurt(hits[i], hit => (Direction, 1f), true);
            var player = PlayerBody;
            if (!player) return;
            float along = Mathf.Clamp(Vector3.Dot(player.position - from, Direction), 0f, Vector3.Distance(from, to));
            if (Vector3.Distance(from + Direction * along, player.position) <= radius) HurtPlayer(1f, Direction, false);
        }

        // TestForCollisionsAgainstWorld: full damage in the inner quarter, then it drops off squared.
        void SplashDamage()
        {
            float reach = damageRadius * HU;
            int count = Physics.OverlapSphereNonAlloc(impactPosition, reach, hits, ~0, QueryTriggerInteraction.Ignore);
            (Vector3, float) Scale(Vector3 at)
            {
                Vector3 away = at - impactPosition;
                float left = (away.magnitude - reach) / (reach * (INNER_RADIUS_FRACTION - 1f));
                return (away.normalized, left <= 0f ? 0f : Mathf.Min(1f, left * left));
            }
            struck.Clear();
            for (int i = 0; i < count; i++) Hurt(hits[i], Scale, false);
            var player = PlayerBody;
            if (!player) return;
            var (way, scale) = Scale(player.position);
            if (scale > 0f) HurtPlayer(scale, way, true);
        }

        static Transform PlayerBody => GorillaTagger.Instance && GorillaTagger.Instance.bodyCollider ? GorillaTagger.Instance.bodyCollider.transform : null;

        void Hurt(Collider hit, System.Func<Vector3, (Vector3, float)> scale, bool flying)
        {
            if (!hit || hit.transform.IsChildOf(transform) || PhysGun.IsPlayerCollider(hit)) return; // players look after their own health
            var npc = hit.GetComponentInParent<GNPC>();
            if (npc)
            {
                if (!HasImpactAuthority || npc.IsDead || !struck.Add(npc)) return;
                var (toward, amount) = scale(npc.WorldSpaceCenter());
                if (amount > 0f) npc.TakeDamage(damage * amount, GTHealth.DamageType.Blast, hit.ClosestPointOnBounds(impactPosition), -toward, "Headcrab Canister");
                return;
            }
            var prop = hit.attachedRigidbody;
            if (!prop || prop.isKinematic || !struck.Add(prop)) return;
            var owner = prop.GetComponentInParent<NetworkedObject>();
            if (owner && !owner.isMine) return;
            var (way, force) = scale(prop.worldCenterOfMass);
            prop.AddForce(way * (750f * HU * force), ForceMode.VelocityChange); // mass * 750 as an impulse
        }

        void HurtPlayer(float scale, Vector3 way, bool shove)
        {
            if (!struck.Add(this) || !GTHealth.Instance) return;
            GTHealth.Instance.Damage(damage * scale, GTHealth.DamageType.Blast, "Headcrab Canister");
            if (!shove || GPhysGorTag.isInVehicle) return;
            way.y = Mathf.Max(way.y, .1f);
            GTHealth.Instance.DoLaunch(way.normalized * (Mathf.Lerp(250f, 1000f, scale * scale * (3f - 2f * scale)) * HU));
        }

        void Detonate()
        {
            everywhere.Stop();
            if (!HasFlag(HeadcrabCanisterFlags.NoImpactSound) && explosionSound) everywhere.PlayOneShot(explosionSound, .95f);
            if (HasFlag(HeadcrabCanisterFlags.RemoveOnImpact))
            {
                Landed = true;
                intactModel.SetActive(false);
                OnImpacted?.Invoke();
                Destroy(gameObject, Mathf.Max(ENV_HEADCRABCANISTER_TRAIL_TIME, explosionSound ? explosionSound.length : 0f));
                return;
            }
            SplashDamage();
            if (!HasFlag(HeadcrabCanisterFlags.NoShake))
                GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(impactPosition, sk_env_headcrabcanister_shake_amplitude.GetFloat(), 150f, 1f,
                    (GPhysGorTag.isInVehicle ? sk_env_headcrabcanister_shake_radius_vehicle : sk_env_headcrabcanister_shake_radius).GetFloat() * HU, false);
            if (!HasFlag(HeadcrabCanisterFlags.NoImpactEffects))
            {
                if (HL2FXLibrary.Ready)
                {
                    HL2FXLibrary.Instance.Explosion(impactPosition, 50f);
                    HL2FXLibrary.Instance.AR2DustCloud(impactPosition);
                }
                if (Physics.Raycast(impactPosition - Direction, Direction, out var ground, 2f, WorldMask, QueryTriggerInteraction.Ignore))
                    DecalSystem.Project(ground, "scorch" + Random.Range(1, 4), 4f);
            }
            Land();
            if (RemoveAfterLanding) Destroy(gameObject, 60f);
            OnImpacted?.Invoke();
        }

        void Land()
        {
            Landed = true;
            transform.SetPositionAndRotation(impactPosition, landedRotation);
            intactModel.SetActive(false);
            brokenModel.SetActive(true);
            solid.enabled = true;
            if (afterLandingSound)
            {
                body.clip = afterLandingSound;
                body.loop = true;
                body.volume = .56f;
                body.maxDistance = CombineTurrets.SoundLevelRadius(70f) * HU;
                body.Play();
            }
            if (!HasFlag(HeadcrabCanisterFlags.NoSmoke)) CreateSmoke();
            if (HasFlag(HeadcrabCanisterFlags.WaitForInputToOpen)) return;
            if (HasFlag(HeadcrabCanisterFlags.StartImpacted)) FinishedOpening();
            else OpenCanister();
        }

        bool opening;
        public void OpenCanister()
        {
            if (!Landed || opening || Opened) return;
            opening = true;
            StartCoroutine(OpenSequence());
        }

        IEnumerator OpenSequence()
        {
            if (openSound) AudioSource.PlayClipAtPoint(openSound, transform.position, .5f);
            var animator = brokenModel.GetComponentInChildren<Animator>();
            float length = 35f / 30f;
            if (animator)
            {
                animator.Play("headcrabcannister01b_qc_skeleton_headcrabcannister01b_qc_skeleton");
                yield return null;
                length = animator.GetCurrentAnimatorStateInfo(0).length;
            }
            yield return new WaitForSeconds(length);
            FinishedOpening();
        }

        void FinishedOpening()
        {
            Opened = true;
            OnOpened?.Invoke();
            if (!HasFlag(HeadcrabCanisterFlags.WaitForInputToSpawnHeadcrabs)) StartCoroutine(ReleaseHeadcrabs(3f));
        }

        public void SpawnHeadcrabs()
        {
            if (Landed && Opened) StartCoroutine(ReleaseHeadcrabs(.01f));
        }

        IEnumerator ReleaseHeadcrabs(float delay)
        {
            if (spawnedHeadcrabs || headcrabCount <= 0) yield break;
            spawnedHeadcrabs = true;
            yield return new WaitForSeconds(delay);
            for (; headcrabCount > 0; headcrabCount--)
            {
                Plugin.Instance.SpawnHeadcrab(headcrabPoint.position, headcrabPoint.rotation, headcrabType, true);
                yield return new WaitForSeconds(Random.Range(1f, 2f));
            }
        }

        // sprites/smoke.vmt laid on its side for unity, once every 500 units. 32 units wide at the nose and 200 where it fades out.
        void CreateTrail()
        {
            var material = CombineTurrets.SpriteMaterial("Icons/sprites/smoke_trail", "particle_smokegrenade");
            if (!material) return;
            if (material.GetTexture("_MainTex") is { } picture) picture.wrapMode = TextureWrapMode.Repeat;
            trail = new GameObject("trail").AddComponent<TrailRenderer>();
            trail.transform.SetParent(transform, false);
            trail.sharedMaterial = material;
            trail.time = ENV_HEADCRABCANISTER_TRAIL_TIME;
            trail.startWidth = 32f * HU;
            trail.endWidth = 200f * HU;
            trail.minVertexDistance = 1f;
            trail.textureMode = LineTextureMode.Tile;
            trail.textureScale = new Vector2(.002f / HU, 1f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Color tint = new Color(224f / 255f, 224f / 255f, 1f);
            trail.startColor = tint;
            trail.endColor = new Color(tint.r, tint.g, tint.b, 0f);
        }

        void CreateSmoke()
        {
            if (!HL2FXLibrary.Ready) return;
            var vent = new GameObject("smoke").transform;
            vent.SetParent(transform, false);
            vent.position = headcrabPoint.position;
            vent.rotation = Quaternion.LookRotation(Vector3.up);
            smoke = HL2FXLibrary.Instance.CreateSmokeTrail(vent);
            if (smoke == null) return;
            smoke.spawnRate = 8;
            smoke.particleLifetime = 2.0f;
            smoke.startColor = new Color(0.7f, 0.7f, 0.7f);
            smoke.startSize = 32;
            smoke.endSize = 64;
            smoke.spawnRadius = 8;
            smoke.minSpeed = 0;
            smoke.maxSpeed = 8;
            smoke.minDirectedSpeed = 32;
            smoke.maxDirectedSpeed = 64;
            smoke.opacity = 0.35f;
            smoke.SetLifetime(smokeLifetime > 0 ? smokeLifetime : -1f);
        }

        bool HasFlag(HeadcrabCanisterFlags flag) => (canisterFlags & flag) == flag;

        public void StopSmoke()
        {
            smoke?.Remove();
            smoke = null;
        }

        void OnDestroy() => StopSmoke();
    }
}
