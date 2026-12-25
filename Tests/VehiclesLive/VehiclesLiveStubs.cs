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

// Stand-ins for the Gorilla Tag and GPhys systems the real GVehicle / Jalopy / ScoutCar code touches, so the vehicle
// physics can run on its own in a throwaway Unity project. Only what the vehicle code reads is here.
global using static GPhys.Types.Usings;
using System;
using System.Collections.Generic;
using GPhys.Abstracts;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]

public class ControllerInputPoller : MonoBehaviour
{
    public static ControllerInputPoller instance;
    public Vector2 rightControllerPrimary2DAxis;
    public bool rightControllerPrimaryButton, rightControllerSecondaryButton, leftControllerPrimaryButton, leftControllerSecondaryButton;
    public float rightControllerIndexFloat, leftControllerIndexFloat, rightControllerGripFloat, leftControllerGripFloat;
    public bool rightGrab, leftGrab;
    public Vector2 leftControllerPrimary2DAxis;
    public static float TriggerFloat(UnityEngine.XR.XRNode node) => node == UnityEngine.XR.XRNode.RightHand ? instance.rightControllerIndexFloat : instance.leftControllerIndexFloat;
    public static bool GetGrab(UnityEngine.XR.XRNode node) => node == UnityEngine.XR.XRNode.RightHand ? instance.rightGrab : instance.leftGrab;
}

public static class FixtureComponentExtensions
{
    public static T AddComponent<T>(this Component c) where T : Component => c.gameObject.AddComponent<T>();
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
    public void StartVibration(bool left, float amplitude, float duration) { }
}

namespace GorillaLocomotion
{
    public class GTPlayer : MonoBehaviour
    {
        public static GTPlayer Instance;
        public Collider headCollider, bodyCollider;
        public Transform turnParentTransform;
        public GameObject turnParent;
        public Rigidbody playerRigidBody;
        public Camera mainCamera;
        public bool isClimbing, disableMovement;
        public UnityEngine.Object CurrentClimber;
        public float scale = 1f;
        public Vector3 RigidbodyVelocity => playerRigidBody ? playerRigidBody.linearVelocity : Vector3.zero;
        public void EndClimbing(UnityEngine.Object climber, bool a) { }
        public void TeleportTo(Vector3 position, Quaternion rotation) { transform.position = position; }
    }
}

namespace GPhys
{
    public static class Log
    {
        public static void Info(object m) => Debug.Log(m);
        public static void Warn(object m) => Debug.LogWarning(m);
        public static void Error(object m) => Debug.LogError(m);
    }
}

namespace EZBHaptic
{
    public static class GPhysHaptics
    {
        public static void PlayVehicleHaptic(string vehicle, string kind) { }
        public static void PlayWeaponHaptic(string weapon, string kind) { }
    }
}

namespace GPhys.PhysNetwork
{
    public class NetworkedObject : MonoBehaviour { public bool isMine = true; }
    public interface IGPhysObservable
    {
        void OnGPhysSerializeView(Dictionary<string, object> data);
        void OnGPhysDeserializeView(Dictionary<string, object> data);
    }

    public static class PhysNetworking
    {
        public static void PublishVehicleState(GVehicle v) { }
        public static bool CanDriveVehicle(GVehicle v) => true;
        public static bool TryReadWorldRotation(object data, out Quaternion rotation) { rotation = Quaternion.identity; return false; }
        public static bool PublishLegacyVehicleAim(GVehicle v, string action, object data) => false;
        public static void PublishVehicleShot(GVehicle v, string action, object[] data) { }
        public static string QuaternionToString(Quaternion q) => q.ToString();
        public static void SendWeaponAction(GPhys.Types.Objects.GPhysHoldable held, string action, string payload = null) { }
    }
}

namespace GPhys.Abstracts
{
    public abstract class GNPC : MonoBehaviour
    {
        public virtual string NpcClass => "";
        public abstract string GetCurrentState();
        public abstract void HandleForceChangeState(string newState);
        protected abstract void HandleStateChange();
        protected abstract void OnDie();
        protected abstract void Think();
        public virtual void TakeDamage(float damage, string attacker = null) { }
        public bool IsDead;
        public float maxHealth = 100f;
        public virtual void Gib() { }
    }
}

namespace GPhys.Types
{
    public class GTHealth { public enum DamageType { Normal } }

