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
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]

public sealed class GorillaTagger : MonoBehaviour
{
    public static GorillaTagger Instance;
    public Collider bodyCollider, headCollider;
    public Rigidbody rigidbody;
}

public class ControllerInputPoller
{
    public static ControllerInputPoller instance;
    public bool rightControllerPrimaryButton;
}

namespace EZBHaptic
{
    public static class GPhysHaptics
    {
        public static int Grabs;
        public static void PlayNPCHaptic(string npc, string action) { if (npc == "barnacle" && action == "grab") Grabs++; }
    }
}

public class VRRig : MonoBehaviour
{
    public bool isLocal;
    public GameObject headMesh;
    public FixturePlayer Creator;
}

public sealed class FixturePlayer
{
    public string UserId;
}

namespace GPhys.PhysNetwork
{
    public static class PhysNetworking
    {
        internal static bool PoisonPlayer(VRRig rig, float floor, string attacker, float bite = 0f) => false;
        internal static bool DamageFromPossession(GPhys.Abstracts.GNPC npc, VRRig rig, float damage, GTHealth.DamageType type) => false;
        public static string[] LastEvent;
        public static void SendNetwEvent(params string[] args) => LastEvent = args;
        public static string LastVoice, LastEffect, LastDeath;
        public static float LastVoiceValue;
        internal static bool IsSpawningReplica => false;
        internal static bool RouteDamageToPossession(GPhys.Abstracts.GNPC npc, float damage, GTHealth.DamageType type, string damager = null, string context = null) => false;
        public static void PublishNpcVoice(GPhys.Abstracts.GNPC npc, string token, float value) { LastVoice = (npc ? npc.name : "") + ":" + token; LastVoiceValue = value; }
        public static void PublishNpcEffect(GPhys.Abstracts.GNPC npc, string effect, Vector3 origin, Vector3 vector, Vector3 extra = default) => LastEffect = effect;
        public static void PublishNpcDeath(GPhys.Abstracts.GNPC npc) => LastDeath = npc ? npc.name : "";
        public static void MarkLocalOnly(GameObject obj) { }
    }
}

public class GTHealth : MonoBehaviour
{
            public enum DamageType { Normal, Bullet, Slash, Crush, Blast, Burn, Shock, Fall, Drown, Acid, Sonic, NerveGas, Radiation, Poison, Freeze, Vehicle, EnergyBeam, SelfInflicted }
    public static GTHealth Instance;
    public float currentHealth = 100f;
    public float maxHealth = 100f;
    public float currentShield = 100f;
    public float maxShield = 100f;
    public void Damage(float damage, DamageType type, string cause) => currentHealth -= damage;
    public void SetHealth(float health) => currentHealth = health;
    public void Heal(float amount) => currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
    public void PowerUpShield(float amount) => currentShield = Mathf.Min(currentShield + amount, maxShield);
    public float GetHealthPercentage(float min, float max) => maxHealth > 0 ? currentHealth / maxHealth : 0f;
    public void DoLaunch(Vector3 direction) { }
}

public static class FixtureNpcExtensions
{
    public static Transform FindBone(this Transform model, string name, Transform root = null) =>
        (root ? root : model).GetComponentsInChildren<Transform>(true).FirstOrDefault(bone => bone.name == name);
    public static bool isCloseTo(this Vector3 value, Vector3 point, float range) => Vector3.Distance(value, point) <= range;
    public static void ForEach<T>(this T[] values, Action<T> action) => Array.ForEach(values, action);
    public static void EmitSound(this AudioSource source, string name, float volume = 1f, float pitch = 1f) { }
    public static void DelayedAction(this MonoBehaviour component, float delay, Action callback) =>
        component.StartCoroutine(After(delay, callback));
    private static IEnumerator After(float delay, Action callback)
    {
        yield return new WaitForSeconds(delay);
        callback();
    }
}

namespace GPhys.Types
{
    // nobody gets possessed in here.
    internal static class NpcPossession
    {
        internal static bool Controls(Abstracts.GNPC npc) => false;
        internal sealed class Driver
        {
            internal Vector3 Motion => Vector3.zero;
            internal Vector3 PrimaryAimDirection => Vector3.forward;
            internal Vector3 AimPoint(Vector3 aim, float range) => aim * range;
        }
        internal static Driver Active => null;
    }

    public static class GPhysGorTag { public static bool isInVehicle; }
    public static class DeathMGR
    {
        public static void KillPlayer() => GTHealth.Instance.currentHealth = 0f;
    }
    public class ImpactSoundManager
    {
        public enum ImpactType { ImpactHard, ImpactSoft, ImpactBullet, Break, ScrapeRoughLoop, ScrapeSmoothLoop, Strain, Footstep }
    }
    public static class ComponentExtensions
    {
        public static void PlayImpactSound(this RaycastHit hit, ImpactSoundManager.ImpactType impactType, float volume = 1f) { }
        public static void PlayBodySound(Vector3 pos, ImpactSoundManager.ImpactType impactType, float volume = 1f) { }
        public static void PlayStriderBodySound(Vector3 pos, ImpactSoundManager.ImpactType impactType, float volume = 1f) { }
    }
    public static class FixtureUsings
    {
        public static T PrecacheAsset<T>(string name) where T : UnityEngine.Object => GPhys.Plugin.Instance.NPCBundle.LoadAsset<T>(name);
        public static float RandomFloat(float min, float max) => UnityEngine.Random.Range(min, max);
        public static int RandomInt(int min, int max) => UnityEngine.Random.Range(min, max + 1);
        public static void EmitSound(Vector3 point, string name, float volume = 1f, float pitch = 1f) { }
    }
    public class HL2FXLibrary
    {
        public void Explosion(Vector3 position, float magnitude) { }
        public void GaussExplosion(Vector3 pos, Vector3 dir) { }
        public void Sparks(Vector3 position, int magnitude, int trailLength, Vector3 dir) { }
        public void Fire(Vector3 position, float heightHU, float scale, bool smoke, bool glow, bool plasma) { }
        public void AR2Explosion(Vector3 origin, Vector3 normal, float radiusHU) { }
        public void AR2DustCloud(Vector3 center) { }
        public void Steam(Vector3 position, Vector3 direction, float speed, float spread, float startSize, float endSize, float life, float rollSpeed, Color color, float alpha) { }
        public void Dust(Vector3 origin, Vector3 direction, float size, float speed) { }
        public void Smoke(Vector3 origin, float scale = 2.5f, int numParticles = 4) { }
        // off, unless a test wants to see what gets asked of it.
        public static bool Ready => Instance != null;
        public static HL2FXLibrary Instance;
        public void RocketShotDown(Vector3 position) { }
        public class EnergyCore
        {
            public bool noParticles;
            public float scale;
            public readonly List<string> Calls = new List<string>();
            public void Charge(float time) => Calls.Add("charge " + time);
            public void Discharge() => Calls.Add("discharge");
            public void Stop(float time) => Calls.Add("stop " + time);
        }
        public readonly List<EnergyCore> Cores = new List<EnergyCore>();
        public EnergyCore CreateEnergyCore(Transform follow, float scale)
        {
            Cores.Add(new EnergyCore { scale = scale });
            return Cores[Cores.Count - 1];
        }
        public enum TracerType { Gunship, AR2, Helicopter, Airboat }
        public void FollowTracer(Transform projectile, TracerType type) { }
        public class RocketTrail
        {
            public float opacity, spawnRate, particleLifetime, startSize, endSize, spawnRadius, minSpeed, maxSpeed, flareScale;
            public Color startColor, endColor;
            public bool emit, bDamaged;
            public void SetLifetime(float lifetime) { }
            public void SetEmit(bool value) { }
            public void Remove() { }
        }
        public RocketTrail CreateRocketTrail(Transform follow = null) => null;
    }
}

