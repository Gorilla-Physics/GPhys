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

// just enough gphys to stand the real lua code, console and addon loader up in an empty project.
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Objects;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using NavMeshAgent = UnityEngine.AI.NavMeshAgent;

namespace BepInEx { public static class Paths { public static string PluginPath, ConfigPath; } }
namespace Photon.Realtime { public class Player { public string NickName = "someone", UserId = "me"; } }
namespace Photon.Pun { public static class PhotonNetwork { public static bool InRoom; public static Photon.Realtime.Player LocalPlayer = new Photon.Realtime.Player(); } }
namespace GorillaLocomotion
{
    public class GTPlayer : MonoBehaviour
    {
        public static GTPlayer Instance;
        public struct HandState
        {
            public Transform controllerTransform, handFollower;
            public Vector3 lastPosition;
            public Quaternion lastRotation, handRotOffset;
        }
        internal HandState leftHand, rightHand;
        internal Vector3 lastPosition, lastOpenHeadPosition;
        public Vector3 lastHeadPosition;
        public HandState LeftHand => leftHand;
        public HandState RightHand => rightHand;
        public Rigidbody playerRigidBody;
        public Collider bodyCollider, headCollider;
        public GameObject turnParent;
        public Camera mainCamera;
        public bool disableMovement, inOverlay;
        public void TeleportTo(Vector3 at, Quaternion turn) => transform.SetPositionAndRotation(at, turn);
        public void SetPlayerVelocity(Vector3 speed) { }
        public void ForceRigidBodySync() { }
        public bool BodyOnGround = true;
        public bool IsHandTouching(bool left) => false;
        public void TeleportTo(Vector3 at, Quaternion turn, bool keep) => transform.SetPositionAndRotation(at, turn);
    }
}
namespace HarmonyLib
{
    public static class AccessTools
    {
        public delegate ref TField FieldRef<T, TField>(T instance);
        public static FieldRef<T, TField> FieldRefAccess<T, TField>(string name) => name switch
        {
            "lastPosition" => (FieldRef<T, TField>)(object)(FieldRef<GorillaLocomotion.GTPlayer, Vector3>)Last,
            "lastOpenHeadPosition" => (FieldRef<T, TField>)(object)(FieldRef<GorillaLocomotion.GTPlayer, Vector3>)Open,
            "leftHand" => (FieldRef<T, TField>)(object)(FieldRef<GorillaLocomotion.GTPlayer, GorillaLocomotion.GTPlayer.HandState>)Left,
            _ => (FieldRef<T, TField>)(object)(FieldRef<GorillaLocomotion.GTPlayer, GorillaLocomotion.GTPlayer.HandState>)Right
        };
        static ref Vector3 Last(GorillaLocomotion.GTPlayer p) => ref p.lastPosition;
        static ref Vector3 Open(GorillaLocomotion.GTPlayer p) => ref p.lastOpenHeadPosition;
        static ref GorillaLocomotion.GTPlayer.HandState Left(GorillaLocomotion.GTPlayer p) => ref p.leftHand;
        static ref GorillaLocomotion.GTPlayer.HandState Right(GorillaLocomotion.GTPlayer p) => ref p.rightHand;
    }
}
public class VRRig : MonoBehaviour
{
    public bool isLocal;
    public Photon.Realtime.Player Creator = new Photon.Realtime.Player();
    public Transform leftHandTransform, rightHandTransform;
    public GameObject headMesh;
}
public static class VRRigCache { public static bool isInitialized = true; public static readonly List<VRRig> ActiveRigs = new List<VRRig>(); }
public class GorillaTagger : MonoBehaviour
{
    public static GorillaTagger Instance;
    public Collider bodyCollider, headCollider;
    public Rigidbody rigidbody;
    public Transform leftHandTransform, rightHandTransform;
    public VRRig offlineVRRig;
    public static int Buzzes;
    public void StartVibration(bool left, float strength, float seconds) => Buzzes++;
}
public class ControllerInputPoller : MonoBehaviour
{
    public static ControllerInputPoller instance;
    public float leftControllerIndexFloat, rightControllerIndexFloat, leftControllerGripFloat, rightControllerGripFloat;
    public bool leftControllerPrimaryButton, rightControllerPrimaryButton, leftControllerSecondaryButton, rightControllerSecondaryButton;
    public Vector2 leftControllerPrimary2DAxis, rightControllerPrimary2DAxis;
    // what the possession code reads. the test holds these.
    public static Vector2 Move, Look;
    public static float Fire, Fire2;
    public static bool A;
    public static Vector2 Primary2DAxis(UnityEngine.XR.XRNode hand) => hand == UnityEngine.XR.XRNode.LeftHand ? Move : Look;
    public static float TriggerFloat(UnityEngine.XR.XRNode hand) => hand == UnityEngine.XR.XRNode.LeftHand ? Fire2 : Fire;
    public static bool PrimaryButtonPress(UnityEngine.XR.XRNode hand) => hand == UnityEngine.XR.XRNode.RightHand && A;
    public static bool SecondaryButtonPress(UnityEngine.XR.XRNode hand) => false;
}

