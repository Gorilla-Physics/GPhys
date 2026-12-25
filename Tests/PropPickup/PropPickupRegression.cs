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
using System.IO;
using System.Runtime.CompilerServices;
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.Patches;
using HarmonyLib;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GorillaLocomotion
{
    internal sealed class GTPlayer : MonoBehaviour
    {
        public struct HandState
        {
            public Transform handFollower;
            public Vector3 lastPosition;
            public Quaternion lastRotation;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void PositionHandFollower() => handFollower.position = lastPosition;
        }

        public LayerMask locomotionEnabledLayers = ~0;
        public SphereCollider headCollider;
        public CapsuleCollider bodyCollider;
        public GameObject turnParent;
        public Rigidbody playerRigidBody;
        public bool disableMovement;
        public Vector3 lastHeadPosition;
        private Vector3 lastPosition, lastOpenHeadPosition;
        private HandState leftHand, rightHand;

        internal void TeleportTo(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            playerRigidBody.position = position;
            Physics.SyncTransforms();
            lastPosition = position;
            lastHeadPosition = lastOpenHeadPosition = headCollider.transform.position;
            leftHand.lastPosition = rightHand.lastPosition = lastHeadPosition;
        }

        internal void SetPlayerVelocity(Vector3 velocity) => playerRigidBody.linearVelocity = velocity;
        internal void ForceRigidBodySync() { }

        internal bool CanHitCollider(Vector3 origin, Vector3 end) => NonAllocRaycast(origin, end) != 0;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int NonAllocRaycast(Vector3 origin, Vector3 end)
        {
            Vector3 direction = end - origin;
            return Physics.Raycast(origin, direction.normalized, direction.magnitude, locomotionEnabledLayers) ? 1 : 0;
        }
    }
}

[InitializeOnLoad]
public static class PropPickupRegressionSetup
{
    internal const string Result = "prop-pickup-result.txt";
    private const string SessionKey = "PropPickupRegression";

    static PropPickupRegressionSetup()
    {
        if (SessionState.GetBool(SessionKey, false)) EditorApplication.update += Monitor;
    }

    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Prop pickup regression").AddComponent<PropPickupRegression>();
        EditorSceneManager.SaveScene(scene, "Assets/PropPickupRegression.unity");
        SessionState.SetBool(SessionKey, true);
        EditorApplication.update -= Monitor;
        EditorApplication.update += Monitor;
        EditorApplication.EnterPlaymode();
    }

    private static void Monitor()
    {
        if (!EditorApplication.isPlaying || !File.Exists(Result)) return;
        SessionState.SetBool(SessionKey, false);
        EditorApplication.update -= Monitor;
        EditorApplication.Exit(File.ReadAllText(Result) == "PASS" ? 0 : 1);
    }
}

public sealed class PropPickupRegression : MonoBehaviour
{
    private const float Step = .02f;
    private const float Radius = .05f;
    private readonly Harmony harmony = new("gphys.prop-pickup.tests");

    private void Start()
    {
        Application.logMessageReceived += ReportFailure;
        Physics.simulationMode = SimulationMode.Script;
        harmony.CreateClassProcessor(typeof(PhysicsHandLocomotionPatch)).Patch();
        harmony.CreateClassProcessor(typeof(CarryHandFollowerPatch)).Patch();
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        TestDesktop();
        TestHandCollision();
        TestVehicleCollision();
        TestSeatPose();
        TestGrip();
        TestWeightAndRagdoll();
        TestExternalMotion();
        TestBrushPickup();
        yield return null;
        Require(!PlayerPhysicsHand.AnyActive && GetComponentsInChildren<SphereCollider>(true).Length == 0,
            "Stopping VR left physics hand colliders behind.");
        File.WriteAllText(PropPickupRegressionSetup.Result, "PASS");
    }