    public static class ComponentExtensions
    {
        public static void PlayClipAtPoint(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f) { }
        public static void Destroy(this Component part) => UnityEngine.Object.Destroy(part);
        public static Transform FindBone(this Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = c.FindBone(name); if (f) return f; }
            return null;
        }
    }

    // no particle pack in here, the buster falls back to the prefab's own effects.
    internal static class SourceEffects
    {
        internal static GPhys.Types.Maps.Source.SourceParticleEffect Attach(string name, Transform to) => null;
        internal static GPhys.Types.Maps.Source.SourceParticleEffect Play(string name, Vector3 at, Quaternion facing) => null;
    }

    public static class GSounds
    {
        public static AudioClip Get(string name) => null;
    }

    public static class GPhysGorTag
    {
        public static bool isInVehicle;
        public static GVehicle Vehicle;
    }

    public static class ModdingLockedMeasures { public static bool isInModdedLobby = true; }

    public static class VehicleSeatPose
    {
        public static Pose Frame(Transform seat) => new Pose(seat.position, seat.rotation);
    }

    public sealed class VehicleRider
    {
        public bool Active { get; private set; }
        internal bool Mount(GorillaLocomotion.GTPlayer rider, Pose seat, Vector3 eye, float lookYaw, Transform trackedHead = null) { Active = true; return true; }
        internal void Follow(Pose seat, float lookYaw, Transform trackedHead = null) { }
        internal void Dismount(Vector3? exit) { Active = false; }
    }

    public static class Usings
    {
        public static string LocalNickname() => "fixture";
        public static T PrecacheAsset<T>(string name) where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            foreach (var id in UnityEditor.AssetDatabase.FindAssets(name))
                if (UnityEditor.AssetDatabase.LoadAssetAtPath<T>(UnityEditor.AssetDatabase.GUIDToAssetPath(id)) is { } asset && asset.name == name) return asset;
#endif
            return null;
        }
    }

    public sealed class VehicleHandCollisions
    {
        public void Clear() { }
        public void Refresh(Transform body) { }
    }

    public class HEVSuit : MonoBehaviour
    {
        public static HEVSuit Instance;
        public static float FollowYawOffset;
        public bool isPCOrConsoleMode;
        public HEVHand rightHEVHand, leftHEVHand;
        public class HEVHand
        {
            public Transform handTransform;
            public HandManager manager;
            public class HEVInput { public enum HEVHandInputType { Trigger } }
        }
        public class HandManager { public float GetInput(HEVHand.HEVInput.HEVHandInputType type) => 0f; }
    }

    public enum SurfaceType { Concrete }
    public static class BulletDecals { public static SurfaceType GetSurface(Collider collider) => SurfaceType.Concrete; }
    public enum BulletType { Airboat, Tau }
    // writes down every shot instead of firing it.
    public class ShootLibrary
    {
        public static readonly ShootLibrary Instance = new ShootLibrary();
        public readonly List<(BulletType type, Vector3 from, Vector3 to, List<Transform> ignored, bool networked)> Shots = new();
        public bool FireShot(BulletType type, Vector3 from, Vector3 to, Transform shooter, System.Action<Transform, float, Vector3> onHit = null, float multiplier = 1f,
            List<Transform> ignored = null, bool networked = false, float spread = -1f) { Shots.Add((type, from, to, ignored, networked)); return true; }
        internal void ReplayNetworkShot(BulletType type, Vector3 origin, Vector3 direction, Transform shooter, float multiplier) { }
        internal static void PlaySurfaceImpact(Vector3 position, Vector3 normal, SurfaceType surface, int scale = 1) { }
    }

    public class HL2FXLibrary : MonoBehaviour
    {
        public static bool Ready => false;
        public static HL2FXLibrary Instance => null;
        public void GaussTracer(Vector3 a, Vector3 b, float speed) { }
        public void GaussExplosion(Vector3 p, Vector3 n) { }
        public void EnergySplash(Vector3 p, Vector3 n) { }
        public void Dust(Vector3 p, Vector3 n, float scale, float speed) { }
    }

    public class Plugin : MonoBehaviour
    {
        public static Plugin Instance;
        public List<GPhys.Types.Objects.GPhysWaterVolume> allWaterVolumes = new List<GPhys.Types.Objects.GPhysWaterVolume>();
        public bool menuEnabled;
        public AudioClip[] TauCannonchargeSounds, TauCannonfireSounds, TauCannonaftershockSounds;
        public AudioClip TauCannonoverchargeSound, TauCannonspinUpSound;
    }
}

namespace GPhys.Types.Objects
{
#if !REAL_TAU
    public class TauCannon : MonoBehaviour
    {
        public AudioClip[] chargeSounds, fireSounds, aftershockSounds;
        public AudioClip overchargeSound, spinUpSound;
        public bool isVehicleCannon;
        public GPhys.Abstracts.GVehicle carParent;
        public float primaryDamage, chargeTime;
        public Transform shootPoint;
        public bool IsCharging() => false;
        public void StopCharging() { }
        public void SetAimDirection(Vector3 d) { }
    }
#endif

    public class GPhysWaterVolume : MonoBehaviour
    {
        public float GetSurfaceY() => float.MinValue;
        public bool IsPointInsideXZ(Vector3 p) => false;
    }

    public class GPhysHoldable : MonoBehaviour { public bool isHeld, isMine = true; }

    public class StandIn : GNPC
    {
        public override string GetCurrentState() => "";
        public override void HandleForceChangeState(string newState) { }
        protected override void HandleStateChange() { }
        protected override void OnDie() { }
        protected override void Think() { }
    }
    public class Strider : StandIn
    {
        internal bool CarriedByDropship;
        public StriderBuster attachedBuster;
        public int Gibbed;
        public override void Gib() => Gibbed++;
    }
    public class Hunter : StandIn { }
    public class Dog : StandIn { }
}

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceParticleEffect { internal void Stop() { } }
    internal static class SourceVehicleClips { internal static void AddVehicle(Rigidbody body) { } }
}

namespace GPhys.Types.Objects.FlyingNPCs
{
    public static class DropShip
    {
        public class Container : MonoBehaviour { }
        public class DefaultContainer : Container { }
    }
}

namespace GPhys.Types.Objects.Extensions
{
    internal static class Nothing { }
}

[DefaultExecutionOrder(10000)]
public class LateFrameProbe : MonoBehaviour
{
    public static System.Action Each;
    void LateUpdate() => Each?.Invoke();
}
