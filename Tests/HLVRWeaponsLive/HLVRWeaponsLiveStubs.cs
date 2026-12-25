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

// Stand-ins for the Gorilla Tag and GPhys systems the real HL:VR weapon code (HLVRWeaponBase.cs, HLVRReload.cs, the guns,
// Crowbar.cs) touches, so the guns can be held, reloaded and fired by scripted hands in a throwaway Unity project.
// GWeapon is a copy of the real base's fields and abstract surface; its hit routing to NPCs isn't under test here.
global using static GPhys.Types.Usings;
using System;
using System.Collections.Generic;
using System.Linq;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]

public class ControllerInputPoller : MonoBehaviour
{
    public static ControllerInputPoller instance;
    public Vector2 rightControllerPrimary2DAxis, leftControllerPrimary2DAxis;
    public bool rightControllerPrimaryButton, rightControllerSecondaryButton, leftControllerPrimaryButton, leftControllerSecondaryButton;
    public float rightControllerIndexFloat, leftControllerIndexFloat, rightControllerGripFloat, leftControllerGripFloat;
    public bool rightGrab, leftGrab;
    public static float TriggerFloat(UnityEngine.XR.XRNode node) => node == UnityEngine.XR.XRNode.LeftHand ? instance.leftControllerIndexFloat : instance.rightControllerIndexFloat;
    public static float GripFloat(UnityEngine.XR.XRNode node) => node == UnityEngine.XR.XRNode.LeftHand ? instance.leftControllerGripFloat : instance.rightControllerGripFloat;
    public static bool GetGrab(UnityEngine.XR.XRNode node) => node == UnityEngine.XR.XRNode.LeftHand ? instance.leftGrab : instance.rightGrab;
}

public class VRRig : MonoBehaviour
{
    public static VRRig LocalRig;
    public Transform rightHandTransform, leftHandTransform, headMesh;
}

public class GorillaTagger : MonoBehaviour
{
    public static GorillaTagger Instance;
    public VRRig offlineVRRig;
    public Collider bodyCollider, headCollider;
    public Transform leftHandTransform, rightHandTransform;
    public GameObject mainCamera;
    public void StartVibration(bool left, float amplitude, float duration) { Haptics++; }
    public static int Haptics;
}

namespace GPhys.Types.Objects
{
    public static class CombineBall { internal const float LaunchSpeed = 19f; }
}

namespace GorillaLocomotion
{
    public class GTPlayer : MonoBehaviour
    {
        public static GTPlayer Instance;
        public Collider headCollider, bodyCollider;
        public Rigidbody playerRigidBody;
        public float scale = 1f;
        public Vector3 RigidbodyVelocity => Vector3.zero;
        public Transform leftControllerTransform, rightControllerTransform;
        public struct Hand { public Transform controllerTransform; }
        public Hand LeftHand, RightHand;
    }
}

namespace GPhys
{
    public static class Log
    {
        public static readonly List<string> Lines = new();
        public static void Info(object m) { Lines.Add("info " + m); Debug.Log(m); }
        public static void Warn(object m) { Lines.Add("warn " + m); Debug.LogWarning(m); }
        public static void Error(object m) { Lines.Add("error " + m); Debug.LogError(m); }
        public static void Exception(Exception e) { Lines.Add("error " + e); Debug.LogException(e); }
    }
}

namespace EZBHaptic
{
    public static class GPhysHaptics
    {
        public static readonly List<string> Played = new();
        public static void PlayWeaponHaptic(string weapon, string kind) => Played.Add(weapon + "/" + kind);
        public static void PlayVehicleHaptic(string vehicle, string kind) { }
    }
}

namespace GPhys.Types.Networking
{
    public class GPhysNetworkPlayer : MonoBehaviour { public VRRig ParentVRRig; }
    public static class WeaponNetworkMessage
    {
        public static bool TryReadVector(string payload, out Vector3 v) { v = default; return false; }
        public static string FormatVector(Vector3 v) => v.ToString();
    }
}

namespace GPhys.PhysNetwork
{
    public class NpcBodyPose : MonoBehaviour { public object Owner; }
    public class NetworkedObject : MonoBehaviour { public bool isMine = true; }

    public static class PhysNetworking
    {
        public static readonly List<string> Actions = new();
        public static void SendWeaponAction(Component weapon, string action, params object[] data) => Actions.Add(action);
        public static GPhys.Abstracts.GNPC ResolvePossessionTarget(VRRig rig) => null;
        public static VRRig FindPossessionPlayer(Vector3 from, Vector3 direction, float reach, float radius) => null;
        public static bool DamagePlayerFromShot(GPhys.Abstracts.GNPC actor, Transform shooter, VRRig target, float damage)
        {
            ShootLibrary.Damage.Add("remote " + damage);
            return true;
        }
        public static void SendUtilityBeam(Component weapon, string action, Vector3? point) { }