    private static void TestBrushPickup()
    {
        var collider = Box("GoldSrc brush", Vector3.down * 50f, Vector3.one);
        var body = collider.gameObject.AddComponent<Rigidbody>();
        var actor = collider.gameObject.AddComponent<GPhys.Types.Maps.GoldSrc.GoldSrcActor>();
        Require(!PlayerPropCarry.TryGetTarget(collider, out _, out _), "An ordinary map brush was grabbable.");
        actor.IsPushable = true;
        Require(PlayerPropCarry.TryGetTarget(collider, out var target, out var pickedBody) && target == actor && pickedBody == body,
            "A dynamic func_pushable brush was rejected.");
        body.isKinematic = true;
        Require(!PlayerPropCarry.TryGetTarget(collider, out _, out _), "A kinematic map brush was grabbable.");
        Destroy(collider.gameObject);
        Debug.Log("PROP_PICKUP_PASS dynamic GoldSrc pushable uses the shared carry checks");
    }

    private void TestDesktop()
    {
        var view = new GameObject("View").transform;
        var desktop = new DesktopPropPickup();
        var prop = CreateProp(new Vector3(0f, 0f, 2.35f), true);
        var propCollider = prop.GetComponentInChildren<BoxCollider>();
        var wall = Box("Wall", Vector3.forward * 1.1f, Vector3.one * .2f);
        var player = Box("Own collider", Vector3.forward * .44f, Vector3.one * .12f);
        var trigger = Box("Sensor", Vector3.forward * .75f, Vector3.one * .1f);
        trigger.isTrigger = true;
        Physics.SyncTransforms();
        Require(desktop.TryGetUseHit(view, player.transform, out var hit) && hit.collider == wall &&
            !desktop.TryGrab(hit, view, Vector3.zero, new Collider[] { player }), "Desktop use picked through a solid wall.");

        wall.enabled = false;
        var door = Box("Trigger door", Vector3.forward * 1.1f, Vector3.one * .2f);
        door.isTrigger = true;
        door.gameObject.AddComponent<Door>();
        Physics.SyncTransforms();
        Require(desktop.TryGetUseHit(view, player.transform, out hit) && hit.collider == door,
            "Desktop use missed an interactable door trigger.");
        door.enabled = false;
        Physics.SyncTransforms();
        Require(desktop.TryGetUseHit(view, player.transform, out hit) && hit.collider == propCollider,
            "Desktop use failed to hit the prop's child collider.");

        var authority = prop.gameObject.AddComponent<NetworkedObject>();
        Require(!desktop.TryGrab(hit, view, Vector3.zero, Array.Empty<Collider>()), "A remote prop could be locally grabbed.");
        authority.isMine = true;
        prop.rb.isKinematic = true;
        Require(!desktop.TryGrab(hit, view, Vector3.zero, Array.Empty<Collider>()), "A kinematic prop could be carried.");
        prop.rb.isKinematic = false;
        Require(desktop.TryGrab(hit, view, Vector3.zero, new Collider[] { player }) && prop.rb.useGravity &&
            Physics.GetIgnoreCollision(propCollider, player), "Desktop use did not acquire the prop and ignore the player collider.");
        for (int i = 0; i < 70; i++)
        {
            desktop.Follow(view, view.position, false);
            Physics.Simulate(Step);
        }
        Require(prop.rb.position.z is > 1.62f and < 1.86f, "The prop did not settle at desktop carry distance.");
        for (int i = 1; i <= 45; i++)
        {
            view.position = Vector3.right * (.015f * i);
            desktop.Follow(view, view.position, false);
            Physics.Simulate(Step);
        }
        Require(desktop.IsHolding && Mathf.Abs(prop.rb.position.x) < .03f && desktop.SupportedForce > 0f,
            "Walking in a regular room transported the prop or prevented stationary weight handling.");
        for (int i = 1; i <= 45; i++)
        {
            view.position = Vector3.right * (.675f + .015f * i);
            desktop.Follow(view, view.position, true);
            Physics.Simulate(Step);
        }
        Require(desktop.IsHolding && prop.rb.position.x > 1.24f, "The desktop prop did not move with the player in a modded room.");
        view.position += Vector3.right * 3f;
        desktop.Follow(view, view.position, false);
        Require(!desktop.IsHolding && prop.rb.useGravity && !Physics.GetIgnoreCollision(propCollider, player),
            "Leaving reach did not drop the desktop prop and restore collisions.");
        view.position = new Vector3(prop.rb.position.x, prop.rb.position.y, 0f);
        Require(desktop.TryGetUseHit(view, player.transform, out hit) && hit.collider == propCollider &&
            desktop.TryGrab(hit, view, view.position, new Collider[] { player }), "Desktop could not grab a dropped prop again.");
        authority.isMine = false;
        desktop.Follow(view, view.position, true);
        Require(!desktop.IsHolding && desktop.SupportedForce == 0f, "Losing authority did not release an already held prop.");
        desktop.Release();
        Require(!desktop.IsHolding && prop.rb.useGravity && !Physics.GetIgnoreCollision(propCollider, player),
            "Desktop drop did not restore collisions.");
        Debug.Log("PROP_PICKUP_PASS desktop reach, occlusion, triggers, authority, modded walking and drop");
    }