namespace GPhys.Abstracts
{
    using GPhys.Types.Objects;

    public enum SpawnFlags : ulong { None }
    public abstract class GMap
    {
        public abstract string RoomSceneName { get; }
        public abstract string RoomSceneNameTrimmed { get; }
        public abstract string RoomDisplayName { get; }
        public virtual Vector3 spawnPos => default;
        internal virtual bool HasOwnNavigation => false;
        protected virtual bool CanSuspendRoom => true;
        protected abstract Task<Scene> LoadSceneAsync();
        protected abstract Task PrepareSceneAsync(Scene scene, Action<string> reportStatus);
        protected abstract void TeleportToSpawn(Scene scene);
        protected abstract void OnRoomLoad();
        protected abstract void OnRoomUnload();

        internal async Task<Scene> LoadFixture(Action<string> reportStatus)
        {
            var scene = await LoadSceneAsync();
            SceneManager.SetActiveScene(scene);
            try
            {
                await PrepareSceneAsync(scene, reportStatus);
                TeleportToSpawn(scene);
                OnRoomLoad();
                return scene;
            }
            catch
            {
                OnRoomUnload();
                await Awaitable.FromAsyncOperation(SceneManager.UnloadSceneAsync(scene));
                throw;
            }
        }

        internal async Task UnloadFixture(Scene scene)
        {
            OnRoomUnload();
            await Awaitable.FromAsyncOperation(SceneManager.UnloadSceneAsync(scene));
        }
    }

    public class ASOPM : MonoBehaviour
    {
        private static ASOPM instance;

        public static ASOPM Instance
        {
            get
            {
                if (!instance) instance = new GameObject("Fixture ASOPM").AddComponent<ASOPM>();
                return instance;
            }
        }

        public event Action<AudioSource> OnAudioSourcePlay;
        public event Func<AudioSource, AudioClip, float, bool> OnAudioSourcePlayOneShot;
        public event Action<Vector3> OnLocalHandTap;
        public event Action<Vector3> OnLocalFootstep;

        internal void Raise(AudioSource source) => OnAudioSourcePlay?.Invoke(source);
        internal bool RaiseOneShot(AudioSource source, AudioClip clip, float volume) =>
            OnAudioSourcePlayOneShot?.Invoke(source, clip, volume) ?? false;
        internal void RaiseTap(Vector3 position) => OnLocalHandTap?.Invoke(position);
        internal void RaiseFootstep(Vector3 position) => OnLocalFootstep?.Invoke(position);
    }