namespace GPhys
{
    public partial class Plugin : MonoBehaviour
    {
        public static Plugin Instance;
        public bool didGameFinallyInit = true, menuEnabled;
        public static bool SprintClick, JumpClick;
        public static bool GetJoystickDown_NTS(bool left) => left ? JumpClick : SprintClick;
        public AssetBundle AssetBundle;
        public UnityEngine.Audio.AudioMixer mainMixer;
        public GameObject BulletHolePrefab, BulletHoleBloodPrefab;
        public List<GameObject> createdObjects = new List<GameObject>();
        public List<IGPhysPlugin> customPlugins = new List<IGPhysPlugin>();
        public class GPhysObject { public GameObject Prefab; }
        public List<GPhysObject> allPrefabs = new List<GPhysObject>();
        public static IEnumerable<GNPC> EmulateFindGNPC() => FindObjectsOfType<GNPC>();
        public GameObject SpawnObjectWithName(string name, Vector3 at, Quaternion turn, bool allowApproximateName = true) =>
            customSpawnables.ContainsKey(name) ? SpawnCustomObject(name, at, turn) : null;
//REGISTER//
//UPDATE//
    }
}
namespace GPhys.PhysNetwork
{
    public static class PhysNetworking
    {
        public static bool IsSpawningReplica;
        public static void RegisterSpawnedProp(GameObject body, string name) { }