    private void TestHandCollision()
    {
        Vector3 origin = new(8f, 0f, 0f);
        var player = new GameObject("Locomotion fixture").AddComponent<GorillaLocomotion.GTPlayer>();
        var hand = new PlayerPhysicsHand(transform, "Push hand", 1, Array.Empty<Collider>());
        hand.Step(new Pose(origin, Quaternion.identity), Radius, origin, true, false, false);
        Physics.SyncTransforms();
        var collider = transform.Find("Push hand").GetComponent<SphereCollider>();
        Require(collider.attachedRigidbody.isKinematic && collider.gameObject.layer == PlayerPhysicsHand.Layer &&
            Mathf.Abs(collider.radius - .06f) < .0001f, "The hand did not create a larger solid physics sphere.");
        Vector3 start = origin - Vector3.forward, end = origin + Vector3.forward;
        Require(Physics.Raycast(start, Vector3.forward, 2f, PlayerPhysicsHand.LayerBit) &&
            !player.CanHitCollider(start, end) && player.locomotionEnabledLayers.value == ~0,
            "The locomotion query could hit the physics hand or changed the player's configured layers.");

        var prop = CreateProp(origin + Vector3.right * .26f, false);
        Physics.SyncTransforms();
        for (int i = 1; i <= 23; i++)
        {
            hand.Step(new Pose(origin + Vector3.right * (.015f * i), Quaternion.identity), Radius, origin, true, false, false);
            Physics.Simulate(Step);
        }
        Require(prop.rb.position.x > origin.x + .32f, $"Ungrabbed hand did not push the prop. Position {prop.rb.position}");
        hand.Dispose();
        Debug.Log("PROP_PICKUP_PASS kinematic hand pushes dynamic props and stays outside locomotion casts");
    }