        public readonly struct ExplosiveLaunch
        {
            public readonly Vector3 Origin, Velocity;
            public readonly int Seed;
            public ExplosiveLaunch(Vector3 origin, Vector3 velocity, int seed = 1) { Origin = origin; Velocity = velocity; Seed = seed; }
        }

        public static ExplosiveLaunch AnnounceExplosiveLaunch(Component weapon, string action, Vector3 origin, Vector3 velocity)
        {
            Actions.Add(action);
            return new ExplosiveLaunch(origin, velocity);
        }
        public static void PublishExplosiveEvent(ExplosiveLaunch launch, string action, Vector3 point, bool snapshot = false) { }
        public static void TrackExplosiveReplica(string sender, ExplosiveLaunch launch, GameObject go, Action<Vector3> detonate, Action<Vector3> aim = null) { }
    }
}

namespace GPhys.Abstracts
{
    public abstract class GNPC : MonoBehaviour
    {
        public bool IsDead, deathCreatesRagdoll;
        public static Transform GlobalGorillaTransform;
        public float CurrentHealth;
        public GameObject RagdollCounterpart;
        public Action<GameObject> RagdollClaim;
        public bool Bleeds = true;
        public void OnBleedEffect(Vector3 at) => GPhys.Types.BloodSystem.SplashBlood(at);
        public virtual void TakeDamage(float damage, string attacker = null) => GPhys.Types.ShootLibrary.Damage.Add(name + " " + damage);
        public virtual void TakeDamage(float damage, GPhys.Types.GTHealth.DamageType type, Vector3 point, Vector3 normal, string attacker = null) => TakeDamage(damage, attacker);
    }

    public abstract class GWeapon : MonoBehaviour
    {
        public Transform shootPoint;
        public ParticleSystem shootEffect;
        public float maxRange = 100f;
        public float damage = 25f;
        public float fireCooldown = 0.1f;
        public int maxAmmo = 30;
        public float reloadTime = 1.2f;

        public AudioSource audioSource;
        public AudioClip[] shootSounds;
        public AudioClip[] reloadSounds;
        public AudioClip[] emptyClickSounds;

        public GameObject bulletHolePrefab;
        public float bulletHoleLifetime = 10f;
        public GameObject bulletHoleBloodPrefab;

        public LineRenderer[] debugLines;
        public bool enableDebugLines = false;

        protected int currentAmmo;
        protected bool canShoot = true;
        protected bool isReloading = false;
        protected float lastShotTime = 0f;
        protected bool hasPlayedTriggerSound = false;

        public GPhysHoldable devHoldable;

        protected LineRenderer[] debugRenderes;

        public abstract int GetCurrentAmmo();
        public abstract int GetMaxAmmo();
        public abstract bool IsReloading();
        public abstract void Shoot(bool leftHand);
        public abstract void StartReload();
        public abstract void DoRecoil(Transform hand);

        internal virtual bool AddMapAmmo(int rounds)
        {
            if (rounds <= 0 || currentAmmo >= maxAmmo) return false;
            currentAmmo = Mathf.Min(currentAmmo + rounds, maxAmmo);
            return true;
        }

        internal virtual void PlayNetworkShotEffects()
        {
            shootEffect?.Play();
        }

        public virtual void ProcessHit(RaycastHit hit) { }
    }
}

namespace GPhys.Types
{
    public static class Usings
    {
        public static string LocalNickname() => "fixture";
        public static readonly List<(Vector3 at, Vector3 normal)> Rics = new();
        public static void SpawnRic(Vector3 at, Quaternion turn = default, bool sound = true)
        {
            Rics.Add((at, turn * Vector3.forward));
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Ricochet(at, turn * Vector3.forward);
        }

