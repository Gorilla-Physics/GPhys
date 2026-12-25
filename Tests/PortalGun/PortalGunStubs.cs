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

// Stand-ins for the bits of Gorilla Tag and GPhys the portal gun leans on. The gun, its portals, carrying, the two-handed grip,
// hand posing and the weapon messages are all the real files.
using System;
using System.Collections.Generic;
using System.Linq;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEngine;
using UnityEngine.XR;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]

public class ControllerInputPoller : MonoBehaviour
{
    public static ControllerInputPoller instance;
    public bool rightControllerPrimaryButton, rightControllerSecondaryButton, leftControllerPrimaryButton, leftControllerSecondaryButton;
    public float rightTrigger, leftTrigger;
    public bool rightGrab, leftGrab;
    public static float TriggerFloat(XRNode node) => node == XRNode.LeftHand ? instance.leftTrigger : instance.rightTrigger;
    public static bool GetGrab(XRNode node) => node == XRNode.LeftHand ? instance.leftGrab : instance.rightGrab;
}

public class VRMap { public Transform rigTarget; }

public class VRRig : MonoBehaviour
{
    public Transform rightHandTransform, leftHandTransform;
    public VRMap leftHand = new(), rightHand = new();
}

public class GorillaTagger : MonoBehaviour
{
    public static GorillaTagger Instance;
    public VRRig offlineVRRig;
    public static readonly List<bool> Buzzed = new();
    public void StartVibration(bool left, float amplitude, float duration) => Buzzed.Add(left);
}

namespace GorillaLocomotion
{
    public class GTPlayer : MonoBehaviour
    {
        public static GTPlayer Instance;
        public Collider headCollider, bodyCollider;
        public float scale = 1f;
        public Vector3 Velocity;
        public Vector3 RigidbodyVelocity => Velocity;
        public void TeleportTo(Vector3 position, Quaternion rotation, bool keep) { transform.SetPositionAndRotation(position, rotation); Physics.SyncTransforms(); }
        public void SetPlayerVelocity(Vector3 velocity) { Velocity = velocity; GetComponent<Rigidbody>().linearVelocity = velocity; }
    }
}

namespace GPhys
{
    public static class Log
    {
        public static readonly List<string> Bad = new();
        public static void Info(object m) => Debug.Log(m);
        public static void Warn(object m) { Bad.Add("warn " + m); Debug.LogWarning(m); }
        public static void Error(object m) { Bad.Add("error " + m); Debug.LogError(m); }
    }

    public partial class Plugin : MonoBehaviour
    {
        public static Plugin Instance;
        public bool menuEnabled;
        public Material ErrorMaterial;
        public GameObject PortalGunPrefab => Prefabs.Get("PortalGun_P");
        internal readonly Loader Prefabs = new();
        internal class Loader { internal Func<string, GameObject> Load; internal GameObject Get(string name) => Load(name); }
    }
}

namespace GPhys.Types.Networking
{
    public class GPhysNetworkPlayer : MonoBehaviour { public VRRig ParentVRRig; }
}

namespace GPhys.PhysNetwork
{
    public class NetworkedObject : MonoBehaviour { public bool isMine = true; }

    public static class PhysNetworking
    {
        public static readonly List<(string action, string payload)> Sent = new();
        public static void SendWeaponAction(GPhysHoldable weapon, string action, string payload = null) => Sent.Add((action, payload));
        public static void SendUtilityBeam(GPhysHoldable weapon, string action, Vector3? point) { }
    }
}

namespace GPhys.Abstracts
{
    public abstract class GNPC : MonoBehaviour { }
    public class FixtureNpc : GNPC { }

    public abstract class GWeapon : MonoBehaviour
    {
        public Transform shootPoint;
        public AudioSource audioSource;
        protected float lastShotTime;
        public GPhysHoldable devHoldable;
        public abstract int GetCurrentAmmo();
        public abstract int GetMaxAmmo();
        public abstract bool IsReloading();
        public abstract void Shoot(bool leftHand);
        public abstract void StartReload();
        public abstract void DoRecoil(Transform hand);
        internal virtual bool AddMapAmmo(int rounds) => true;
    }
}

namespace GPhys.Types
{
    public enum BulletType { Pistol }

    public static class GSounds
    {
        public static readonly List<string> Played = new();
        public static Func<string, AudioClip> Load;
        public static AudioClip Get(string name)
        {
            Played.Add(name);
            var clip = Load(name);
            if (!clip) Log.Warn($"no sound called {name}");
            return clip;
        }
    }

    public static class GConsole
    {
        public sealed class ConVar
        {
            private readonly string value;
            public ConVar(string name, string value, string help = "") => this.value = value;
            public float GetFloat() => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    public class HEVSuit : MonoBehaviour { public static bool IsDesktop; }

    internal static class DesktopMouse
    {
        internal static bool Active, Attack, Attack2;
        internal static Transform View(Transform muzzle) => HEVSuit.IsDesktop && Camera.main ? Camera.main.transform : muzzle;
    }

    public static class ModdingLockedMeasures { public static bool isInModdedLobby = true; }
    internal static class VehicleHandCollisions { internal static bool Contains(Collider c) => false; }

    public static class ComponentExtensions
    {
        public static Transform FindBone(this Transform parent, string name) => parent.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        public static T AddComponent<T>(this Transform on) where T : Component => on.gameObject.AddComponent<T>();
        public static int Warps;
        private static float lastWarp = -1f;

        // same wait as the real one, or the exit throws you straight back.
        internal static void WarpThroughPortal(this GorillaLocomotion.GTPlayer player, Portal from, Portal to)
        {
            if (lastWarp >= 0f && Time.time - lastWarp < .2f || !PortalPlayerTransit.Warp(player, from, to)) return;
            lastWarp = Time.time;
            Warps++;
        }
    }
}

namespace GPhys.Types.Maps.Source { internal static class SourceEntityIO { internal static bool PhysGunLocked(Rigidbody body) => false; } }
namespace GPhys.Types.Maps.GoldSrc { public class GoldSrcActor : MonoBehaviour { public bool IsPushable; } }

namespace GPhys.Types.Objects
{
    public class Ragdoll : MonoBehaviour { }
    public class Door : MonoBehaviour { }
    public class PhysicObject : MonoBehaviour { public Rigidbody rb; public bool GibDebris; }
    internal static class PhysGun
    {
        internal static bool IsPlayerCollider(Collider c) => c && (c.GetComponentInParent<VRRig>() || c.GetComponentInParent<GorillaLocomotion.GTPlayer>());
    }
    internal static class HLVRWeaponBase { internal static Transform FindPart(Transform parent, string name) => parent.FindBone(name); }
}

// the joints the real game bends, by as much as it bends them.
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
    }

    public static float? Force;   // every finger here, for measuring

    internal void LateUpdate()
    {
        foreach (var b in bones)
            GPhys.Types.HandPoser.Bend(b.bone, b.open, b.closed, Force ?? GPhys.Types.HandPoser.Curl(b.left, b.finger, 0f));
    }
}

// late enough that whatever the gun or the grip did to the hands has already happened.
[DefaultExecutionOrder(5000)]
public sealed class LateAction : MonoBehaviour
{
    public static Action Early, Late;
    private void Update() => Early?.Invoke();
    private void LateUpdate() => Late?.Invoke();
}
