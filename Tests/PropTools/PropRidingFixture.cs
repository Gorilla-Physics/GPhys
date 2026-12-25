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

#if UNITY_EDITOR
using System;
using System.Reflection;
using GorillaLocomotion;
using GorillaTagScripts;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class PropRidingFixture
{
    internal static void Run()
    {
        var rig = GTPlayer.Instance = new GameObject("Ground contact test player").AddComponent<GTPlayer>();
        var player = rig.gameObject.AddComponent<CapsuleCollider>();
        var root = new GameObject("Test compound prop");
        var rb = root.AddComponent<Rigidbody>();
        var deck = root.AddComponent<BoxCollider>();
        var child = new GameObject("Upper deck");
        child.transform.SetParent(root.transform, false);
        var upper = child.AddComponent<BoxCollider>();
        var trigger = new GameObject("Trigger");
        trigger.transform.SetParent(root.transform, false);
        trigger.AddComponent<BoxCollider>().isTrigger = true;
        var other = new GameObject("Unrelated body");
        other.transform.SetParent(root.transform, false);
        other.AddComponent<Rigidbody>().isKinematic = true;
        other.AddComponent<BoxCollider>();

        var prop = root.AddComponent<PhysicObject>();
        ModdingLockedMeasures.isInModdedLobby = false;
        prop.StartFixture(rb);
        Require(!root.GetComponent<MovingSurface>() && Physics.GetIgnoreCollision(player, deck), "Regular rooms must keep prop walking disabled");
        ModdingLockedMeasures.isInModdedLobby = true;
        PhysicObject.RefreshPropRiding(true);
        var rootSurface = root.GetComponent<MovingSurface>();
        var childSurface = child.GetComponent<MovingSurface>();
        Require(rootSurface && childSurface && rootSurface.GetID() != childSurface.GetID() && !Physics.GetIgnoreCollision(player, upper),
            "A modded room must restore solid collision and register each collider of a compound prop");
        Require(!trigger.GetComponent<MovingSurface>() && !other.GetComponent<MovingSurface>(), "Only the prop's solid colliders are eligible");
        Require(ContactAllowed(childSurface.GetID()), "A stationary player can use the native support contact");
        PlayerPropCarry.Held = rb;
        Require(!ContactAllowed(childSurface.GetID()), "A held prop must not carry its own grabber");
        PlayerPropCarry.Held = null;
        var prefix = typeof(PhysicObject).GetNestedType("PropRigPatch", BindingFlags.NonPublic)
            .GetMethod("Prefix", BindingFlags.NonPublic | BindingFlags.Static);
        Require(!(bool)prefix.Invoke(null, new object[] { rootSurface.GetID() }) && VRRig.Detached,
            "Prop riding must not send local moving-surface IDs through the native rig");
        ModdingLockedMeasures.isInModdedLobby = false;
        PhysicObject.RefreshPropRiding(false);
        Require(!childSurface.enabled && !ContactAllowed(childSurface.GetID()) && Physics.GetIgnoreCollision(player, upper),
            "Leaving a modded room must revoke the prop support");
        ModdingLockedMeasures.isInModdedLobby = true;
        PhysicObject.RefreshPropRiding(true);
        Require(childSurface.enabled && child.GetComponents<MovingSurface>().Length == 1,
            "Re-entering a modded room must reuse its components");
        root.SetActive(false);
        rig.gameObject.SetActive(false);
        Object.Destroy(root);
        Object.Destroy(rig.gameObject);
        Debug.Log("PASS compound prop surfaces, modded-room changes, held-prop exclusion and local rig handling");
    }

    private static bool ContactAllowed(int id)
    {
        var patch = typeof(PhysicObject).GetNestedType("PropContactPatch", BindingFlags.NonPublic)
            .GetMethod("Postfix", BindingFlags.NonPublic | BindingFlags.Static);
        object[] args = { id, true };
        patch.Invoke(null, args);
        return (bool)args[1];
    }

    private static void Require(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }
}

namespace GPhys.Types.Objects
{
    public partial class PhysicObject : MonoBehaviour
    {
        public Rigidbody rb;
        internal int surfaceType;
        internal bool ImportedMapBody { get; set; }

        internal void StartFixture(Rigidbody body)
        {
            rb = body;
            initialized = true;
            RegisterProp();
        }
    }
}

namespace GPhys.Types.Maps.GoldSrc
{
    internal static class GameBindings
    {
        private static int nextId;
        internal static MovingSurface MarkMovingSurface(GameObject obj)
        {
            var surface = obj.AddComponent<MovingSurface>();
            surface.Id = ++nextId;
            return surface;
        }
    }
}

namespace GPhys.Types
{
    internal static class ModdingLockedMeasures { internal static bool isInModdedLobby; }

    internal static class PlayerPropCarry
    {
        internal static Rigidbody Held;
        internal static bool IsLocallyHeld(Rigidbody body) => body && Held == body;
        internal static bool IsActiveCollider(Collider collider) => collider && collider.enabled && collider.gameObject.activeInHierarchy;
    }
}

namespace GorillaTagScripts
{
    public sealed class MovingSurface : MonoBehaviour
    {
        internal int Id;
        public int GetID() => Id;
    }
}

namespace GorillaLocomotion
{
    public sealed class GTPlayer : MonoBehaviour
    {
        internal static GTPlayer Instance;
        internal FixtureHand LeftHand, RightHand;
        internal SphereCollider headCollider;
        internal CapsuleCollider bodyCollider;
        internal float scale = 1f;
        public bool IsTouchingMovingSurface() => true;
    }

    internal sealed class FixtureHand { internal Transform controllerTransform; }
}

internal static class VRRig
{
    internal static bool Detached;
    public static void AttachLocalPlayerToMovingSurface(int id) { }
    public static void DetachLocalPlayerFromMovingSurface() => Detached = true;
}

namespace HarmonyLib
{
    internal sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type target, string method) { }
    }
}
#endif