        // straight from the project instead of the bundle.
        public static T PrecacheAsset<T>(string path) where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#else
            return null;
#endif
        }
    }

    public static class HL2Props { public const float HU = .019f; }
    internal static class Headshots { internal static float Scale(GPhys.Abstracts.GNPC npc, float damage, Vector3 point, Vector3 direction, bool npcTakesHelmetOff = true) => damage; }

    namespace PlayerAnims
    {
        internal static class HEVThirdPerson { internal static Pose? Outside; }
    }

    internal static class WaterEffects
    {
        internal static bool Inside(Vector3 point, out float surface) { surface = 0f; return false; }
        internal static void Splash(Vector3 surface, float scale) { }
        internal static void Bullet(Vector3 from, Vector3 to, float minSplash = 4f, float maxSplash = 8f) { }
    }

    public static class GSounds
    {
        public static readonly List<string> Played = new();
        public static AudioClip Get(string name) { Played.Add(name); return null; }
    }

    public enum BulletType { Pistol, Rifle, AR, AR2, Shotgun, ShotgunDouble, HunterChopper, Magnum }

    public class ShootLibrary
    {
        public static ShootLibrary Instance = new ShootLibrary();
        public static implicit operator bool(ShootLibrary library) => library != null;
        public static readonly List<(BulletType type, Vector3 from, Vector3 to)> Shots = new();
        public static readonly List<string> Damage = new();
        public float ShotDamageMultiplier(BulletType type, float damage) => damage;
        public static int Replays;
        public void ReplayNetworkShot(BulletType type, Vector3 from, Vector3 direction, Transform shooter, float scale) => Replays++;
        public void FireShot(BulletType type, Vector3 from, Vector3 to, object shooter = null, Action<Transform, object, Vector3> onHit = null, float damage = 0f,
            List<Transform> ignore = null, bool networkShot = false, float spread = 0f)
        {
            Shots.Add((type, from, to));
            if (onHit != null && Physics.Raycast(from, to - from, out var hit, 200f)) onHit(hit.transform, null, hit.point);
        }
    }

    public class GTHealth : MonoBehaviour
    {
        public enum DamageType { Normal, Bullet, Explosion, Acid }
        public static GTHealth Instance;
        public void Damage(float amount, DamageType type, string attacker) => ShootLibrary.Damage.Add("player " + amount);
    }

    public class Plugin : MonoBehaviour
    {
        public static Plugin Instance;
        public GameObject GrenadePrefab, SMGGrenadePrefab, mortarPrefab, mortarBoomPrefab;
        public readonly List<GPhysWaterVolume> allWaterVolumes = new();
        public void SpawnCombineBall(Vector3 position, Quaternion rotation, Vector3 velocity, bool tracked = true, bool cosmetic = false) { }
        public void IgnoreAllPlayerColliders(GameObject player, Collider c) { }
    }

    public class HEVSuit : MonoBehaviour
    {
        public static HEVSuit Instance;
        public static bool IsDesktop;
        public bool isPCOrConsoleMode;
        public HEVHand rightHEVHand, leftHEVHand;
        public class HEVHand { public Transform handTransform; public Vector3 AngularVelocity; }
    }

    // the real one reads the mouse, tests press these instead.
    internal static class DesktopMouse
    {
        internal static bool Active, Attack, Attack2;
        internal static Vector3 AimFrom(Vector3 muzzle, Vector3 forward, float range = 200f) => forward;
        internal static bool UnderCrosshair(Transform view, float range, out RaycastHit hit) => Physics.Raycast(view.position, view.forward, out hit, range);
    }

    public static class VibrationManager
    {
        public static int Shots;
        public static void GunshotVibration(bool left) => Shots++;
        public static void RocketLaunchVibration(bool left) { }
    }

    public class ScentManager
    {
        public enum ScentType { Position }
        public enum Scents { Gunfire }
        public static void CreateScent(ScentType type, Scents scent, Vector3 p, float a, float b, bool c, Transform follow = null) { }
    }

    public class VRGUI : MonoBehaviour
    {
        public static VRGUI Instance;
        public static readonly List<string> Captions = new();
        public void ShowCaptionsText(string token, Color color, float duration = 5f, bool isToken = true) => Captions.Add(token);
    }

    public static class BloodSystem
    {
        public static int Splashes;
        public static void SplashBlood(Vector3 p) => Splashes++;
    }

    public class ImpactSoundManager
    {
        public enum SurfaceType { Body, Flesh, Metal }
        public enum ImpactType { ImpactSoft, ImpactHard, ImpactBullet }
        public static ImpactSoundManager Instance = new();
        public static implicit operator bool(ImpactSoundManager m) => m != null;
        public static readonly List<string> Played = new();
        public AudioClip GetRandomSound(SurfaceType s, ImpactType t) { Played.Add(s + " " + t); return null; }
    }

    public static class ComponentExtensions { public static void PlayClipAtPoint(AudioClip clip, Vector3 at, float volume = 1f, float pitch = 1f) { } }

    internal static class BulletDecals
    {
        internal static bool CanBleed(GPhys.Abstracts.GNPC npc) => npc.Bleeds;
        internal static ImpactSoundManager.SurfaceType GetSurface(Collider c) => c.name.StartsWith("Metal") ? ImpactSoundManager.SurfaceType.Metal : ImpactSoundManager.SurfaceType.Body;
    }

    public static class DecalSystem
    {
        public static readonly List<(string what, Vector3 at)> Marks = new();
        public static void CreateBulletHole(RaycastHit hit, Vector3 direction) => Marks.Add((hit.collider.name, hit.point));
    }

    public class GTWaterSplashManager
    {
        public static GTWaterSplashManager Instance = new();
        public static implicit operator bool(GTWaterSplashManager m) => m != null;
        public static readonly List<Vector3> Splashes = new();
        public void SpawnSplash(Vector3 at, Quaternion turn, float scale) => Splashes.Add(at);
    }

    public class ExplosionData { public bool IsLethal; public float DamageAmount, ExplosionRadius; public AudioClip[] BoomSFX; internal ExplosionData WithDamage(float damage) { var copy = (ExplosionData)MemberwiseClone(); copy.DamageAmount = damage; return copy; } }
}

