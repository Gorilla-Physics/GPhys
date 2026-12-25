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
using UnityEngine;
using UnityEngine.XR;

public class VRRig : MonoBehaviour { public bool isLocal; public GameObject headMesh; }

namespace GorillaLocomotion
{
    public sealed class GTPlayer : MonoBehaviour
    {
        public static GTPlayer Instance;
        public struct HandState
        {
            public Transform controllerTransform;
            public Vector3 lastPosition;
            public Quaternion lastRotation;
        }
        internal HandState leftHand, rightHand;
        internal Vector3 lastPosition, lastOpenHeadPosition;
        public Vector3 lastHeadPosition;
        public HandState LeftHand => leftHand;
        public HandState RightHand => rightHand;
        public Rigidbody playerRigidBody;
        public Collider bodyCollider, headCollider;
        public Transform turnParent;
        public Camera mainCamera;
        public bool disableMovement, inOverlay;
        public void BindHands(Transform left, Transform right)
        {
            leftHand.controllerTransform = left;
            rightHand.controllerTransform = right;
        }
        public void TeleportTo(Vector3 origin, Quaternion rotation)
        {
            transform.SetPositionAndRotation(origin, rotation);
            playerRigidBody.position = origin;
        }
        public void SetPlayerVelocity(Vector3 velocity) { }
        public void ForceRigidBodySync() { }
    }
}

namespace HarmonyLib
{
    public static class AccessTools
    {
        public delegate ref TField FieldRef<T, TField>(T instance);

        public static FieldRef<T, TField> FieldRefAccess<T, TField>(string name) => name switch
        {
            "lastPosition" => (FieldRef<T, TField>)(object)(FieldRef<GorillaLocomotion.GTPlayer, Vector3>)LastPosition,
            "lastOpenHeadPosition" => (FieldRef<T, TField>)(object)(FieldRef<GorillaLocomotion.GTPlayer, Vector3>)LastOpenHead,
            "leftHand" => (FieldRef<T, TField>)(object)(FieldRef<GorillaLocomotion.GTPlayer, GorillaLocomotion.GTPlayer.HandState>)LeftHand,
            "rightHand" => (FieldRef<T, TField>)(object)(FieldRef<GorillaLocomotion.GTPlayer, GorillaLocomotion.GTPlayer.HandState>)RightHand,
            _ => throw new ArgumentOutOfRangeException(nameof(name))
        };

        private static ref Vector3 LastPosition(GorillaLocomotion.GTPlayer player) => ref player.lastPosition;
        private static ref Vector3 LastOpenHead(GorillaLocomotion.GTPlayer player) => ref player.lastOpenHeadPosition;
        private static ref GorillaLocomotion.GTPlayer.HandState LeftHand(GorillaLocomotion.GTPlayer player) => ref player.leftHand;
        private static ref GorillaLocomotion.GTPlayer.HandState RightHand(GorillaLocomotion.GTPlayer player) => ref player.rightHand;
    }
}

public static class ControllerInputPoller
{
    public static Vector2 Move, AirMove;
    public static float Trigger, LeftTrigger;
    public static bool RightPrimary;
    public static Vector2 Primary2DAxis(XRNode node) => node == XRNode.LeftHand ? Move : AirMove;
    public static float TriggerFloat(XRNode node) => node == XRNode.LeftHand ? LeftTrigger : Trigger;
    public static bool PrimaryButtonPress(XRNode node) => node == XRNode.RightHand && RightPrimary;
    public static bool SecondaryButtonPress(XRNode node) => false;
}

namespace GPhys
{
    public sealed class Plugin
    {
        public static readonly Plugin Instance = new Plugin();
        public bool menuEnabled;
        public static bool LeftStick, RightStick;
        public static bool GetJoystickDown_NTS(bool left) => left ? LeftStick : RightStick;
    }
}

namespace GPhys.PhysNetwork
{
    public sealed class NetworkedObject : MonoBehaviour { public bool isMine; }
    internal static class PhysNetworking
    {
        internal static bool CanPublishPossession => false;
        internal static void PublishPossession(GPhys.Abstracts.GNPC npc, GPhys.Types.NpcPossessionRig rig, Animator animator, bool arms, bool announce) { }
        internal static void EndPossession(GPhys.Abstracts.GNPC npc) { }
        internal static VRRig FindPossessionPlayer(Vector3 origin, Vector3 direction, float distance, float radius) => null;
        internal static bool DamageFromPossession(GPhys.Abstracts.GNPC npc, VRRig rig, float damage, GPhys.Types.GTHealth.DamageType type) => false;
    }
}