    public partial class GNPC : MonoBehaviour
    {
        public virtual bool CanBeTargeted => true;
        public static System.Collections.Generic.List<GNPC> TargetableNPCs => global::GPhys.Plugin.SpawnedGNPCs_GNPCType;
        public static GNPC[] FindTargets() => TargetableNPCs.ToArray();
        protected bool isDangerous, isMachineryOrPowerful, isCombine;
        protected int groundLayer = Physics.DefaultRaycastLayers;
        protected Transform pathCorner;
        protected GameObject RagdollCounterpart;
        protected Vector3 currentTargetLookAt;
        protected Action<GameObject> CustomRagdollManag;
        protected NPCModelData NPCModelData;
        protected float currentHealth { get => CurrentHealth; set => CurrentHealth = value; }
        protected FixtureNetInt noTarget;
        public struct FixtureNetInt { public int GetInt() => 0; }
        public void ScheduleTask(Action action, float delay) { }
        public static Transform GlobalGorillaTransform => GorillaLocomotion.GTPlayer.Instance.headCollider?.transform;
        public bool IsNetworkReplica => false;
        public string lastAttacker = "";
        public bool fizzleWhenDead;
        public Vector3 fizzleVelocity;
        public Squad currentSquad;
        public virtual void JoinSquad(Squad squad)
        {
            if (currentSquad != null) currentSquad.RemoveMember(this);
            currentSquad = squad;
            if (squad != null && !squad.Contains(this)) squad.SquadMembers.Add(new Squad.Member(Squad.Member.MemberType.Member, transform, this));
        }
        public virtual void LeaveSquad()
        {
            if (currentSquad != null)
            {
                currentSquad.RemoveMember(this);
                currentSquad = null;
            }
        }
        public virtual void SetSquadLeader(Squad squad)
        {
            if (currentSquad != null) currentSquad.RemoveMember(this);
            currentSquad = squad;
            if (squad != null) squad.SetLeader(new Squad.Member(Squad.Member.MemberType.Leader, transform, this));
        }
        public virtual void HandleFindSquad() => JoinSquad(new Squad(Squad.SquadType.HostedByPlayer, null));
        public virtual void FollowCommand(string action, string[] param) { }
        internal virtual void ReplayNpcVoice(string token, float value) { }
        internal virtual void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra) { }
        public virtual void Heal(float amount) => CurrentHealth = Mathf.Min(CurrentHealth + amount, maxHealth);
        public bool disableThinking;
        public static bool globalDisableThinking;
        internal bool IsBarnacleCaptive { get; set; }
        internal bool SourceMapBlocksThinking { get; set; }
        internal bool SourceMapInScene { get; set; }
        internal Vector3? SourcePathGoal => null;
        internal bool SourcePathRun => false;
        internal float SourcePathSpeed => 0;
        internal Func<Transform, bool?> SourceMapCanTarget { get; set; }
        protected bool SuppressSourceIdleVoice => SourceMapCanTarget != null &&
            (SourceMapBlocksThinking || SourceMapInScene || ((ulong)SpawnFlags & 2u) != 0);
        internal SpawnFlags SpawnFlags { get; set; }
        protected bool isDead => IsDead;
        public bool IsDangerous { get => isDangerous; set => isDangerous = value; }
        public SkinnedMeshRenderer[] skinnedMeshRenderers = System.Array.Empty<SkinnedMeshRenderer>();
        protected static string LocalNickname() => "Fixture";
        protected void Die() => KillFixture();
        public bool canThink => !isBeingMindControlled && !disableThinking && !IsBarnacleCaptive && !IsDead && !SourceMapBlocksThinking;
        public bool deathCreatesRagdoll;
        public string GibType;
        public float maxHealth = 100f;
        public float CurrentHealth { get; set; } = 100f;
        public float GetHealthPercentage() => CurrentHealth / 100f;
        public bool IsDead { get; private set; }
        public Action<GNPC> OnDeath;
        internal Action<GameObject> RagdollClaim;
        public Action<GNPC, float> OnDamaged;
        public Action<GNPC> OnHalfHealth;
        public GameObject CreateRagdoll(Vector3 velocity, Transform parent = null, bool didFizzle = false) => null;
        public void SetHealth(float health) => CurrentHealth = health;
        public virtual string NpcClass => "";
        public virtual string GetCurrentState() => "";
        public virtual void HandleForceChangeState(string state) { }
        public void ForceChangeState(string state) => HandleForceChangeState(state);
        public virtual bool CanSee(Transform target) => target;
        public virtual Transform Look() => null;
        public virtual Vector3 EyePosition() => transform.position + Vector3.up;
        public virtual Vector3 WorldSpaceCenter() => transform.position + Vector3.up * .5f;
        public virtual Vector3 GetHullMins() => new(-.5f, 0f, -.5f);
        public virtual Vector3 GetHullMaxs() => new(.5f, 1f, .5f);
        public virtual bool CanBleed => true;
        public virtual bool DeflectProjectiles() => false;
        public virtual void OnHitByObject(float mass, Vector3 basePos) { }
        public virtual Color GetBloodColor() => Color.clear;
        public Vector3 GetAbsOrigin() => transform.position;
        public virtual void Gib() => KillFixture();
        public virtual void TakeDamage(float damage)
        {
            CurrentHealth -= damage;
            if (CurrentHealth <= 0f && !IsDead) KillFixture();
        }
        public void TakeDamage(float damage, string cause) => TakeDamage(damage);
        protected virtual void ApplyDamageAmount(float damage, string cause) { if (string.Equals(cause, "explosion", StringComparison.OrdinalIgnoreCase)) TakeDamage(damage, GTHealth.DamageType.Blast); else TakeDamage(damage); }
        public virtual void TakeDamage(float damage, GTHealth.DamageType kind) { if (CanTakeDamageOfType(kind)) ApplyTypedDamage(damage); }
        public virtual void TakeDamage(float damage, GTHealth.DamageType kind, Vector3 point, Vector3 normal) { if (CanTakeDamageOfType(kind)) ApplyTypedDamage(damage); }
        protected Vector3 TakeRagdollHit(out Vector3 point, out bool hasHit) { point = default; hasHit = false; return Vector3.zero; }
        private void ApplyTypedDamage(float damage)
        {
            if (IsDead) return;
            CurrentHealth -= damage;
            OnTakeDamage(damage);
            if (CurrentHealth <= 0f && !IsDead) KillFixture();
        }
        public virtual void TakeDamage(float damage, GTHealth.DamageType kind, string name) => TakeDamage(damage, kind);
        public virtual void TakeDamage(float damage, GTHealth.DamageType kind, Vector3 point, Vector3 normal, string name) => TakeDamage(damage, kind, point, normal);
        public void ForceKill(string cause = "") => KillFixture();
        protected void CreateData(NPCModelData data) => NPCModelData = data;
        protected void LookAt(Vector3 target, float speed) { }
        protected virtual void Start() => InitializeGNPC();
        protected virtual void InitializeGNPC() => CurrentHealth = maxHealth;
        public void ScheduleTaskPublic(Action action, float delay) => this.DelayedAction(delay, action);
        protected void SetNextThink(float delay) { }
        public virtual void FixedUpdate() { }
        protected internal virtual bool UsesNativePossessedGait => false;
        protected internal virtual bool PossessedMovementLocked => false;
        protected internal virtual float PossessedGroundSpeed(float speed, bool sprint) => speed;
        protected internal virtual bool UsePossessedAbility(Vector3 aim, bool reload) => false;
        protected internal virtual float PossessedAttackInterval => .4f;
        protected internal virtual bool UsePossessedSecondary(Vector3 aim) => false;
        protected internal virtual bool PossessedMoveExternally => false;
        protected internal virtual bool TryPossessedJump(Vector3 direction) => false;
        protected internal virtual bool PossessedCanMelee => false;
        protected internal virtual void OnPossessed() { }
        protected internal virtual void OnPossessionEnded() { }
        protected internal virtual bool TryPossessedStep(Vector3 step, out Vector3 moved) { moved = default; return false; }
        protected internal virtual bool DrivePossessedGround(Vector3 input, bool sprint, bool jump) => false;
        protected internal virtual Vector3? PossessedEyePosition => null;
        protected Vector3 PossessionAimDirection => transform.forward;
        protected bool DamageWhilePossessed(Transform victim, float damage, GTHealth.DamageType type) => false;
        protected internal virtual bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint) => false;
        public bool isBeingMindControlled { get; set; }
        protected Vector3 PossessionViewDirection => transform.forward;
        protected Vector3 PossessionAimPoint(Vector3 aim, float range) => EyePosition() + aim * range;
        protected Transform PossessionAimVictim(Vector3 aim, float range) => null;
        protected GNPC PossessionAimTarget(Vector3 aim, float range) => null;
        protected internal virtual void HitWithPossessedMelee(GNPC target, Vector3 point, Vector3 direction) { }
        public virtual bool CanTakeDamageOfType(GTHealth.DamageType kind) => true;
        protected virtual void OnDestroy() { }
        protected virtual void OnTakeDamage(float damage) { }
        protected virtual void Update() { }
        protected virtual void Think() { }
        protected virtual void HandleStateChange() { }
        protected virtual void OnDie() { }

        public void KillFixture()
        {
            if (IsDead) return;
            IsDead = true;
            OnDie();
            OnDeath?.Invoke(this);
        }
    }

    public class NPCModelData
    {
        public class AttachPoint
        {
            public readonly string Name, Bone;
            public readonly Vector3 Position;
            public AttachPoint(string name, string bone, Vector3 position, Vector3 rotation) =>
                (Name, Bone, Position) = (name, bone, position);
        }
        private readonly AttachPoint[] points;
        private readonly Transform model;
        public NPCModelData(string name, AttachPoint[] points, Transform model) => (this.points, this.model) = (points, model);
        public Vector3 GetPointPosition(string name)
        {
            var point = points.First(item => item.Name == name);
            return (model.FindBone(point.Bone) ?? model).position + point.Position;
        }
    }
}