    private void TestGrip()
    {
        Vector3 origin = new(16f, 0f, 0f);
        var left = new PlayerPhysicsHand(transform, "Left", 1, Array.Empty<Collider>());
        var right = new PlayerPhysicsHand(transform, "Right", 1, Array.Empty<Collider>());
        left.PairWith(right);
        right.PairWith(left);
        var prop = CreateProp(origin + Vector3.right * .17f, true);
        Physics.SyncTransforms();
        var pose = new Pose(origin, Quaternion.identity);
        left.Step(pose, Radius, origin, true, true, true);
        left.Step(pose, Radius, origin, true, true, false);
        Require(!left.IsHolding, "A holdable or a grip started with occupied hands acquired a prop.");
        left.Step(pose, Radius, origin, true, false, false);
        left.Step(pose, Radius, origin, true, true, false);
        right.Step(pose, Radius, origin, true, true, false);
        Require(left.IsHolding && !right.IsHolding && prop.rb.useGravity, "An empty hand did not acquire the prop exclusively.");
        var rightCollider = transform.Find("Right").GetComponent<SphereCollider>();
        var propCollider = prop.GetComponentInChildren<BoxCollider>();
        Require(Physics.GetIgnoreCollision(rightCollider, propCollider), "The player's free hand could push their held prop.");
        for (int i = 0; i < 40; i++)
        {
            pose.position = origin + Vector3.up * Mathf.Min(.3f, i * .018f);
            left.Step(pose, Radius, origin, true, true, false);
            Physics.Simulate(Step);
        }
        Require(prop.rb.position.y > .23f, "The prop did not follow the gripping hand.");
        left.Step(pose, Radius, origin, true, true, true);
        Require(!left.IsHolding && !right.IsHolding && !Physics.GetIgnoreCollision(rightCollider, propCollider),
            "Equipping a weapon did not release the prop and restore free-hand collisions.");

        var other = CreateProp(origin + Vector3.right * .81f, true);
        var nearby = new Pose(origin + Vector3.right * .64f, Quaternion.identity);
        Physics.SyncTransforms();
        right.Step(nearby, Radius, origin, true, false, false);
        right.Step(nearby, Radius, origin, true, true, false);
        Require(right.IsHolding && other.rb.useGravity, "The right hand could not acquire a new prop.");
        right.Step(nearby, Radius, origin, true, false, false);
        Require(!right.IsHolding, "Opening the grip did not drop the right-hand prop.");
        left.Dispose();
        right.Dispose();
        Debug.Log("PROP_PICKUP_PASS both grips, equipment gating, exclusive carry and release");
    }

    private void TestVehicleCollision()
    {
        Vector3 origin = new(95f, 0f, 0f);
        var hand = new PlayerPhysicsHand(transform, "Vehicle test hand", 1, Array.Empty<Collider>());
        hand.Step(new Pose(origin, Quaternion.identity), Radius, origin, true, false, false);
        var sphere = transform.Find("Vehicle test hand").GetComponent<SphereCollider>();
        var vehicle = CreateProp(origin + Vector3.right * .22f, false);
        var shell = vehicle.GetComponentInChildren<BoxCollider>();
        var group = new VehicleHandCollisions();
        var palm = new GameObject("Vehicle interactor");
        palm.transform.position = origin + Vector3.up * 2f;
        palm.SetActive(false);
        var interactor = palm.AddComponent<HandPhysicsInteractor>();
        interactor.LeftHandCollider = palm.AddComponent<SphereCollider>();
        interactor.LeftFingerColliders = new[] { palm.AddComponent<CapsuleCollider>() };
        palm.SetActive(true);
        group.Refresh(vehicle.transform);
        Physics.SyncTransforms();
        Require(Physics.GetIgnoreCollision(sphere, shell) && Physics.GetIgnoreCollision(interactor.LeftHandCollider, shell) &&
            Physics.GetIgnoreCollision(interactor.LeftFingerColliders[0], shell),
            "Vehicle collision was ignored only by some of the hand colliders.");

        for (int i = 1; i <= 26; ++i)
        {
            hand.Step(new Pose(origin + Vector3.right * (.015f * i), Quaternion.identity), Radius, origin, true, true, false);
            Physics.Simulate(Step);
        }
        Require(!hand.IsHolding && !PlayerPropCarry.TryGetTarget(shell, out _, out _) &&
            Mathf.Abs(vehicle.rb.position.x - origin.x - .22f) < .002f,
            "Hand collision or grip applied force to a registered vehicle.");
        var later = new PlayerPhysicsHand(transform, "Late hand", 1, Array.Empty<Collider>());
        later.Step(new Pose(origin, Quaternion.identity), Radius, origin, true, false, false);
        var lateSphere = transform.Find("Late hand").GetComponent<SphereCollider>();
        Require(Physics.GetIgnoreCollision(lateSphere, shell), "A hand created after the vehicle collided with it.");
        group.Clear();
        Require(!Physics.GetIgnoreCollision(sphere, shell) && PlayerPropCarry.TryGetTarget(shell, out _, out _),
            "Removing a vehicle registration did not restore normal prop physics.");
        later.Dispose();
        hand.Dispose();
        palm.SetActive(false);
        vehicle.gameObject.SetActive(false);
        Destroy(palm);
        Destroy(vehicle.gameObject);
        Debug.Log("PROP_PICKUP_PASS palms, fingers and prop hands ignore vehicles in either spawn order");
    }