namespace GPhys.Types.Objects
{
    public sealed class GPhysHoldable : MonoBehaviour { }
    public sealed class GunShip : GPhys.Abstracts.GNPC { }
}

namespace GPhys.Types
{
    public static class GPhysGorTag { public static bool isInVehicle; }
    public sealed class HEVSuit : MonoBehaviour
    {
        public static bool IsDesktop;
        public static HEVSuit Instance;
        public Objects.GPhysHoldable currentHoldable;
        public void NoHoldable() => currentHoldable = null;
        public void SetHoldable(Objects.GPhysHoldable holdable) => currentHoldable = holdable;
    }
    public sealed class GTHealth : MonoBehaviour
    {
        public enum DamageType { Slash }
        public static GTHealth Instance;
        public float currentHealth = 100;
    }
    public sealed class VRGUI : MonoBehaviour
    {
        public static VRGUI Instance;
        public float Health;
        public void UpdateHealth(float health) => Health = health;
    }
    public static class GlobalEffects
    {
        public sealed class ScreenEffects : MonoBehaviour
        {
            public static ScreenEffects Instance;
            public GameObject Skin;
            public Action HidePlayerForPossession()
            {
                Skin.SetActive(false);
            return () => { if (Skin) Skin.SetActive(true); };
            }
        }
    }
}

namespace GPhys.Abstracts
{
    public class GNPC : MonoBehaviour
    {
        public bool IsDead { get; private set; }
        public bool IsDangerous => true;
        public float CurrentHealth = 85, maxHealth = 100;
        public Vector3 currentTargetLookAt;
        public float Height = 1.2f;
        public float PossessedCameraDistance, PossessedAttackInterval = .4f;
        public bool PossessedMoveExternally;
        internal bool TestControls;
        internal int Jumps, Reloads, PrimaryAttacks, SecondaryAttacks;
        internal bool TryPossessedJump(Vector3 direction) { if (TestControls) Jumps++; return TestControls; }
        internal bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint) => false;
        public int MeleeHits;
        public Action<GNPC> OnDeath;
        public Vector3 EyePosition() => transform.position + Vector3.up * Height;
        public Vector3 GetHullMins() => Vector3.one * -.5f;
        public Vector3 GetHullMaxs() => Vector3.one * .5f;
        internal void PossessedInput(GPhys.Types.PossessionKeys keys) { }
        internal void AdjustPossessedView(ref Vector3 origin, ref Quaternion turn) { }
        internal bool PossessedFlies => false;
        internal bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (!TestControls) return false;
            if (reload) Reloads++;
            else PrimaryAttacks++;
            return true;
        }
        internal bool UsePossessedSecondary(Vector3 aim) { if (TestControls) SecondaryAttacks++; return TestControls; }
        internal void HitWithPossessedMelee(GNPC target, Vector3 point, Vector3 direction) => target.MeleeHits++;
        internal UnityEngine.AI.NavMeshAgent TestProxy;
        internal UnityEngine.AI.NavMeshAgent PossessedAgent => TestProxy ? TestProxy : GetComponent<UnityEngine.AI.NavMeshAgent>();
        internal bool UsesNativePossessedGait => false;
        internal bool PossessedMovementLocked => false;
        internal float PossessedGroundSpeed(float speed, bool sprint) => speed * (sprint ? 1.65f : 1f);
        internal void UpdatePossessedMotion(Vector3 localVelocity) { }
        internal bool PossessedCanMelee => IsDangerous;
        internal Vector3? PossessedEyePosition => null;
        internal void OnPossessed() { }
        internal void OnPossessionEnded() { }
        internal bool TryPossessedStep(Vector3 step, out Vector3 moved) { moved = default; return false; }
        internal bool DrivePossessedGround(Vector3 input, bool sprint, bool jump) => false;
        public void Kill()
        {
            IsDead = true;
            OnDeath?.Invoke(this);
        }
    }
}

namespace GPhys.Types.GameModes
{
    internal sealed class BeTheMonster
    {
        internal static BeTheMonster Active => null;
        internal bool AllowsPossession(GPhys.Abstracts.GNPC npc) => true;
        internal void PossessionEnded(GPhys.Abstracts.GNPC npc) { }
    }
}