namespace GPhys.Types.Objects
{
    public enum HeadcrabType { Normal, Baby }
    public enum BarnacleType { Default }
    public class Scientist : GPhys.Abstracts.GNPC
    {
        public enum CorpsePose { Back }
        internal int? AuthoredHead { get; set; }
    }
    public class HGrunt : GPhys.Abstracts.GNPC
    {
        private Vector3? landing;
        public void BeginRepel(Vector3 point) => landing = point;
        public override void FixedUpdate()
        {
            if (landing.HasValue) transform.position = Vector3.MoveTowards(transform.position, landing.Value, Time.fixedDeltaTime * 4f);
        }
    }
    public class Barney : GPhys.Abstracts.GNPC { public enum CorpsePose { Back } }
    public class Headcrab : GPhys.Abstracts.GNPC { }
    public class Barnacle : GPhys.Abstracts.GNPC
    {
        public static bool isABarnacleAttackingAlready;
        public void InputDropTongue() { }
        public void InputLetGo() { }
        public void InputSetDropTongueSpeed(int speed) { }
    }
    public class ClassicBarnacle : GPhys.Abstracts.GNPC { public static bool isABarnacleAttackingAlready; }
    public class Houndeye : GPhys.Abstracts.GNPC { }

    internal static class AGrunt
    {
        internal static bool IsAlive(Transform target) => target && target.gameObject.activeInHierarchy &&
            (!target.TryGetComponent<GPhys.Abstracts.GNPC>(out var npc) || !npc.IsDead);
        internal static Vector3 AimPoint(Transform target)
        {
            if (target.TryGetComponent<GPhys.Abstracts.GNPC>(out var npc)) return npc.WorldSpaceCenter();
            if (target == GPhys.Abstracts.GNPC.GlobalGorillaTransform && GorillaLocomotion.GTPlayer.Instance != null &&
                GorillaLocomotion.GTPlayer.Instance.bodyCollider != null)
                return GorillaLocomotion.GTPlayer.Instance.bodyCollider.bounds.center;
            return target.position - Vector3.up * .25f;
        }
        internal static Transform HitTarget(Collider hit)
        {
            var npc = hit.GetComponentInParent<GPhys.Abstracts.GNPC>();
            if (npc) return npc.transform;
            if (GorillaLocomotion.GTPlayer.Instance != null && hit.transform.IsChildOf(GorillaLocomotion.GTPlayer.Instance.transform))
                return GPhys.Abstracts.GNPC.GlobalGorillaTransform;
            var rig = hit.GetComponentInParent<VRRig>();
            return rig && !rig.isLocal && rig.headMesh ? rig.headMesh.transform : null;
        }
    }
    public sealed class Hassasin : GPhys.Abstracts.GNPC { }
    public class SMG { internal static AudioClip ShotSound => GPhys.Types.GSounds.Get("smg1_fire1"); }
    public class AR2
    {
        internal static AudioClip ShotSound => GPhys.Types.GSounds.Get("ar2_fire1");
        internal static AudioClip ReloadFirst => GPhys.Types.GSounds.Get("ar2_reload");
        internal static AudioClip Charge => GPhys.Types.GSounds.Get("ar2_charging");
        internal static AudioClip AltFireSound => GPhys.Types.GSounds.Get("ar2secondar");
    }
    public class ExplosiveObject : MonoBehaviour
    {
        public ParticleSystem effect;
        public AudioSource source;
        public bool destructOnTouch;
        internal bool Authoritative = true;
        public float explosionDelay;
        public bool hasExploded;
        public GPhys.Abstracts.GNPC ownerNpc;
        public static Collider LastImpact;
        public static Vector3 ImpactPosition;
        void OnCollisionEnter(Collision collision)
        {
            LastImpact = collision.collider;
            ImpactPosition = transform.position;
        }
        public GPhys.Types.ExplosionLibrary.ExplosionData explosionData;
        public void Explode()
        {
            if (hasExploded) return;
            hasExploded = true;
            float radius = explosionData?.ExplosionRadius ?? 0f;
            var victims = new HashSet<GPhys.Abstracts.GNPC>();
            if (radius > 0f && explosionData.DamageAmount > 0f)
                foreach (var col in Physics.OverlapSphere(transform.position, radius))
                {
                    var npc = col.GetComponentInParent<GPhys.Abstracts.GNPC>();
                    if (npc != null && !npc.IsDead && victims.Add(npc))
                        npc.TakeDamage(explosionData.DamageAmount, GTHealth.DamageType.Blast, transform.position, Vector3.up);
                }
            Destroy(gameObject);
        }
    }
}

namespace GPhys.Types.Objects
{
    public static class CombineBall { internal const float LaunchSpeed = 19f; }
}

namespace GPhys.Types.GameModes
{
    public static class CaptureTheFlagArena
    {
        public const string SceneId = "gp_ctf_switchyard";
    }
}

namespace GPhys.Types.Maps
{
    using System.Collections.Generic;
    using GPhys.Abstracts;

    internal static class BuiltInMapCatalog
    {
        internal static List<MapItem> Create() => new();
    }

    public partial class MapManager
    {
        public static MapManager Instance { get; } = new();
        public GMap CurrentMap { get; private set; }
        private bool _changingMap;
        private void ChangeMap(GMap map) => CurrentMap = map;
        internal static MapItem FindFixtureMap(string name) => FindMap(name);
    }

    internal static class LoadingRoom
    {
        internal static bool IsPresenting => false;
    }
}

namespace GPhys.Types.Objects.BossNPCs
{
    public class BigMama : GPhys.Abstracts.GNPC
    {
        public enum MoveType { Walk, Run }
        public MoveType moveType;
        public float WalkSpeed = 2f, RunSpeed = 6f;
        internal bool BspEncounter, BspTravelling;
        internal Action BspDamageApplied;
    }
}

namespace GPhys
{
    using Abstracts;
    using Types.Objects;

    public static class Log
    {
        public static void Info(object message) { }
        public static void Warn(object message) { }
        public static void Exception(System.Exception error) => UnityEngine.Debug.LogException(error);
        public static void Error(object message) { }
        public static void Chatty(object message) { }
    }