        // everything that would have gone out.
        public static readonly List<string> Sent = new List<string>();
        internal static bool CanPublishPossession => true;
        internal static void PublishPossession(GNPC npc, NpcPossessionRig rig, Animator animator, bool arms, bool announce) { if (Sent.Count == 0 || Sent[Sent.Count - 1] != "pose") Sent.Add("pose"); }
        internal static void EndPossession(GNPC npc) => Sent.Add("end");
        internal static void SetObjectOwnership(GameObject thing, bool mine) { }
        internal static void PublishNpcEffect(GNPC npc, string effect, Vector3 origin, Vector3 vector, Vector3 extra = default) => Sent.Add($"fx {effect} {vector:0.0} {extra:0.0}");
        internal static void PublishNpcVoice(GNPC npc, string token, float value) => Sent.Add($"voice {token} {value}");
        internal static bool DamageFromPossession(GNPC npc, VRRig rig, float damage, GTHealth.DamageType type)
        {
            Sent.Add($"hit {rig.Creator.UserId} {damage} {type}");
            return true;
        }
        internal static bool RouteDamageToPossession(GNPC npc, float damage, GTHealth.DamageType type) => false;
        internal static void SendNetwEvent(string name, params string[] args) => Sent.Add(name);
        internal static GNPC Ridden;
        internal static GNPC ResolvePossessionTarget(VRRig rig) => Ridden;
        internal static bool DamagePlayerFromShot(GNPC actor, Transform shooter, VRRig target, float damage)
        {
            Sent.Add($"shot {target.Creator.UserId} {damage} {!actor && ShootLibrary.IsLocalPlayer(shooter)}");
            return true;
        }
        internal static VRRig FindPossessionPlayer(Vector3 from, Vector3 way, float far, float radius) => GlobalPlayerManager.Instance.ActiveRigs.FirstOrDefault(rig =>
        {
            Vector3 gap = rig.headMesh.transform.position - from;
            float along = Vector3.Dot(gap, way);
            return along >= 0f && along < far && (gap - way * along).magnitude < .3f + radius;
        });
    }
    public class NetworkedObject : MonoBehaviour { public bool isMine = true; }
    internal static class NpcParticleRelay { internal static void Replay(GNPC npc, string effect, Vector3 point, Vector3 direction, Vector3 extra) => PhysNetworking.Sent.Add("relay " + effect); }
}
namespace GPhys.Abstracts
{
    public abstract class GWeapon : MonoBehaviour
    {
        public Transform shootPoint;
        public float maxRange, damage, fireCooldown, reloadTime;
        public int maxAmmo;
        public AudioSource audioSource;
        public GameObject bulletHolePrefab, bulletHoleBloodPrefab;
        protected int currentAmmo;
        protected bool isReloading;
        protected float lastShotTime;
        public GPhysHoldable devHoldable;
        public abstract int GetCurrentAmmo();
        public abstract int GetMaxAmmo();
        public abstract bool IsReloading();
        public abstract void Shoot(bool leftHand);
        public abstract void StartReload();
        public abstract void DoRecoil(Transform hand);
        public static int Hits;
        public virtual void ProcessHit(RaycastHit hit) => Hits++;
    }
    // same life as the real one: Start, a think every so often, damage, death.
    public abstract class GNPC : MonoBehaviour
    {
        public abstract string NpcClass { get; }
        public virtual bool CanBleed => true;
        public float maxHealth = 100;
        protected float currentHealth, thinkInterval = .1f;
        protected bool isDead, isDangerous;
        public bool isMachineryOrPowerful, deathCreatesRagdoll = true;
        public string lastAttacker = "";
        public LayerMask groundLayer = 1;
        public bool Replica;
        protected internal bool IsNetworkReplica => Replica || PhysNetwork.PhysNetworking.IsSpawningReplica;
        public bool canThink => !isBeingMindControlled;
        public bool IsDead => isDead;
        public bool IsDangerous => isDangerous;
        public event Action<GNPC> OnDeath;
        public Vector3 currentTargetLookAt;
        public Vector3 GetHullMins() => Vector3.one * -.5f;
        public Vector3 GetHullMaxs() => Vector3.one * .5f;
        public virtual Vector3 EyePosition() => transform.position;
        public static bool AreFriendlyAllies(GNPC a, GNPC b) => false;
        public static Transform GlobalGorillaTransform => Camera.main ? Camera.main.transform : null;
//POSSESSION//
        public float CurrentHealth => currentHealth;
        protected virtual void InitializeGNPC() => currentHealth = maxHealth;
        protected virtual void Start() { InitializeGNPC(); StartCoroutine(Loop()); }
        IEnumerator Loop() { while (!isDead) { if (canThink) Think(); yield return new WaitForSeconds(thinkInterval); } }
        protected abstract void Think();
        protected abstract void OnDie();
        protected abstract void HandleStateChange();
        public abstract string GetCurrentState();
        public abstract void HandleForceChangeState(string state);
        public virtual void FixedUpdate() { }
        public virtual void Gib() => Destroy(gameObject);
        public virtual void OnBleedEffect(Vector3 hit, float size = 1f) { }
        protected virtual void OnTakeDamage(float damage) { }
        protected virtual void OnDestroy() { }
        public void TakeDamage(float amount, Types.GTHealth.DamageType type, Vector3 at, Vector3 normal) => TakeDamage(amount, "a bullet");
        public void TakeDamage(float amount, Types.GTHealth.DamageType type, string attacker) => TakeDamage(amount, attacker);
        public void TakeDamage(float amount, Types.GTHealth.DamageType type, Vector3 at, Vector3 normal, string attacker) => TakeDamage(amount, attacker);
        public void TakeDamage(float amount, string attacker)
        {
            if (isDead) return;
            lastAttacker = attacker;
            amount = Types.Lua.GLua.FilterDamage("NPCTakeDamage", amount, this, amount, lastAttacker);
            if (amount <= 0f) return;
            currentHealth -= amount;
            OnTakeDamage(amount);
            if (currentHealth > 0) return;
            isDead = true;
            Types.Lua.GLua.RunHook("OnNPCKilled", this, lastAttacker);
            OnDeath?.Invoke(this);
            OnDie();
        }
    }
}
namespace GPhys.Types
{
    public static class ModdingLockedMeasures { public static bool isInModdedLobby; }
    public enum CallBackType { OnJoinedRoom, OnLeftRoom, OnPlayerEnteredRoom, OnPlayerLeftRoom }
    public class GPCallbacks
    {
        public static GPCallbacks Instance = new GPCallbacks();
        public void AddCallback(CallBackType type, Action action) { }
        public void AddCallback<T>(CallBackType type, Action<T> action) { }
    }
    public class VRGUI : MonoBehaviour { public static VRGUI Instance; public static string Caption;
        public void UpdateHealth(float health) { }
        public void ShowCaptionsText(string text, Color color, float seconds, bool token) => Caption = text; public TMPro.TextMeshProUGUI ConsoleText; public TMPro.TMP_InputField ConsoleInput; }
    public static class SpawnMenu
    {
        public static int Refreshes;
        public static void RefreshCustomSpawnables() => Refreshes++;
        public static void RefreshLuaAddons() { }
    }
    public class HEVSuit : MonoBehaviour
    {
        public static HEVSuit Instance;
        public static bool IsDesktop = true;
        public GPhysHoldable[] allHoldables;
        public GPhysHoldable currentHoldable;
        public void SetHoldable(GPhysHoldable h)
        {
            if (currentHoldable) currentHoldable.OnDeselect();
            currentHoldable = h;
            if (h) h.OnSelect();
        }
        public void NoHoldable() => SetHoldable(null);
//HOLDABLES//
    }
    public class GWeaponSelect : MonoBehaviour
    {
        public static GWeaponSelect Instance;
        public static bool CanAddItems => Instance;
        public readonly Dictionary<int, string> Items = new Dictionary<int, string>();
        public void AddItem(string name, int slot) => Items.Add(slot, name);
        public void RemoveItem(int slot) => Items.Remove(slot);
    }
    public static class GPhysGorTag { public static bool isInVehicle; }
    public class GlobalPlayerManager { public static GlobalPlayerManager Instance = new GlobalPlayerManager(); public List<VRRig> ActiveRigs = new List<VRRig>(); }
    internal sealed class RemotePossessionView : MonoBehaviour { internal string Owner; internal bool Following = true; }
    public enum BulletType { Pistol, Rifle, Shotgun, AR2, Rocket }
    public class ShootLibrary : MonoBehaviour
    {
        public static ShootLibrary Instance;
        public static readonly List<string> Shots = new List<string>();
//PLAYERS//
        internal float ShotDamageMultiplier(BulletType type, float damage) => damage / 5f;
        public bool FireShot(BulletType type, Vector3 from, Vector3 to, Transform shooter, Action<Transform, float, Vector3> onHit = null, float damageMultiplier = 1f,
            List<Transform> ignore = null, bool networkShot = false, float spreadDegrees = -1f)
        {
            Shots.Add($"{type} x{damageMultiplier} spread {spreadDegrees}");
            foreach (var hit in Physics.RaycastAll(from, to - from, 100f).OrderBy(h => h.distance))
                if (!hit.transform.IsChildOf(shooter)) { onHit?.Invoke(hit.transform, 5f * damageMultiplier, hit.point); return true; }
            return false;
        }
    }
    public static class DesktopMouse
    {
        public static bool Active = true, Attack, Attack2;
        public static Vector3 AimFrom(Vector3 from, Vector3 forward, float range) => forward;
    }
    public static class GSounds { public static AudioClip Get(string name) => name.Contains("nope") ? null : AudioClip.Create(name, 64, 1, 8000, false); }
    public class ExplosionLibrary
    {
        public static ExplosionLibrary Instance = new ExplosionLibrary();
        public enum HL2Visual { Auto, None, Explosion, AR2Explosion }
//EXPLOSION//
        public readonly Dictionary<string, ExplosionData> Kinds = new Dictionary<string, ExplosionData> { ["Default"] = new ExplosionData { BoomSFX = new AudioClip[0] }, ["Big"] = new ExplosionData { ExplosionRadius = 1200f, DamageAmount = 9999f } };
        public ExplosionData GetExplosionData(string name) => Kinds.TryGetValue(name, out var data) ? data : null;
        public IEnumerable<string> GetExplosionNames() => Kinds.Keys;
        public static readonly List<(ExplosionData Data, Vector3 At, bool Npcs, int Frame)> Blasts = new List<(ExplosionData, Vector3, bool, int)>();
        public static int Depth, Deepest;
        public static GNPC Shooter;
        // same order as the real one: anything near gets hurt while its still going off.
        internal void Explode(ExplosionData data, Vector3 at, GNPC shooter, bool npcs = true)
        {
            Depth++;
            Shooter = shooter;
            Deepest = Mathf.Max(Deepest, Depth);
            Blasts.Add((data, at, npcs, Time.frameCount));
            if (npcs) foreach (var npc in Plugin.EmulateFindGNPC().ToArray()) if (Vector3.Distance(npc.transform.position, at) < data.ExplosionRadius * .6f) npc.TakeDamage(data.DamageAmount, "Explosion");
            Depth--;
        }
    }
    internal sealed class SourceEffects
    {
        internal sealed class Effect { internal string Name; internal Transform On; internal Vector3 At; internal bool Stopped, Finished; internal void Stop() => Stopped = true; }
        internal sealed class Node { internal string Name; }
        internal sealed class Shelf { internal readonly List<Node> All = new List<Node> { new Node { Name = "vortigaunt_hand_glow" }, new Node { Name = "burning_gib_01" } }; }
        internal sealed class Shop { internal readonly Shelf Library = new Shelf(); }
        internal static bool Ready = true;
        internal static readonly Shop Store = new Shop();
        internal static readonly List<Effect> Played = new List<Effect>();
        internal static bool Has(string name) => Store.Library.All.Any(n => string.Equals(n.Name, name, StringComparison.OrdinalIgnoreCase));
        internal static Effect Play(string name, Vector3 at, Quaternion turn) => Add(new Effect { Name = name, At = at });
        internal static Effect Attach(string name, Transform to, Vector3 offset = default) => Add(new Effect { Name = name, On = to });
        static Effect Add(Effect effect) { Played.Add(effect); return effect; }
    }
    public static class BloodSystem { public static int Splashes; public static void SplashBlood(Vector3 at, float size = 1, float[] rgb = null) => Splashes++; }
    public static class FlameManager
    {
        public static readonly List<GameObject> Burning = new List<GameObject>();
        public static GameObject SpawnFlame(string kind, Vector3 at, Quaternion turn, float seconds) => new GameObject("flame");
        public static void IgniteEntity(GameObject thing, bool player) => Burning.Add(thing);
        public static void ExtinguishEntity(GameObject thing) => Burning.Remove(thing);
        public static bool IsEntityBurning(GameObject thing) => Burning.Contains(thing);
    }
    public class FizzleManager { public static FizzleManager Instance = new FizzleManager(); public void FizzleObject(GameObject thing, float seconds, bool electrical = false) => UnityEngine.Object.Destroy(thing, seconds); }
    public static class DecalSystem
    {
        public static int Holes;
        public static Texture Last;
        public static void CreateBulletHole(RaycastHit hit, Vector3 way) => Holes++;
        public static GameObject Project(RaycastHit hit, Texture texture, bool gray, float size, float seconds) { Last = texture; return new GameObject("decal"); }
    }
    public class GlobalEffects { public class ScreenEffects { public static ScreenEffects Instance = new ScreenEffects(); public static implicit operator bool(ScreenEffects it) => it != null; public Action HidePlayerForPossession() => () => { }; public static int Shakes, Flashes;
        internal void INTERN_SCREENSHAKE(Vector3 at, float a, float f, float d, float r, bool air) => Shakes++; public void FlashScreen(float seconds, Color color) => Flashes++; } }
    public static class HL2Props { internal static void DressBaked(string path, GameObject thing) { } }
    public class HL2FXLibrary { public static bool Ready; public static HL2FXLibrary Instance = new HL2FXLibrary(); public static readonly List<string> Did = new List<string>();
        public class Trail { public bool Removed; public float Life; public void SetLifetime(float seconds) => Life = seconds; public void Remove() => Removed = true; }
        public Trail Last;
        Trail New(string what) { Did.Add(what); return Last = new Trail(); }
        public Trail CreateSmokeTrail(Transform on) => New("smoke trail");
        public Trail CreateFireTrail(Transform on) => New("fire trail");
        public Trail CreateRocketTrail(Transform on) => New("rocket trail");
        public void Sparks(Vector3 at, int a, int b, Vector3 way) => Did.Add("sparks");
        public void Smoke(Vector3 at) => Did.Add("smoke");
        public void Steam(Vector3 at, Vector3 way, float a, float b, float c, float d, float e, float f, Color g, float h) => Did.Add("steam");
        public void Dust(Vector3 at, Vector3 way, float a, float b) => Did.Add("dust");
        public void Explosion(Vector3 at, float a) => Did.Add("explosion");
        public void AR2Explosion(Vector3 at, Vector3 way, float a) => Did.Add("ar2explosion");
        public void GaussExplosion(Vector3 at, Vector3 way) => Did.Add("gaussexplosion");
        public void EnergySplash(Vector3 at, Vector3 way) => Did.Add("energysplash");
        public void Ricochet(Vector3 at, Vector3 way) => Did.Add("ricochet");
    }
    public class NotificationSystem
    {
        public enum NotificationType { Generic }
        public static NotificationSystem Instance = new NotificationSystem();
        public void ShowNotification(NotificationType type, string text, float seconds) { }
    }
    public class GTHealth
    {
        public enum DamageType { Normal, Bullet, Slash, Blast, Acid }
        public static GTHealth Instance = new GTHealth();
        public static implicit operator bool(GTHealth it) => it != null;
        public float currentHealth = 100, maxHealth = 100;
        public void Damage(float amount, DamageType type, string who) =>
            currentHealth -= Lua.GLua.FilterDamage("PlayerTakeDamage", amount, amount, type.ToString(), who);
        public void DoLaunch(Vector3 way) { }
        public void Heal(float amount) => currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        public void Suicide() => currentHealth = 0;
    }
}
namespace GPhys.Types.GameModes
{
    internal sealed class BeTheMonster
    {
        internal static BeTheMonster Active => null;
        internal bool AllowsPossession(GNPC npc) => true;
        internal void PossessionEnded(GNPC npc) { }
    }
}
namespace GPhys.Types.Maps.GoldSrc
{
    internal static class GameBindings { internal static bool IsPlayer(GameObject thing) => thing.transform.IsChildOf(GorillaLocomotion.GTPlayer.Instance.transform); }
}
namespace GPhys.Types.Networking { internal sealed class GhostMonsterDriver : ScriptableObject { internal Transform AimVictim(Vector3 aim, float range) => null; } public static class GPhysNetworkPlayer { public const int SlotCount = 17; } public static class GhostPlayers { public static void SettingsChanged() { } } }
namespace GPhys.Types.Objects
{
    public class GPhysHoldable : MonoBehaviour
    {
        public struct HoldPoint { public Transform point; }
        public bool isHeld, isMine = true;
        public void Setup(HoldPoint[] points)
        {
            transform.SetParent(GorillaTagger.Instance.offlineVRRig.transform, false);
            transform.SetLocalPositionAndRotation(points[0].point.localPosition, points[0].point.localRotation);
            gameObject.SetActive(false);
        }
        public void OnSelect() { isHeld = true; gameObject.SetActive(true); }
        public void OnDeselect() { isHeld = false; gameObject.SetActive(false); }
    }
    internal static class AGrunt { internal static Transform HitTarget(Collider hit) => hit.GetComponentInParent<GNPC>() is { } npc && npc ? npc.transform : hit.GetComponentInParent<VRRig>() is { isLocal: false } rig ? rig.headMesh.transform : null; }
    public class PhysicObject : MonoBehaviour { public Rigidbody rb; public AudioSource source; }
    internal static class CombineTurrets { internal static Material SpriteMaterial(string name) => null; }
    public static class PhysGun { public static bool IsPlayerCollider(Collider c) => c && (c.name.StartsWith("Player") || c.GetComponentInParent<VRRig>()); }
}
public static class FixtureLogNotify { }
namespace GPhys { internal static class LogNotify { public static void Push(string text, int level) => LuaLog.Lines.Add(text); } }
public static class LuaLog { public static readonly List<string> Lines = new List<string>(); }
