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

using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Objects;
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace GPhys.Types
{
    // same numbers as gmod's IN_ ones, lua scripts see these.
    [Flags]
    internal enum PossessionKeys
    {
        None = 0, Attack = 1, Jump = 2, Duck = 4, Forward = 8, Back = 16, Left = 512, Right = 1024,
        Attack2 = 2048, Reload = 8192, Speed = 131072
    }

    [DefaultExecutionOrder(30000)]
    internal sealed class NpcPossession : MonoBehaviour
    {
        internal static NpcPossession Active { get; private set; }
        private readonly VehicleRider rider = new VehicleRider();
        private readonly RaycastHit[] hits = new RaycastHit[48];
        private readonly HandMotion left = new HandMotion(), right = new HandMotion();
        private GNPC actor;
        private GTPlayer player;
        private Camera view;
        private Animator animator;
        private NavMeshAgent agent;
        private Rigidbody body;
        private NpcPossessionRig rig;
        private Action restoreVisibility;
        private GPhysHoldable held;
        private bool vr, thirdPerson, inputBlocked, jump, reload, sprint, jumpHeld, reloadHeld, secondaryHeld, closePressed, attackReady;
        private Collider[] playerColliders;
        private bool[] playerColliderEnabled;
        private bool playerDetectCollisions, savedAgentPosition, proxyAgent;
        private bool flying, anchored, canMelee, savedAgentRotation, savedAgentStopped, changedAgentStopped, savedRootMotion, savedGravity;
        private AnimatorCullingMode savedCulling;
        private Vector3 oldOrigin, oldCameraPosition, oldViewOrigin, moveInput, oldLook, eye, stableEye, velocity;
        private Quaternion oldRotation, oldTurn, oldCameraRotation, look;
        private float oldNear, yaw, pitch, speed, savedAgentSpeed, radius, currentHealth = float.NaN, nextAttack;
        private CursorLockMode oldCursor;
        private bool oldCursorVisible;
        private int locomotionState;


        private float nextNetworkPose, nextNetworkAnnouncement;
        internal GNPC ControlledActor => actor;
        internal Vector3 Eye => eye;
        internal Vector3 MoveInput => inputBlocked ? Vector3.zero : new Vector3(moveInput.x, flying ? moveInput.y : 0f, moveInput.z);
        internal bool ThirdPerson { get => thirdPerson; set => thirdPerson = value; }
        // whatever was already held when you climbed in doesnt count until you let go of it.
        private PossessionKeys ignoredKeys = (PossessionKeys)~0;

        private PossessionKeys ReadKeys(bool attack, bool secondary, bool jumping, bool reloading)
        {
            var down = PossessionKeys.None;
            void Add(bool held, PossessionKeys key) { if (held) down |= key; }
            Add(attack, PossessionKeys.Attack);
            Add(secondary, PossessionKeys.Attack2);
            Add(jumping, PossessionKeys.Jump);
            Add(reloading, PossessionKeys.Reload);
            Add(sprint, PossessionKeys.Speed);
            Add(vr ? ControllerInputPoller.Primary2DAxis(XRNode.RightHand).y < -.5f : Keyboard.current?.leftCtrlKey.isPressed == true, PossessionKeys.Duck);
            Add(moveInput.z > .5f, PossessionKeys.Forward);
            Add(moveInput.z < -.5f, PossessionKeys.Back);
            Add(moveInput.x < -.5f, PossessionKeys.Left);
            Add(moveInput.x > .5f, PossessionKeys.Right);
            ignoredKeys &= down;
            return down & ~ignoredKeys;
        }

        private void PublishPose(bool arms)
        {
            if (!PhysNetworking.CanPublishPossession || Time.unscaledTime < nextNetworkPose) return;
            nextNetworkPose = Time.unscaledTime + .05f;
            bool announce = Time.unscaledTime >= nextNetworkAnnouncement;
            if (announce) nextNetworkAnnouncement = Time.unscaledTime + 2f;
            PhysNetworking.PublishPossession(actor, rig, animator, arms, announce);
        }

        internal static bool Controls(GNPC npc) => Active && Active.actor == npc;

        internal Vector3 AimPoint(Vector3 direction, float distance)
        {
            bool obstructed = Sweep(eye, direction, distance, .035f, out var hit);
            var rig = PhysNetworking.FindPossessionPlayer(eye, direction, obstructed ? hit.distance : distance, .08f);
            return rig ? rig.headMesh.transform.position : obstructed ? hit.point : eye + direction * distance;
        }

        internal Transform AimVictim(Vector3 direction, float distance)
        {
            bool found = Sweep(eye, direction, distance, .12f, out var hit);
            if (found && hit.collider.GetComponentInParent<GNPC>() is { } npc) return npc.transform;
            var rig = found ? hit.collider.GetComponentInParent<VRRig>() : null;
            if (!rig) rig = PhysNetworking.FindPossessionPlayer(eye, direction, found ? hit.distance : distance, .15f);
            return rig && !rig.isLocal && rig.headMesh ? rig.headMesh.transform : null;
        }

        internal GNPC AimTarget(Vector3 direction, float distance) =>
            Sweep(eye, direction, distance, .12f, out var hit) ? hit.collider.GetComponentInParent<GNPC>() : null;

        internal static bool TryGetHealth(out float health, out float maximum)
        {
            health = 0f;
            maximum = 100f;
            if (!Active || !Active.actor) return false;
            health = Active.actor.CurrentHealth;
            maximum = Active.actor.maxHealth;
            return true;
        }

        internal static bool TryBegin(GNPC npc)
        {
            if (!npc || npc.IsDead || !npc.isActiveAndEnabled || GPhysGorTag.isInVehicle || !GTPlayer.Instance) return false;
            var camera = GTPlayer.Instance.mainCamera ? GTPlayer.Instance.mainCamera : Camera.main;
            if (!camera) return false;
            if (Controls(npc)) return true;
            if (GPhys.Types.GameModes.BeTheMonster.Active is { } mode && !mode.AllowsPossession(npc)) return false;
            var network = npc.GetComponentInParent<NetworkedObject>();
            if (network && !network.isMine) return false;
            if (Active) Active.Release();
            var possession = npc.gameObject.AddComponent<NpcPossession>();
            if (possession.Begin(npc, camera))
            {
                PhysNetworking.SetObjectOwnership(npc.gameObject, true);
                return true;
            }
            Destroy(possession);
            return false;
        }

        private bool Begin(GNPC npc, Camera camera)
        {
            actor = npc;
            player = GTPlayer.Instance;
            view = camera;
            vr = !HEVSuit.IsDesktop;
            oldOrigin = player.transform.position;
            oldRotation = player.transform.rotation;
            oldTurn = player.turnParent ? player.turnParent.transform.rotation : Quaternion.identity;
            oldCameraPosition = view.transform.localPosition;
            oldCameraRotation = view.transform.localRotation;
            oldNear = view.nearClipPlane;
            oldViewOrigin = view.transform.position;
            oldCursor = Cursor.lockState;
            oldCursorVisible = Cursor.visible;
            if (!rider.Mount(player, new Pose(oldViewOrigin, oldTurn), oldViewOrigin, 0f, view.transform)) return false;

            Active = this;
            playerDetectCollisions = player.playerRigidBody.detectCollisions;
            player.playerRigidBody.detectCollisions = false;
            playerColliders = player.GetComponentsInChildren<Collider>(true)
                .Concat(new Collider[] { player.headCollider, player.bodyCollider }).Where(collider => collider).Distinct().ToArray();
            playerColliderEnabled = new bool[playerColliders.Length];
            for (int i = 0; i < playerColliders.Length; i++)
            {
                playerColliderEnabled[i] = playerColliders[i].enabled;
                playerColliders[i].enabled = false;
            }
            actor.OnDeath += OnActorDeath;
            oldLook = actor.currentTargetLookAt;
            actor.currentTargetLookAt = Vector3.zero;
            animator = actor.GetComponentInChildren<Animator>(true);
            agent = actor.PossessedAgent;
            proxyAgent = agent && agent.transform != actor.transform;
            body = actor.GetComponent<Rigidbody>();
            rig = new NpcPossessionRig(actor.transform, animator);
            if (animator)
            {
                savedRootMotion = animator.applyRootMotion;
                savedCulling = animator.cullingMode;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            if (agent)
            {
                savedAgentSpeed = agent.speed;
                savedAgentRotation = agent.updateRotation;
                savedAgentPosition = agent.updatePosition;
                agent.updateRotation = false;
                if (AgentReady)
                {
                    savedAgentStopped = agent.isStopped;
                    changedAgentStopped = true;
                    agent.ResetPath();
                    agent.velocity = Vector3.zero;
                }
            }

            var movement = GetMovement(actor.GetType());
            flying = movement == Movement.Fly || movement == Movement.Swim || actor.PossessedFlies;
            anchored = movement == Movement.Anchored;
            canMelee = actor.PossessedCanMelee && !anchored && movement != Movement.Fly;
            if (body)
            {
                savedGravity = body.useGravity;
                if (flying) body.useGravity = false;
            }
            radius = Mathf.Clamp(agent ? agent.radius : Vector3.Distance(actor.GetHullMins(), actor.GetHullMaxs()) * .16f, .12f, 1.5f);
            speed = agent && agent.speed > .01f && !flying ? agent.speed : movement switch
            {
                Movement.Swim => actor.GetType().Name == "Leech" ? 1.75f : 6f,
                Movement.Fly => Mathf.Clamp(radius * 5.5f, 1.4f, 12f),
                _ => Mathf.Clamp(radius * 7f, .8f, 5f)
            };
            yaw = actor.transform.eulerAngles.y;
            look = Quaternion.Euler(0f, yaw, 0f);
            PrimaryAimDirection = ViewDirection;
            eye = ViewOrigin();
            stableEye = actor.transform.InverseTransformPoint(eye);
            held = HEVSuit.Instance?.currentHoldable;
            if (held) HEVSuit.Instance.NoHoldable();
            if (GlobalEffects.ScreenEffects.Instance) restoreVisibility = GlobalEffects.ScreenEffects.Instance.HidePlayerForPossession();
            view.nearClipPlane = Mathf.Min(oldNear, .035f);
            if (vr) Application.onBeforeRender += FollowTrackedView;
            UpdateHealth();
            actor.OnPossessed();
            return true;
        }

        private bool AgentReady => agent && agent.isActiveAndEnabled && agent.isOnNavMesh;

        private void Update()
        {
            // this makes the skinned mesh renderer happy
            transform.position = new Vector3(transform.position.x, transform.position.y + 0.0001f, transform.position.z);
            // dont know why, but im assuming this small movement forces the skinned mesh renderer to update properly
            if (Active != this) return;
            if (!actor || actor.IsDead || !actor.isActiveAndEnabled || !player || !view ||
                (GTHealth.Instance && GTHealth.Instance.currentHealth <= 0f))
            {
                Release();
                return;
            }

            UpdateHealth();
            var keyboard = Keyboard.current;
            bool close = vr && ControllerInputPoller.SecondaryButtonPress(XRNode.LeftHand) &&
                ControllerInputPoller.SecondaryButtonPress(XRNode.RightHand);
            if ((!vr && keyboard?.escapeKey.wasPressedThisFrame == true) || (close && !closePressed))
            {
                Release();
                return;
            }
            closePressed = close;
            inputBlocked = Plugin.Instance?.menuEnabled == true || player.inOverlay;
            moveInput = Vector3.zero;
            var jumpClick = vr && Plugin.GetJoystickDown_NTS(true);
            var reloadClick = vr && ControllerInputPoller.PrimaryButtonPress(XRNode.RightHand);
            bool jumpPressed = jumpClick && !jumpHeld;
            bool reloadPressed = reloadClick && !reloadHeld;
            jumpHeld = jumpClick;
            reloadHeld = reloadClick;
            sprint = false;
            if (inputBlocked)
            {
                jump = reload = false;
                secondaryHeld = true;
                attackReady = false;
                velocity = Vector3.zero;
                if (!vr && Plugin.Instance?.menuEnabled == true)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                ignoredKeys = (PossessionKeys)~0;
                actor.PossessedInput(PossessionKeys.None);
                return;
            }

            bool attack, secondary;
            if (vr)
            {
                look = view.transform.rotation;
                var axis = ControllerInputPoller.Primary2DAxis(XRNode.LeftHand);
                moveInput = new Vector3(axis.x, 0f, axis.y);
                if (flying) moveInput.y = ControllerInputPoller.Primary2DAxis(XRNode.RightHand).y;
                sprint = Plugin.GetJoystickDown_NTS(false);
                jump |= jumpPressed;
                reload |= reloadPressed;
                attack = ControllerInputPoller.TriggerFloat(XRNode.RightHand) > .65f;
                secondary = ControllerInputPoller.TriggerFloat(XRNode.LeftHand) > .65f;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                var mouse = Mouse.current;
                var delta = mouse?.delta.ReadValue() ?? Vector2.zero;
                yaw += delta.x * .13f;
                pitch = Mathf.Clamp(pitch - delta.y * .13f, -85f, 85f);
                look = Quaternion.Euler(pitch, yaw, 0f);
                if (keyboard?.vKey.wasPressedThisFrame == true) thirdPerson = !thirdPerson;
                if (keyboard != null)
                {
                    moveInput.x = Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed);
                    moveInput.z = Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed);
                    moveInput.y = Axis(keyboard.spaceKey.isPressed, keyboard.leftCtrlKey.isPressed);
                    jump |= keyboard.spaceKey.wasPressedThisFrame;
                    reload |= keyboard.tKey.wasPressedThisFrame;
                    sprint = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                }
                attack = mouse?.leftButton.isPressed == true;
                secondary = mouse?.rightButton.isPressed == true;
            }

            Vector3 direction = look * Vector3.forward;
            if (vr && rig.Right != null && player.RightHand.controllerTransform)
                direction = player.RightHand.controllerTransform.forward;
            PrimaryAimDirection = direction;
            actor.PossessedInput(ReadKeys(attack, secondary, vr ? jumpClick : keyboard?.spaceKey.isPressed == true,
                vr ? reloadClick : keyboard?.tKey.isPressed == true));
            // any of these can be what ends it.
            if (Active != this) return;
            if (reload) actor.UsePossessedAbility(direction, true);
            reload = false;
            if (Active != this) return;
            if (secondary && !secondaryHeld && attackReady && !actor.UsePossessedSecondary(direction) && Active == this &&
                Time.time >= nextAttack && Sweep(eye, direction, radius + .95f, .16f, out var secondaryHit))
                Strike(secondaryHit, direction);
            secondaryHeld = secondary;
            if (Active != this) return;
            if (!attack) attackReady = true;
            if (attack && attackReady && Time.time >= nextAttack && actor.UsePossessedAbility(direction, false))
                nextAttack = Time.time + actor.PossessedAttackInterval;
        }

        internal Vector3 PrimaryAimDirection { get; private set; }
        // how fast the body really went last step, in metres a second.
        internal Vector3 Motion { get; private set; }
        internal bool CanContinuePrimaryAttack => Active == this && !inputBlocked;

        internal Vector3 ViewDirection => (vr ? view.transform.rotation : look) * Vector3.forward;

        private void FixedUpdate()
        {
            if (Active != this || !actor) return;
            var facing = Horizontal(look);
            var axes = inputBlocked ? Vector3.zero : moveInput;
            if (!flying) axes.y = 0f;
            var input = facing * Vector3.ClampMagnitude(axes, 1f);
            float movementSpeed = flying ? speed * (sprint ? 1.65f : 1f) : actor.PossessedGroundSpeed(speed, sprint);
            bool movementLocked = actor.PossessedMovementLocked || inputBlocked;
            var desired = movementLocked ? Vector3.zero : input * movementSpeed;
            velocity = Vector3.MoveTowards(velocity, desired, speed * 8f * Time.fixedDeltaTime);
            if (flying && actor.DrivePossessedFlight(input, facing * Vector3.forward, sprint)) return;
            if (!flying && !anchored && actor.DrivePossessedGround(input, sprint, jump && !inputBlocked))
            {
                jump = false;
                return;
            }
            if (!anchored && !flying && jump && !movementLocked && !actor.PossessedMoveExternally)
            {
                var direction = input.sqrMagnitude > .01f ? input.normalized : facing * Vector3.forward;
                actor.TryPossessedJump(direction);
            }
            jump = false;
            var animationVelocity = velocity;
            if (!anchored && !actor.PossessedMoveExternally)
            {
                var movement = velocity * Time.fixedDeltaTime;
                var heading = Quaternion.RotateTowards(actor.transform.rotation, facing, 450f * Time.fixedDeltaTime);
                if (!flying && actor.TryPossessedStep(movementLocked ? Vector3.zero : movement, out var moved))
                {
                    animationVelocity = moved / Time.fixedDeltaTime;
                    actor.transform.rotation = heading;
                }
                else if (agent && !flying)
                {
                    if (agent.isActiveAndEnabled && (!agent.isOnNavMesh || proxyAgent &&
                        Vector3.Distance(actor.transform.position, agent.nextPosition) > Mathf.Max(.5f, radius)) &&
                        NavMesh.SamplePosition(actor.transform.position,
                        out var surface, Mathf.Max(.6f, radius + Mathf.Abs(agent.baseOffset)),
                        new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask }))
                        agent.Warp(surface.position + Vector3.up * agent.baseOffset);
                    if (!AgentReady) return;
                    agent.updateRotation = false;
                    agent.updatePosition = !proxyAgent;
                    if (!changedAgentStopped)
                    {
                        savedAgentStopped = agent.isStopped;
                        changedAgentStopped = true;
                        agent.ResetPath();
                    }
                    if (agent.isStopped) agent.isStopped = false;
                    agent.speed = movementSpeed;
                    animationVelocity = agent.velocity;
                    agent.velocity = movementLocked ? Vector3.zero : velocity;
                    if (proxyAgent && body && !body.isKinematic)
                    {
                        agent.nextPosition = body.position;
                        body.linearVelocity = new Vector3(animationVelocity.x, body.linearVelocity.y, animationVelocity.z);
                        body.MoveRotation(heading);
                    }
                    else actor.transform.rotation = heading;
                }
                else
                {
                    var center = actor.transform.position + Vector3.up * radius;
                    if (movement.sqrMagnitude > .000001f && Sweep(center, movement.normalized, movement.magnitude, radius * .8f, out var obstacle))
                        movement = Vector3.ProjectOnPlane(movement, obstacle.normal);
                    if (body && !body.isKinematic)
                    {
                        if (flying) body.MovePosition(body.position + movement);
                        else body.linearVelocity = new Vector3(movement.x / Time.fixedDeltaTime, body.linearVelocity.y, movement.z / Time.fixedDeltaTime);
                        body.MoveRotation(heading);
                    }
                    else
                        actor.transform.SetPositionAndRotation(actor.transform.position + movement, heading);
                }
            }
            Motion = animationVelocity;
            if (!anchored && !actor.PossessedMoveExternally && !actor.PossessedMovementLocked) UpdateLocomotion(animationVelocity);
        }

        internal enum Movement { Ground, Fly, Swim, Anchored }

        internal static Movement GetMovement(Type kind)
        {
            for (; kind != null; kind = kind.BaseType)
            {
                switch (kind.Name)
                {
                    case "Ichthyosaur": case "Leech": case "Archer": return Movement.Swim;
                    case "Barnacle": case "RetroBarnacle": case "FloorTurret": case "CeilingTurret": case "GroundTurret": case "CombineSniper": case "CombineCamera": case "ClassicTurret": case "Turret":
                    case "MissileDefense": case "Tentacle": case "Pitworm": case "Geneworm": case "XenTree":
                    case "XenPlantLight": case "XenHair": case "XenSpore": case "SnarkNest": case "AntlionGrub": case "Bullseye":
                    case "ClassicTentacle": case "ClassicPitworm": case "ClassicGeneworm": return Movement.Anchored;
                    case "AttackChopper": case "Controller": case "RetroController": case "Hornet": case "Manta":
                    case "Nihilanth": case "Boid": case "RetroFlockingFlyer": case "RetroBoid": case "RetroAFlock":
                    case "RetroOsprey": case "RetroApache": case "GunShip": case "Advisor":
                    case "Osprey": case "ControlSphere": case "Crow": case "Sprite": case "ClassicApache": case "ClassicNihilanth": return Movement.Fly;
                }
                if (kind.Namespace is string space && space.EndsWith(".FlyingNPCs", StringComparison.Ordinal)) return Movement.Fly;
            }
            return Movement.Ground;
        }

        private Vector3 ViewOrigin()
        {
            if (actor.PossessedEyePosition is { } point) return point;
            if (rig.View) return rig.View.position;
            if (rig.PrefabEye.HasValue) return actor.transform.TransformPoint(rig.PrefabEye.Value);
            if (!rig.Head)
            {
                if (rig.BodyView != null) return actor.transform.TransformPoint(rig.BodyView.Value);
                return actor.EyePosition();
            }

            string model = actor.name;
            float clearance = model.IndexOf("pitdrone", StringComparison.OrdinalIgnoreCase) >= 0 ? .47f :
                model.IndexOf("barney", StringComparison.OrdinalIgnoreCase) >= 0 ? .24f : Mathf.Clamp(radius * .54f, .14f, .65f);
            return rig.Head.position + actor.transform.forward * clearance;
        }

        private void LateUpdate()
        {
            if (Active != this || !actor || !view) return;
            eye = vr && !rig.View && actor.PossessedEyePosition == null ? actor.transform.TransformPoint(stableEye) : ViewOrigin();
            if (vr)
            {
                FollowTrackedView();
                if (rig.Left == null || rig.Right == null)
                {
                    PublishPose(false);
                    return;
                }
                var facing = Horizontal(view.transform.rotation);
                DriveHand(rig.Left, player.LeftHand.controllerTransform, left, facing);
                DriveHand(rig.Right, player.RightHand.controllerTransform, right, facing);
                PublishPose(true);
                return;
            }

            rider.Follow(new Pose(oldViewOrigin, oldTurn), 0f);
            Vector3 origin = eye;
            if (thirdPerson)
            {
                float height = Mathf.Abs(eye.y - actor.transform.position.y);
                float distance = Mathf.Max(actor.PossessedCameraDistance, Mathf.Max(2.5f, Mathf.Max(radius * 3f, height * 1.6f)));
                Vector3 boom = look * new Vector3(.45f, .36f, -distance);
                if (Sweep(eye, boom.normalized, boom.magnitude, .14f, out var hit)) boom = boom.normalized * Mathf.Max(.12f, hit.distance - .08f);
                origin += boom;
            }
            var turn = look;
            actor.AdjustPossessedView(ref origin, ref turn);
            if (Active != this) return;
            view.transform.SetPositionAndRotation(origin, turn);
            PublishPose(false);
        }

        [BeforeRenderOrder(30000)]
        private void FollowTrackedView()
        {
            if (Active == this && actor && view)
                rider.Follow(new Pose(eye, oldTurn), 0f, view.transform);
        }

        private void DriveHand(NpcPossessionRig.Arm arm, Transform controller, HandMotion state, Quaternion facing)
        {
            if (!controller) { state.Valid = false; return; }
            var inverse = Quaternion.Inverse(facing);
            var relative = controller.position - view.transform.position;
            var offset = inverse * relative;
            var previous = actor.transform.TransformPoint(state.LocalWrist);
            arm.Drive(offset, inverse * controller.rotation, eye, facing);
            var swing = relative - state.Offset;
            var travel = arm.Position - previous;
            if (state.Valid && !inputBlocked && Time.time >= state.NextStrike && Time.deltaTime > 0f &&
                swing.magnitude / Time.deltaTime >= 1.35f && travel.sqrMagnitude > .0001f &&
                Vector3.Dot(swing, travel) > 0f && Sweep(previous, travel.normalized, travel.magnitude, .10f, out var hit) &&
                Strike(hit, travel.normalized)) state.NextStrike = Time.time + .28f;
            state.Valid = !inputBlocked;
            state.Offset = relative;
            state.LocalWrist = actor.transform.InverseTransformPoint(arm.Position);
        }

        private bool Strike(RaycastHit hit, Vector3 direction)
        {
            if (!canMelee) return false;
            var target = hit.collider.GetComponentInParent<GNPC>();
            if (!target)
            {
                if (!Objects.RetroPlayerTargets.DamageHit(hit.collider, 15f, GTHealth.DamageType.Slash, actor.name, actor))
                    return false;
                nextAttack = Time.time + .35f;
                return true;
            }
            if (target.IsDead || target == actor) return false;
            actor.HitWithPossessedMelee(target, hit.point, direction);
            nextAttack = Time.time + .35f;
            return true;
        }

        private bool Sweep(Vector3 start, Vector3 direction, float distance, float extent, out RaycastHit nearest)
        {
            nearest = default;
            float depth = float.PositiveInfinity;
            int count = Physics.SphereCastNonAlloc(start, extent, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= depth || !Objects.RetroPlayerTargets.IsAttackCollider(hit.collider) ||
                    hit.collider.transform.IsChildOf(actor.transform) || hit.collider.transform.IsChildOf(player.transform)) continue;
                nearest = hit;
                depth = hit.distance;
            }
            return nearest.collider;
        }

        private void UpdateHealth()
        {
            if (!VRGUI.Instance || currentHealth == actor.CurrentHealth) return;
            currentHealth = actor.CurrentHealth;
            VRGUI.Instance.UpdateHealth(currentHealth);
        }

        private void UpdateLocomotion(Vector3 animationVelocity)
        {
            actor.UpdatePossessedMotion(actor.transform.InverseTransformDirection(animationVelocity) / Mathf.Max(.01f, AgentReady ? agent.speed : speed));
            if (actor.UsesNativePossessedGait || !animator || !animator.isInitialized) return;
            bool moving = animationVelocity.sqrMagnitude > .01f && !anchored;
            bool running = sprint && (flying || actor.PossessedGroundSpeed(speed, true) > actor.PossessedGroundSpeed(speed, false));
            PlayLocomotion(animator, moving, running, ref locomotionState);
        }

        internal static void PlayLocomotion(Animator animator, bool moving, bool running, ref int locomotionState)
        {
            if (!animator || !animator.isInitialized) return;
            int requested = moving ? running ? 3 : 2 : 1;
            if (locomotionState == requested) return;
            locomotionState = requested;
            foreach (string name in moving ? running ? RunStates : TravelStates : IdleStates)
            {
                int hash = Animator.StringToHash(name);
                if (!animator.HasState(0, hash)) continue;
                animator.CrossFadeInFixedTime(hash, .14f);
                break;
            }
        }

        private static readonly string[] TravelStates = { "walk", "Walk", "run", "Run", "fly", "Fly", "fly_forward" };
        private static readonly string[] RunStates = { "run", "Run", "gallop", "walk", "Walk", "fly" };
        private static readonly string[] IdleStates = { "idle", "Idle", "hover", "Hover", "idle1", "Idle1" };

        private static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);
        private static Quaternion Horizontal(Quaternion rotation)
        {
            var forward = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
            if (forward.sqrMagnitude < .000001f) forward = Vector3.Cross(rotation * Vector3.right, Vector3.up);
            return Quaternion.LookRotation(forward, Vector3.up);
        }

        private void OnActorDeath(GNPC _) => Release();

        internal void Release()
        {
            if (Active != this) return;
            PhysNetworking.EndPossession(actor);
            GPhys.Types.GameModes.BeTheMonster.Active?.PossessionEnded(actor);
            Active = null;
            if (vr) Application.onBeforeRender -= FollowTrackedView;
            if (actor)
            {
                actor.OnDeath -= OnActorDeath;
                actor.currentTargetLookAt = oldLook;
            }
            if (animator)
            {
                animator.applyRootMotion = savedRootMotion;
                animator.cullingMode = savedCulling;
            }
            if (agent)
            {
                agent.speed = savedAgentSpeed;
                agent.updateRotation = savedAgentRotation;
                agent.updatePosition = savedAgentPosition;
            }
            if (body) body.useGravity = savedGravity;
            if (changedAgentStopped && AgentReady)
            {
                agent.velocity = Vector3.zero;
                agent.isStopped = savedAgentStopped;
            }
            rider.Dismount(null);
            if (player && player.playerRigidBody && player.headCollider && player.bodyCollider)
            {
                player.TeleportTo(oldOrigin, oldRotation);
                player.SetPlayerVelocity(Vector3.zero);
            }
            if (player && player.playerRigidBody) player.playerRigidBody.detectCollisions = playerDetectCollisions;
            for (int i = 0; i < playerColliders.Length; i++)
                if (playerColliders[i]) playerColliders[i].enabled = playerColliderEnabled[i];
            if (view)
            {
                if (!vr) view.transform.SetLocalPositionAndRotation(oldCameraPosition, oldCameraRotation);
                view.nearClipPlane = oldNear;
            }
            restoreVisibility?.Invoke();
            if (held && HEVSuit.Instance) HEVSuit.Instance.SetHoldable(held);
            if (VRGUI.Instance && GTHealth.Instance) VRGUI.Instance.UpdateHealth(GTHealth.Instance.currentHealth);
            if (!vr)
            {
                Cursor.lockState = oldCursor;
                Cursor.visible = oldCursorVisible;
            }
            if (actor && !actor.IsDead) actor.OnPossessionEnded();
            Destroy(this);
        }

        private void OnDisable() => Release();

        private sealed class HandMotion
        {
            internal bool Valid;
            internal Vector3 Offset;
            internal Vector3 LocalWrist;
            internal float NextStrike;
        }
    }
}