    public sealed class Plugin
    {
        public static readonly Plugin Instance = new();
        public static implicit operator bool(Plugin plugin) => plugin != null;
        public int SpawnCount { get; private set; }
        public int CombineBallsSpawned { get; internal set; }
        public readonly List<GameObject> createdObjects = new List<GameObject>();
        public sealed class FixtureBall : MonoBehaviour { public void SetNpcOwner(GPhys.Abstracts.GNPC npc) { } }
        public FixtureBall SpawnCombineBall(Vector3 position, Quaternion rotation, Vector3 velocity) =>
            SpawnCombineBall(position, rotation, velocity, true);
        internal FixtureBall SpawnCombineBall(Vector3 position, Quaternion rotation, Vector3 velocity, bool tracked, bool cosmetic = false)
        {
            CombineBallsSpawned++;
            return null;
        }
        public AudioClip[] PistolshootSounds = Array.Empty<AudioClip>();
        public AudioClip[] RocketLauncherSounds = Array.Empty<AudioClip>();
        public GameObject SMGPrefab, AR2Prefab, PistolPrefab, GrenadePrefab;
        public GameObject RocketProjectilePrefab, RocketLauncherPrefab;
        public GameObject LastDroppedWeapon;
        public Citizen SpawnCitizen(Vector3 position, Quaternion rotation, Citizen.CitizenType type = Citizen.CitizenType.Default,
            bool medic = false, bool ammo = false, GPlayerCompanion.WeaponKind weapon = GPlayerCompanion.WeaponKind.None,
            int head = -1, bool bloody = false)
        {
            var obj = new GameObject("Citizen fixture");
            obj.transform.SetPositionAndRotation(position, rotation);
            SpawnCount++;
            var citizen = obj.AddComponent<Citizen>();
            citizen.Type = type;
            citizen.Medic = medic;
            citizen.AmmoResupplier = ammo;
            citizen.StartWeapon = weapon;
            citizen.HeadIndex = head;
            citizen.Bloody = bloody;
            createdObjects.Add(obj);
            return citizen;
        }
        public Citizen SpawnRebel(Vector3 p, Quaternion q, GPlayerCompanion.WeaponKind weapon = GPlayerCompanion.WeaponKind.Smg1, bool bloody = false)
            => SpawnCitizen(p, q, Citizen.CitizenType.Rebel, false, false, weapon, -1, bloody);
        public Citizen SpawnMedic(Vector3 p, Quaternion q, GPlayerCompanion.WeaponKind weapon = GPlayerCompanion.WeaponKind.Smg1)
            => SpawnCitizen(p, q, Citizen.CitizenType.Rebel, true, false, weapon);
        public Citizen SpawnRefugee(Vector3 p, Quaternion q) => SpawnCitizen(p, q, Citizen.CitizenType.Refugee);
        public Citizen SpawnDowntrodden(Vector3 p, Quaternion q) => SpawnCitizen(p, q, Citizen.CitizenType.Downtrodden);
        public GameObject SpawnSMG() => SpawnDroppedWeapon("SMG_P");
        public GameObject SpawnAR2() => SpawnDroppedWeapon("AR2_P");
        public GameObject SpawnPistol() => SpawnDroppedWeapon("NPCPistol_P");
        public GameObject SpawnRocketLauncher() => SpawnDroppedWeapon("RocketLauncher_P");
        private GameObject SpawnDroppedWeapon(string weaponName)
        {
            var go = new GameObject(weaponName);
            go.AddComponent<BoxCollider>();
            go.AddComponent<Rigidbody>();
            LastDroppedWeapon = go;
            return go;
        }
        internal GameObject ScientistVisual, BarneyVisual, BigMamaVisual, BullsquidVisual, HassasinVisual;
        internal AssetBundle NPCBundle;
        public AssetBundle AssetBundle => NPCBundle;
        public GNPC SpawnManHack(Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("ManHack fixture");
            go.transform.SetPositionAndRotation(position, rotation);
            go.AddComponent<Rigidbody>();
            var type = Type.GetType("GPhys.Types.Objects.FlyingNPCs.ManHack");
            if (type == null) { UnityEngine.Object.Destroy(go); return null; }
            var hack = go.AddComponent(type) as GNPC;
            if (hack == null) { UnityEngine.Object.Destroy(go); return null; }
            createdObjects.Add(go);
            return hack;
        }
        public T LoadAsset<T>(string path) where T : UnityEngine.Object => NPCBundle ? NPCBundle.LoadAsset<T>(path) : null;
        public T LoadAssetFromPath<T>(string path) where T : UnityEngine.Object
        {
            if (!NPCBundle || string.IsNullOrWhiteSpace(path)) return null;
            path = path.Replace(System.IO.Path.DirectorySeparatorChar, '/').Trim().ToLowerInvariant();
            if (!path.StartsWith("assets/")) path = "assets/bundledassets/gphys/" + path;
            var asset = NPCBundle.LoadAsset<T>(path);
            if (asset) return asset;
            string target = System.IO.Path.GetFileName(path);
            foreach (string name in NPCBundle.GetAllAssetNames())
                if (name.EndsWith(target, StringComparison.Ordinal)) return NPCBundle.LoadAsset<T>(name);
            return null;
        }

        public GNPC SpawnShockRoach(Vector3 position, Quaternion rotation)
        {
            var prefab = LoadAsset<GameObject>("Shockroach_P");
            if (!prefab) return null;
            var roach = UnityEngine.Object.Instantiate(prefab, position, rotation);
            var type = Type.GetType("GPhys.Types.Objects.RaceX.ShockFamily.Shockroach");
            return type != null ? roach.AddComponent(type) as GNPC : null;
        }
        public GNPC SpawnShockTrooper(Vector3 position, Quaternion rotation)
        {
            var prefab = LoadAsset<GameObject>("ShockTrooper_P");
            if (!prefab) return null;
            var trooper = UnityEngine.Object.Instantiate(prefab, position, rotation);
            var type = Type.GetType("GPhys.Types.Objects.RaceX.ShockFamily.ShockTrooper");
            return type != null ? trooper.AddComponent(type) as GNPC : null;
        }

        public List<T> LoadAllAssetsFromFolder<T>(string folder) where T : UnityEngine.Object =>
            NPCBundle.GetAllAssetNames()
                .Where(path => path.StartsWith((folder.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ? folder : "assets/bundledassets/gphys/" + folder) + "/", StringComparison.OrdinalIgnoreCase))
                .Select(LoadAsset<T>).Where(asset => asset).ToList();

        internal GameObject BullsquidCounterpart;
        internal static List<GNPC> SpawnedGNPCs_GNPCType => new(UnityEngine.Object.FindObjectsByType<GNPC>(FindObjectsSortMode.None));

        private GNPC Spawn(Vector3 position, Quaternion rotation, GameObject visual = null, bool scientist = false)
        {
            var obj = visual ? UnityEngine.Object.Instantiate(visual) : new GameObject("NPC fixture");
            obj.transform.SetPositionAndRotation(position, rotation);
            SpawnCount++;
            return scientist ? obj.AddComponent<Scientist>() : obj.AddComponent<GNPC>();
        }