namespace GPhys.Types.Objects
{
    public static class Ragdoll
    {
        public static bool IsHelperBody(Transform root, Rigidbody body) => false;
        public static void ApplyHitImpulse(GameObject body, Vector3 velocity, Vector3 point) { }
    }

    public class GPhysWaterVolume : MonoBehaviour { public Component water; }
    internal static class RetroPlayerTargets
    {
        internal static bool IsAttackCollider(Collider c) => c && !c.isTrigger;
        internal static bool DamageRemote(Transform target, float damage, string attacker) => false;
    }
    public class BaseZombie : MonoBehaviour { public void TakeDamage(float d, GTHealth.DamageType t, Vector3 p, Vector3 n) => ShootLibrary.Damage.Add(name + " " + d); }
    public class Headcrab : GPhys.Abstracts.GNPC { public void TakeClubDamage(float d) => ShootLibrary.Damage.Add(name + " club"); }
    public class Houndeye : GPhys.Abstracts.GNPC { }
    public class FixtureTarget : GPhys.Abstracts.GNPC { }
    internal static class AGrunt { internal static bool HitTarget(Collider c) => false; }
    public class Barnacle : GPhys.Abstracts.GNPC { public void TakeDamageClub(float d) => ShootLibrary.Damage.Add(name + " club"); }

    public class ExplosiveObject : MonoBehaviour
    {
        public bool Authoritative, WaitForNetworkDetonation, destructOnTouch;
        public ExplosionData explosionData = new ExplosionData();
        public ParticleSystem effect;
        public AudioSource source;
        public float explosionDelay;
        public Action frameBeforeDestroy;
        public Action<Vector3> PublishDetonation;
        public void DetonateAt(Vector3 p) { }
        public void TryExplode() { }
        public void Explode() { }
    }

    public class Rocket : MonoBehaviour
    {
        internal Action<Vector3> PublishAim;
        Vector3 velocity;
        public void Initialize(Vector3 v, bool local, bool wait) { velocity = v; }
        public void SetTarget(Vector3 p) { }
        void Update() { transform.position += velocity * Time.deltaTime; }
    }

    public class Gonarch : GPhys.Abstracts.GNPC
    {
        public class GonarchMortar : MonoBehaviour
        {
            public bool Authoritative, WaitForNetworkDetonation;
            public Action<Vector3> PublishDetonation;
            public object baseGon;
            public float damage;
            public void Init(params object[] a) { }
            public void DetonateAt(Vector3 p) { }
        }
    }

    public sealed class HL2Grenade : MonoBehaviour
    {
        public static AudioClip[] ExplosionClips = Array.Empty<AudioClip>();
        public bool armed = true;
        public Transform ring;
        public void PlayPullPin() { }
        public static HL2Grenade Apply(GameObject g) => g.GetComponent<HL2Grenade>() ?? g.AddComponent<HL2Grenade>();
    }
}

namespace GPhys.Types.Maps.Source
{
    internal static class SourceCollision
    {
        internal static bool Active => false;
        internal static bool Shot(Collider c) => c.gameObject.layer != 2;
    }
    internal static class SourceEntityIO
    {
        internal static void WeaponNoise(Vector3 at, Transform owner, bool impact) { }
        internal static void WeaponHit(Collider c, float damage, Vector3 at, Transform shooter) { }
    }
}

namespace GPhys.Types.Maps.GoldSrc
{
    internal static class GameBindings { internal static bool IsPlayer(GameObject o) => false; }
    public class GoldSrcActor : MonoBehaviour { public static bool ApplyHit(Collider c, float damage, GameObject by) => false; }
}