    private static void TestSeatPose()
    {
        var player = new GameObject("Offset VR rig").AddComponent<GorillaLocomotion.GTPlayer>();
        player.playerRigidBody = player.gameObject.AddComponent<Rigidbody>();
        player.turnParent = new GameObject("Tracking space");
        player.turnParent.transform.SetParent(player.transform, false);
        var head = new GameObject("Tracked head");
        head.transform.SetParent(player.turnParent.transform, false);
        head.transform.localPosition = new Vector3(.35f, 5f, -.2f);
        player.headCollider = head.AddComponent<SphereCollider>();
        player.headCollider.radius = .12f;
        var body = new GameObject("Tracked body");
        body.transform.SetParent(head.transform, false);
        body.transform.localPosition = Vector3.down * .45f;
        player.bodyCollider = body.AddComponent<CapsuleCollider>();
        player.bodyCollider.height = .9f;
        player.bodyCollider.radius = .16f;
        Physics.SyncTransforms();

        var seat = new Pose(new Vector3(60f, .2f, 0f), Quaternion.Euler(0f, 90f, 0f));
        var eye = VehicleSeatPose.BuildEye(seat.position + Vector3.up * .78f, .3f,
            head.transform.position.y - player.bodyCollider.bounds.min.y, 1f);
        var rider = new VehicleRider();
        Require(rider.Mount(player, seat, eye, 0f) && Vector3.Distance(head.transform.position, eye) < .001f &&
            player.bodyCollider.bounds.min.y >= .35f && player.lastHeadPosition == head.transform.position,
            "Seat entry failed to align the tracked head or placed the body inside the floor.");
        head.transform.localPosition += Vector3.forward * .18f + Vector3.down * .12f;
        var previousHead = head.transform.position;
        var next = new Pose(seat.position + Vector3.forward * 3f, Quaternion.Euler(0f, 135f, 0f));
        rider.Follow(next, 0f);
        Require(Vector3.Distance(head.transform.position, VehicleSeatPose.TransferPoint(previousHead, seat, next)) < .001f &&
            Vector3.Distance(player.lastHeadPosition, VehicleSeatPose.TransferPoint(eye, seat, next)) < .001f,
            "A turning seat erased room-scale head movement or left locomotion history at the old seat.");
        rider.Dismount(player.transform.position + Vector3.right * 2f);
        Require(!rider.Active && !player.disableMovement && player.playerRigidBody.useGravity && !player.bodyCollider.isTrigger &&
            player.turnParent.transform.rotation == Quaternion.identity && player.lastHeadPosition == head.transform.position,
            "Dismount failed to restore locomotion, collision, gravity, or heading.");
        Destroy(player.gameObject);
        Debug.Log("PROP_PICKUP_PASS VR seat entry, turn, head tracking and safe locomotion restore");
    }