        public GNPC SpawnScientist(Vector3 p, Quaternion q, bool seated = false, Scientist.CorpsePose? pose = null) => Spawn(p, q, ScientistVisual, true);
        public GNPC SpawnBarney(Vector3 p, Quaternion q, Barney.CorpsePose? pose = null) => Spawn(p, q, BarneyVisual);
        public GNPC SpawnHumanGrunt(Vector3 p, Quaternion q)
        {
            if (!OspreyFixture) return Spawn(p, q);
            var actor = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            actor.transform.SetPositionAndRotation(p, q);
            actor.GetComponent<CapsuleCollider>().center = Vector3.up;
            return actor.AddComponent<HGrunt>();
        }
        public bool OspreyFixture { get; set; }
        public RetroOsprey SpawnRetroOsprey(Vector3 p, Quaternion q)
        {
            var prefab = LoadAsset<GameObject>("RetroOsprey_P");
            return prefab ? UnityEngine.Object.Instantiate(prefab, p, q).AddComponent<RetroOsprey>() : null;
        }
        public Hassasin SpawnHassasin(Vector3 p, Quaternion q)
        {
            var obj = HassasinVisual ? UnityEngine.Object.Instantiate(HassasinVisual) : new GameObject("Assassin fixture");
            obj.transform.SetPositionAndRotation(p, q);
            SpawnCount++;
            return obj.AddComponent<Hassasin>();
        }
        public GNPC SpawnAlienGrunt(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnVortigaunt(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnAlienController(Vector3 p, Quaternion q) => Spawn(p, q);
        public RetroBullsquid SpawnRetroBullsquid(Vector3 p, Quaternion q)
        {
            var prefab = LoadAsset<GameObject>("RetroBullsquid_P");
            if (prefab) return UnityEngine.Object.Instantiate(prefab, p, q).AddComponent<RetroBullsquid>();
            var placeholder = new GameObject("Fixture Retro Bullsquid");
            placeholder.transform.SetPositionAndRotation(p, q);
            placeholder.AddComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            placeholder.AddComponent<Animator>();
            placeholder.AddComponent<AudioSource>();
            placeholder.AddComponent<CapsuleCollider>();
            return placeholder.AddComponent<RetroBullsquid>();
        }

        public GNPC SpawnBullSquid(Vector3 p, Quaternion q)
        {
            SpawnCount++;
            var obj = BullsquidVisual ? UnityEngine.Object.Instantiate(BullsquidVisual) : new GameObject("Fixture Bullsquid");
            if (!BullsquidVisual)
            {
                var model = new GameObject("Fixture model");
                model.transform.SetParent(obj.transform, false);
                obj.AddComponent<UnityEngine.AI.NavMeshAgent>();
            }
            var squid = obj.AddComponent<GPhys.Types.Objects.Bullchicken>();
            squid.transform.SetPositionAndRotation(p, q);
            return squid;
        }
        public GNPC SpawnHoundeye(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnHeadcrab(Vector3 p, Quaternion q, HeadcrabType _) => Spawn(p, q);
        public RetroISlave SpawnRetroISlave(Vector3 p, Quaternion q)
        {
            var prefab = LoadAsset<GameObject>("RetroASlave_P");
            return prefab ? UnityEngine.Object.Instantiate(prefab, p, q).AddComponent<RetroISlave>() : null;
        }

        public RetroBarnacle SpawnRetroBarnacle(Vector3 p, Quaternion q)
        {
            var prefab = LoadAsset<GameObject>("RetroBarnacle_P");
            return prefab ? UnityEngine.Object.Instantiate(prefab, p, q).AddComponent<RetroBarnacle>() : null;
        }

        public RetroBoid SpawnRetroBoid(Vector3 p, Quaternion q) => SpawnFlyer<RetroBoid>("RetroBoid_P", p, q);
        public RetroAFlock SpawnRetroAFlock(Vector3 p, Quaternion q) => SpawnFlyer<RetroAFlock>("RetroAflock_P", p, q);
        private T SpawnFlyer<T>(string name, Vector3 p, Quaternion q) where T : RetroFlockingFlyer
        {
            var prefab = LoadAsset<GameObject>(name);
            return prefab ? UnityEngine.Object.Instantiate(prefab, p, q).AddComponent<T>() : null;
        }

        public RetroApache SpawnRetroApache(Vector3 p, Quaternion q)
        {
            var prefab = LoadAsset<GameObject>("RetroApache_P");
            return prefab ? UnityEngine.Object.Instantiate(prefab, p, q).AddComponent<RetroApache>() : null;
        }

        public RetroZombie SpawnRetroZombie(Vector3 p, Quaternion q)
        {
            var prefab = LoadAsset<GameObject>("RetroZombie_P");
            return prefab ? UnityEngine.Object.Instantiate(prefab, p, q).AddComponent<RetroZombie>() : null;
        }

        public RetroHoundeye SpawnRetroHoundeye(Vector3 p, Quaternion q)
        {
            var prefab = LoadAsset<GameObject>("RetroHoundeye_P");
            return prefab ? UnityEngine.Object.Instantiate(prefab, p, q).AddComponent<RetroHoundeye>() : null;
        }

        public RetroHeadcrab SpawnRetroHeadcrab(Vector3 p, Quaternion q)
        {
            var prefab = LoadAsset<GameObject>("RetroHeadcrab_P");
            if (!prefab) return null;
            return UnityEngine.Object.Instantiate(prefab, p, q).AddComponent<RetroHeadcrab>();
        }
        public GNPC SpawnZombie(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnGargauntua(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnTentacle(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnBigMama(Vector3 p, Quaternion q)
        {
            var obj = BigMamaVisual ? UnityEngine.Object.Instantiate(BigMamaVisual) : new GameObject("Big Mama fixture");
            obj.transform.SetPositionAndRotation(p, q);
            SpawnCount++;
            return obj.AddComponent<Types.Objects.BossNPCs.BigMama>();
        }
        public GNPC SpawnNihilanth(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnBarnacle(Vector3 p, Quaternion q, BarnacleType _) => Spawn(p, q);
        public GNPC SpawnBarnacle(Vector3 p, Quaternion q) => SpawnBarnacle(p, q, default);
        public GNPC SpawnIchthyosaur(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnLeech(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnTurret(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnMiniTurret(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnSentry(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnOsprey(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnRoach(Vector3 p, Quaternion q) => Spawn(p, q);
        public GNPC SpawnSnark(Vector3 p, Quaternion q, Transform owner) => Spawn(p, q);
    }
}

namespace GorillaLocomotion
{
    public sealed class GTPlayer
    {
        public static readonly GTPlayer Instance = new();
        public static implicit operator bool(GTPlayer player) => player != null;
        public Collider headCollider;
        public Collider bodyCollider;
        public Rigidbody playerRigidBody;
        public Transform transform, turnParent;
        public Vector3 RigidbodyVelocity;
        public LayerMask locomotionEnabledLayers;
        public Vector3 lastHeadPosition;
        public Vector3 Spawn { get; private set; }
        public Quaternion Rotation { get; private set; }

        public void TeleportTo(Vector3 spawn, Quaternion rotation, bool preserveVelocity)
        {
            Spawn = spawn;
            Rotation = rotation;
            if (bodyCollider && transform) transform.SetPositionAndRotation(spawn, rotation);
        }

        public void SetPlayerVelocity(Vector3 velocity) => transform.GetComponent<Rigidbody>().linearVelocity = velocity;
        public T[] GetComponentsInChildren<T>(bool includeInactive) => Array.Empty<T>();
    }
}

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class FixtureMovingSurface : MonoBehaviour { }

    internal static class GameBindings
    {
        internal static void AttachPlayerInput(GameObject root) { }
        internal static void TrackPlayerLighting(GoldSrcLighting lighting) { }
        internal static Collider PlayerTriggerCollider(GameObject map) => null;
        internal static void MarkMovingSurface(GameObject obj) => obj.AddComponent<FixtureMovingSurface>();
        internal static void MakeLadder(GameObject obj) => GoldSrcEntityIO.AssignPlayerTriggerLayer(obj);
        internal static void MakeWater(GameObject obj) { }
        internal static void RegisterFriction(GameObject obj, float modifier) { }
        internal static Vector2 ReadDriving(GameObject driver) => Vector2.zero;
        internal static bool IsPlayer(GameObject obj) => GorillaLocomotion.GTPlayer.Instance.headCollider is Collider head &&
            head && obj == head.gameObject;
        internal static bool Charge(bool shield, float amount, GameObject obj) => false;
        internal static void Hurt(GameObject obj, float amount) { }
        internal static void BeamDamage(GameObject map, Vector3 from, Vector3 to, float damage, RaycastHit impact) { }
        internal static bool BeamDecal(RaycastHit impact) => false;
        internal static int MortarCount;
        internal static void Mortar(MapEntity entity, Transform field, Vector3 position) => MortarCount++;
        internal static void PlayMapEffect(MapEntity entity, Vector3 position) { }
        internal static bool TakeControl(GameObject driver, GoldSrcActor station, GoldSrcActor target)
        {
            if (!target || !(target.CanDrive || target.IsGun)) return false;
            target.SetPlayerControlled(true);
            return true;
        }
        internal static bool TryTankAim(GoldSrcActor tank, bool playerControlled, out Vector3 direction, out GameObject driver, out bool fire)
        {
            direction = Vector3.right;
            driver = null;
            fire = false;
            return false;
        }
        internal static bool FireTank(MapEntity entity, Transform gun, Quaternion rotation, GameObject driver) => false;
        internal static AnimationClip FindScriptClip(GPhys.Abstracts.GNPC npc, string name)
        {
            if (!GPhys.Plugin.Instance.NPCBundle) return null;
            string path = npc switch
            {
                GPhys.Types.Objects.BossNPCs.BigMama => $"assets/bundledassets/gphys/models/bigmama/big_mom.qc_skeleton_{name}Action.anim",
                GPhys.Types.Objects.RetroBullsquid => $"assets/bundledassets/gphys/models/retrosquid/bullsquid.qc_skeleton_{name}Action.anim",
                _ => null
            };
            return path == null ? null : GPhys.Plugin.Instance.NPCBundle.LoadAsset<AnimationClip>(path);
        }
        internal static bool NpcSeesPlayer(GPhys.Abstracts.GNPC npc, bool angry) => false;
        internal static bool NpcHeardCombat(GPhys.Abstracts.GNPC npc) => false;
        internal static void Push(GameObject obj, Vector3 velocity) { }
        internal static Pose LastTeleport;
        internal static void Teleport(GameObject obj, Vector3 position, Quaternion rotation) => LastTeleport = new Pose(position, rotation);
        internal static GoldSrcActor LastExit;
        internal static bool TransitionReady = true;
        internal static GoldSrcLevelChange TryChangeLevel(GoldSrcActor exit)
        {
            if (!TransitionReady) return GoldSrcLevelChange.Retry;
            LastExit = exit;
            return GoldSrcLevelChange.Started;
        }
        internal static void Gravity(GameObject obj, float scale) { }
        internal static bool HasPickup(string kind) => kind == "item_suit";
        internal static bool PlayerHasSuit;
        internal static void AddPickupCollider(GameObject obj, string kind)
        {
            PickupTrigger.Attach(obj);
            if (kind == "item_suit" && GPhys.Plugin.Instance.NPCBundle)
                PickupVisual.Attach(obj, GPhys.Plugin.Instance.NPCBundle.LoadAsset<GameObject>("HEVSuitStationary_P"), true);
        }
        internal static bool Pickup(MapEntity entity, Transform origin, GameObject obj)
        {
            if (entity.ClassName != "item_suit") return false;
            PlayerHasSuit = true;
            return true;
        }
    }
}

namespace GPhys.Types
{
    using System.Collections.Generic;
    using GPhys.Types.Objects;
    using Unity.AI.Navigation;
    using UnityEngine.AI;

    public static class GSounds
    {
        public static AudioClip Get(string name) =>
            string.IsNullOrEmpty(name) || !GPhys.Plugin.Instance.NPCBundle ? null : GPhys.Plugin.Instance.NPCBundle.LoadAsset<AudioClip>(name);
    }

    public sealed class HEVSuit : MonoBehaviour
    {
        public static HEVSuit Instance;
        public Squad currentSquad;
        public bool hevEquiped = true;
        public GameObject currentHoldable;
        public void NoHoldable() => currentHoldable = null;
        public void SetSquad(Squad squad) => currentSquad = squad;
        public void ForceDropCarriedObjects() { }
    }

    public sealed class ExplosionLibrary
    {
        public static ExplosionLibrary Instance => null;
        internal static (Vector3 at, int frame) LastBlast = (default, -1);
        public sealed class ExplosionData
        {
            public GameObject ParticlePrefab;
            public AudioClip[] BoomSFX;
            public float ExplosionForce, ExplosionRadius, DamageAmount;
            public bool IsLethal, DamagePlayer;
        }
        public ExplosionData GetExplosionData(string name) => null;
    }

    public sealed class FizzleManager
    {
        public static FizzleManager Instance => null;
        public void FizzleObject(GameObject obj, float duration) { }
    }

    public enum BulletType { Pistol, AR2, Defense, Turret, Laser, Rocket, Mortar, Rifle, Shotgun }

    public class TempEntity : MonoBehaviour
    {
        protected static readonly List<TempEntity> ActiveTempEntities = new();
        public virtual void Start() { }
        public virtual void Spawn() { }
        public virtual void Expire() { }
    }

    public class GlobalPlayerManager
    {
        public static GlobalPlayerManager Instance { get; set; }
        public readonly List<VRRig> ActiveRigs = new();
    }

    public static class BloodSystem { public static void SplashBlood(Vector3 point, float scale = 1f) { } }

    public static class ScentManager
    {
        public enum ScentType { Position }
        public static void CreateScent(ScentType type, Scents kind, Vector3 position, float radius, float duration, bool active) { }
        public enum Scents { Meat, Garbage, HumanBlood, AlienBlood, Sweat, DeadBody, SmellFood, DogPheromone, BloodHuman, BloodAlien, Gib, Gunfire, Explosion, SmellDanger }
        public class Scent : MonoBehaviour { public Scents ScentKind; public float Duration, Strength; }
        public static readonly List<Scent> cachedScents = new();
    }

    public sealed class ShootLibrary
    {
        public static ShootLibrary Instance { get; } = new ShootLibrary();
        public sealed class BulletConfig { public float damage = 1f; }
        public struct Shot
        {
            public BulletType type;
            public Vector3 start, end;
            public Transform owner;
            public float damageMultiplier;
            public List<Transform> ignored;
        }
        public readonly List<Shot> Shots = new List<Shot>();
        public BulletConfig GetBulletConfig(BulletType type) => new BulletConfig { damage = 1f };
        public static implicit operator bool(ShootLibrary library) => library != null;
        internal float ShotDamageMultiplier(BulletType type, float damage) => damage;
        internal void ReplayNetworkShot(BulletType type, Vector3 start, Vector3 direction, Transform owner, float scale) { }
        public bool FireShot(BulletType type, Vector3 start, Vector3 end, Transform owner,
            Action<Transform, float, Vector3> hit, float scale, List<Transform> ignored, bool networked, float spread)
        {
            FireShot(type, start, end, owner, hit, scale, ignored);
            float nearest = float.PositiveInfinity;
            RaycastHit first = default;
            foreach (var found in Physics.RaycastAll(start, end - start, 400f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (found.distance < nearest && !ignored.Exists(skip => skip && found.transform.IsChildOf(skip))) { nearest = found.distance; first = found; }
            if (first.collider) hit?.Invoke(first.collider.transform, scale, first.point);
            return first.collider;
        }
        public bool FireShot(BulletType type, Vector3 start, Vector3 end, Transform owner,
            Action<Transform, float, Vector3> hit, float scale, List<Transform> ignored)
        {
            Shots.Add(new Shot { type = type, start = start, end = end, owner = owner, damageMultiplier = scale, ignored = ignored });
            return true;
        }
        public bool FireShot(BulletType type, Vector3 start, Vector3 end, Transform owner,
            float damageMultiplier = 1f, List<Transform> ignoreTransforms = null)
        {
            Shots.Add(new Shot { type = type, start = start, end = end, owner = owner, damageMultiplier = damageMultiplier, ignored = ignoreTransforms });
            return true;
        }
    }

    public static class GibSystem
    {
        public static void SpawnGibExplosion(string kind, Vector3 origin, int count, float force, float life) { }
        public class Gib { public GameObject instance; }
        public static readonly List<Gib> activeGibs = new();
    }

    internal static class MusicPlayer
    {
        internal static int CurrentIndex { get; private set; } = -1;
        internal static string LastName { get; private set; }
        internal static bool UseNamedTracks = true;

        internal static bool TryPlayMusicByName(string name)
        {
            if (!UseNamedTracks) return false;
            LastName = name;
            CurrentIndex = 0;
            return true;
        }

        internal static void StopMusic() => CurrentIndex = -1;
    }

    internal static class DecalSystem
    {
        internal static int MaxActiveDecals => 128;
        internal static GameObject Project(RaycastHit hit, Material material, string group, float size, float lifetime) => null;
        internal static GameObject Project(RaycastHit hit, string texture, float size = .1f, int v = 0) => null;
    }

    public partial class PathFinder
    {
        private static NavMeshSurface surface;
        private static NavMeshDataInstance activeInstance;
        private static Vector3[] MeshVerts;
        private static int[] MeshIndecies;
        private static int _nodeGridCount;
        public static List<PathNode> Nodes { get; private set; } = new();
        public class PathNode
        {
            public enum NodeType { Ground, Air, Climb, Zipline, Other }
            public Vector3 Position;
            public NodeType Type;
        }
        public class BestPathResult { public List<PathNode> Path; }
        public static IEnumerable<PathNode> GetNodesOfType(PathNode.NodeType type)
        {
            foreach (var node in Nodes) if (node != null && node.Type == type) yield return node;
        }
        public static PathNode GetRandomGroundNode()
        {
            var ground = new List<PathNode>();
            foreach (var node in GetNodesOfType(PathNode.NodeType.Ground)) ground.Add(node);
            return ground.Count == 0 ? null : ground[UnityEngine.Random.Range(0, ground.Count)];
        }
        public static PathNode GetClosestNode(Vector3 position, PathNode.NodeType? filter = null)
        {
            PathNode best = null;
            float distance = float.MaxValue;
            foreach (var node in Nodes)
            {
                if (node == null || filter.HasValue && node.Type != filter.Value) continue;
                float d = (node.Position - position).sqrMagnitude;
                if (d < distance) { distance = d; best = node; }
            }
            return best;
        }
        public static PathNode GetRandomAirNode(float height) => null;
        internal static BestPathResult FindAirRoute(Vector3 start, Vector3 end, Func<Vector3, Vector3, bool> canFlyBetween, string cacheKey = null) => null;
        private static void GenerateNodesFromMesh()
        {
            if (MeshVerts.Length > 0 && MeshIndecies.Length > 0) Nodes.Add(new PathNode());
        }
        private static void GenerateAirNodes() { }
    }
}




namespace GPhys.Types.Objects
{
    // the laser is only for looks here, Tests/HLVRWeaponsLive looks at the real one.
    internal sealed class RpgLaser : MonoBehaviour
    {
        internal static RpgLaser Create(Transform emitter) => new GameObject("RpgLaser").AddComponent<RpgLaser>();
        internal void Aim(Vector3 point, Vector3 surface, float hold = .1f, float slide = 0f) { }
    }

    public sealed class Strider : GPhys.Abstracts.GNPC
    {
        public float MapHeight;
        public string Posture;
        public void SetMapHeight(float height) => MapHeight = height;
        public void MapPosture(string command) => Posture = command;
        public float SpeedScale;
        public Transform CannonTarget;
        public void SetCannonShootTarget(Transform target) => CannonTarget = target;
        public void ScaleGroundSpeed(float scale) => SpeedScale = scale;
        public void ForceNotice(Transform target) { }
        public void ThrowAway() { }
    }
}

namespace GPhys.Types.Objects.FlyingNPCs
{
    public sealed class GunShip : GPhys.Abstracts.GNPC
    {
        public override Vector3 WorldSpaceCenter() => GetComponent<Collider>().bounds.center;
    }
}