namespace GPhys.Types
{
    public static class GConsole
    {
        public sealed class ConVar
        {
            readonly string value;
            public ConVar(string name, string value, string help = "") { this.value = value; }
            public float GetFloat() => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}

namespace Achievements
{
    public class AchievementsManager { public static AchievementsManager Instance; public void UnlockAchievement(string id) { } }
}

namespace Maps.GoldSrc
{
    public static class GoldSrcActor { public static bool ApplyHit(Collider c, float damage, GameObject by) => false; }
}

[DefaultExecutionOrder(10000)]
public sealed class FingerDriver : MonoBehaviour
{
    static readonly (bool left, int finger, string bone, Vector3 open, Vector3 closed)[] Map =
    {
        (true, 0, "thumb.01.L", new Vector3(-53.032f, -58.094f, -21.055f), new Vector3(-68.870f, 11.858f, -189.617f)),
        (true, 0, "thumb.02.L", new Vector3(1.849f, 25.931f, -5.957f), new Vector3(1.849f, 25.931f, -66.225f)),
        (true, 1, "f_index.01.L", new Vector3(6.774f, -80.465f, -7.480f), new Vector3(6.774f, -80.465f, -97.480f)),
        (true, 1, "f_index.02.L", new Vector3(0.656f, 2.550f, -2.565f), new Vector3(0.656f, 2.550f, -92.565f)),
        (true, 1, "f_index.03.L", new Vector3(0.654f, 13.856f, -13.903f), new Vector3(10.056f, 11.961f, -122.278f)),
        (true, 2, "f_middle.01.L", new Vector3(-15.603f, -96.912f, -1.152f), new Vector3(-15.603f, -96.912f, -91.152f)),
        (true, 2, "f_middle.02.L", new Vector3(-0.719f, 4.559f, -4.556f), new Vector3(-0.719f, 4.559f, -94.556f)),
        (true, 2, "f_middle.03.L", new Vector3(-2.547f, 12.619f, -12.652f), new Vector3(-4.017f, 5.962f, -102.270f)),
        (false, 0, "thumb.01.R", new Vector3(-53.032f, -29.554f, 21.055f), new Vector3(-85.977f, 10.769f, 82.869f)),
        (false, 0, "thumb.02.R", new Vector3(1.849f, -25.932f, 5.957f), new Vector3(-1.037f, 0.786f, 96.150f)),
        (false, 1, "f_index.01.R", new Vector3(6.664f, -7.196f, 7.473f), new Vector3(6.664f, -7.196f, 97.473f)),
        (false, 1, "f_index.02.R", new Vector3(0.930f, -2.543f, 2.567f), new Vector3(0.000f, 0.000f, 92.567f)),
        (false, 1, "f_index.03.R", new Vector3(13.248f, -83.273f, 4.407f), new Vector3(103.248f, -83.273f, 4.407f)),
        (false, 2, "f_middle.01.R", new Vector3(-15.730f, 96.910f, 1.146f), new Vector3(-15.730f, 96.910f, 91.146f)),
        (false, 2, "f_middle.02.R", new Vector3(-0.440f, -4.547f, 4.548f), new Vector3(-0.440f, -4.547f, 94.548f)),
        (false, 2, "f_middle.03.R", new Vector3(-2.695f, -12.620f, 12.689f), new Vector3(-2.695f, -12.620f, 102.689f)),
    };
    (Transform bone, bool left, int finger, Quaternion open, Quaternion closed)[] bones;

    void Awake()
    {
        var centres = GetComponentsInChildren<Transform>(true).Where(t => t.name == "CenterHand" && t.parent).ToArray();
        Transform Hand(bool left) => centres.FirstOrDefault(t => t.parent.name == (left ? "hand.L" : "hand.R"))?.parent;
        bones = Map.Select(m => (Hand(m.left) ? Hand(m.left).GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == m.bone) : null, m.left, m.finger, Quaternion.Euler(m.open), Quaternion.Euler(m.closed)))
            .Where(b => b.Item1).ToArray();
        Debug.Log($"[weapons live] finger driver: {bones.Length} of {Map.Length} bones");
    }

    void LateUpdate()
    {
        foreach (var b in bones)
            GPhys.Types.HandPoser.Bend(b.bone, b.open, b.closed, GPhys.Types.HandPoser.Curl(b.left, b.finger, 0f));
    }
}


[DefaultExecutionOrder(5000)]
public sealed class LateAction : MonoBehaviour
{
    public static System.Action Act;
    void LateUpdate() => Act?.Invoke();
}