    private void TestWeightAndRagdoll()
    {
        Vector3 origin = new(25f, 0f, 0f);
        var light = CreateProp(origin + Vector3.right * .17f, true);
        var heavy = CreateProp(origin + Vector3.right * 2.17f, true);
        heavy.rb.mass = 20f;
        var follower = new GameObject("Native hand follower").transform;
        var lightHand = new PlayerPhysicsHand(transform, "Light carry", 1, Array.Empty<Collider>());
        var heavyHand = new PlayerPhysicsHand(transform, "Heavy carry", 1, Array.Empty<Collider>(), follower);
        Physics.SyncTransforms();
        var lightPose = new Pose(origin, Quaternion.identity);
        var heavyPose = new Pose(origin + Vector3.right * 2f, Quaternion.identity);
        for (int i = 0; i < 60; i++)
        {
            lightHand.Step(lightPose, Radius, origin, false, true, false);
            heavyHand.Step(heavyPose, Radius, origin, false, true, false);
            Physics.Simulate(Step);
        }
        Require(lightHand.IsHolding && heavyHand.IsHolding && light.rb.useGravity && heavy.rb.useGravity &&
            heavy.rb.position.y < light.rb.position.y - .07f &&
            heavyHand.SupportedForce > lightHand.SupportedForce * 8f, "Prop mass did not affect sag and supported weight.");

        var nativeHand = new GorillaLocomotion.GTPlayer.HandState { handFollower = follower, lastPosition = heavyPose.position };
        nativeHand.PositionHandFollower();
        Require(follower.position.y < -.06f && nativeHand.lastPosition == heavyPose.position,
            "The heavy prop did not influence the native follower independently of its locomotion pose.");
        var player = new GameObject("Weighted player").AddComponent<Rigidbody>();
        player.mass = 10f;
        player.useGravity = false;
        PlayerCarryLoad.Apply(player, lightHand.SupportedForce + heavyHand.SupportedForce, Vector3.zero);
        Physics.Simulate(Step);
        float maxFallSpeed = Physics.gravity.magnitude * .15f * Step;
        Require(player.linearVelocity.y < -maxFallSpeed * .9f && player.linearVelocity.y >= -maxFallSpeed - .0001f,
            "Carrying weight did not apply a capped load to the main Rigidbody.");
        heavyHand.Step(heavyPose, Radius, origin, false, false, false);
        nativeHand.PositionHandFollower();
        Require(follower.position == heavyPose.position && heavyHand.SupportedForce == 0f,
            "Opening grip left stale hand lag or Rigidbody load.");
        lightHand.Dispose();
        heavyHand.Dispose();

        var ragdoll = new GameObject("Fixture ragdoll").AddComponent<Ragdoll>();
        var torso = Box("Torso", origin + Vector3.right * 5.52f, Vector3.one * .24f);
        var limb = Box("Limb", origin + Vector3.right * 5.17f, Vector3.one * .24f);
        torso.transform.SetParent(ragdoll.transform, true);
        limb.transform.SetParent(ragdoll.transform, true);
        var torsoBody = torso.gameObject.AddComponent<Rigidbody>();
        torsoBody.mass = 6f;
        var limbBody = limb.gameObject.AddComponent<Rigidbody>();
        limbBody.mass = 2f;
        limbBody.solverIterations = 16;
        var joint = limb.gameObject.AddComponent<FixedJoint>();
        joint.connectedBody = torsoBody;
        var ragdollHand = new PlayerPhysicsHand(transform, "Ragdoll carry", 1, Array.Empty<Collider>());
        var ragdollPose = new Pose(origin + Vector3.right * 5f, Quaternion.identity);
        Physics.SyncTransforms();
        for (int i = 0; i < 55; i++)
        {
            ragdollPose.position.y = Mathf.Min(.3f, .015f * i);
            ragdollHand.Step(ragdollPose, Radius, origin, false, true, false);
            Physics.Simulate(Step);
        }
        Require(ragdollHand.IsHolding && limbBody.position.y > .1f && ragdollHand.SupportedForce > 60f &&
            joint.connectedBody == torsoBody && torsoBody.useGravity && limbBody.useGravity,
            $"Gripping a ragdoll limb did not support the jointed body. Limb {limbBody.position}, torso {torsoBody.position}, load {ragdollHand.SupportedForce}.");
        float startTorsoZ = torsoBody.position.z;
        for (int i = 1; i <= 80; i++)
        {
            ragdollPose.position.z = Mathf.Min(.5f, .014f * i);
            ragdollHand.Step(ragdollPose, Radius, origin, false, true, false);
            Physics.Simulate(Step);
        }
        Require(ragdollHand.IsHolding && torsoBody.position.z > startTorsoZ + .25f,
            "Moving the grasped ragdoll limb did not drag the torso along with it.");
        ragdollHand.Dispose();
        Debug.Log("PROP_PICKUP_PASS mass-dependent prop and ragdoll physics, native hand lag and capped player load");
    }

    private void TestExternalMotion()
    {
        Vector3 origin = new(40f, 0f, 0f);
        var prop = CreateProp(origin + Vector3.right * .17f, false);
        var player = new GameObject("Moving player").AddComponent<Rigidbody>();
        player.useGravity = false;
        var hand = new PlayerPhysicsHand(transform, "Walking carry", 1, Array.Empty<Collider>());
        var pose = new Pose(origin, Quaternion.identity);
        Physics.SyncTransforms();
        for (int i = 0; i < 30; i++)
        {
            Vector3 playerPosition = origin + Vector3.forward * (.012f * i);
            pose.position = playerPosition;
            hand.Step(pose, Radius, playerPosition, false, true, false);
            Require(hand.ExternalMotion == Vector3.zero, "A regular room allowed external motion feedback.");
            Physics.Simulate(Step);
        }
        Require(hand.IsHolding && Mathf.Abs(prop.rb.position.z) < .03f,
            "Walking with a VR grip transported a prop outside modded rooms.");
        prop.rb.AddForce(Vector3.right * 4f, ForceMode.VelocityChange);
        Physics.Simulate(Step);
        hand.Step(pose, Radius, pose.position, false, true, false);
        Require(hand.ExternalMotion == Vector3.zero, "A regular room transmitted an external prop impulse to the player.");
        Physics.Simulate(Step);

        for (int i = 0; i < 40; i++)
        {
            pose.position += Vector3.forward * .012f;
            hand.Step(pose, Radius, pose.position, true, true, false);
            Require(hand.ExternalMotion == Vector3.zero, "The player's own carry drive was treated as an external push.");
            Physics.Simulate(Step);
        }
        Require(hand.IsHolding && prop.rb.position.z > .78f, "The VR grip did not carry a prop while walking in a modded room.");
        prop.rb.AddForce(Vector3.right * 4f, ForceMode.VelocityChange);
        Physics.Simulate(Step);
        hand.Step(pose, Radius, pose.position, true, true, false);
        PlayerCarryLoad.Apply(player, hand.SupportedForce, hand.ExternalMotion);
        Physics.Simulate(Step);
        Require(hand.ExternalMotion.x > 0f && player.position.x > 0f &&
            player.linearVelocity.x is > 0f and <= .181f, "A modded-room external prop impulse did not move the player within the cap.");
        prop.rb.linearVelocity += Vector3.up * 3f;
        hand.Step(pose, Radius, pose.position, true, true, false);
        PlayerCarryLoad.Apply(player, hand.SupportedForce, hand.ExternalMotion);
        Physics.Simulate(Step);
        Require(hand.ExternalMotion.y > 0f && player.linearVelocity.y is > 0f and <= .181f,
            "An external upward velocity change did not move the player within the cap.");
        hand.Dispose();
        Debug.Log("PROP_PICKUP_PASS room-gated VR walking and external pushes move the player without self-pull");
    }

    private static PhysicObject CreateProp(Vector3 position, bool gravity)
    {
        var prop = new GameObject("Fixture prop", typeof(Rigidbody), typeof(PhysicObject)).GetComponent<PhysicObject>();
        prop.transform.position = position;
        prop.rb = prop.GetComponent<Rigidbody>();
        prop.rb.useGravity = gravity;
        var child = Box("Prop collider", position, Vector3.one * .24f);
        child.transform.SetParent(prop.transform, true);
        return prop;
    }

    private static BoxCollider Box(string name, Vector3 position, Vector3 size)
    {
        var collider = new GameObject(name).AddComponent<BoxCollider>();
        collider.transform.position = position;
        collider.size = size;
        return collider;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void ReportFailure(string message, string trace, LogType type)
    {
        if (type is LogType.Exception or LogType.Assert)
            File.WriteAllText(PropPickupRegressionSetup.Result, $"FAIL {message}\n{trace}");
    }

    private void OnDestroy()
    {
        Application.logMessageReceived -= ReportFailure;
        harmony.UnpatchSelf();
    }
}
