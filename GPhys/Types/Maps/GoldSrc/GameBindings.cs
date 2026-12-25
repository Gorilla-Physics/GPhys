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
using System.Collections.Generic;
using GorillaLocomotion;
using GorillaLocomotion.Climbing;
using GorillaLocomotion.Swimming;
using GPhys.Abstracts;
using GPhys.Types.Objects;
using GPhys.Types.Objects.BossNPCs;
using GorillaTagScripts;
using GT_CustomMapSupportRuntime;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GameBindings : MonoBehaviour
    {
        private readonly RaycastHit[] rayHits = new RaycastHit[24];
        private readonly Collider[] handHits = new Collider[24];
        private GoldSrcActor desktop, left, right;
        private GoldSrcActor station, controlled;
        private GTPlayer mountedPlayer;
        private Rigidbody lockedBody;
        private Vector3 mountedPosition;
        private RigidbodyConstraints previousConstraints;
        private bool previousMovementLock, ownsMovementLock;
        public readonly MapLadder desktopLadder = new();
        private readonly List<BoxCollider> ladders = new();
        private Vector3 lastClipOrigin;
        private bool hasClipOrigin;
        private GoldSrcEntityIO entityIo;
        private bool leftPressed, rightPressed;
        private int previousRailInput;
        private bool changedGravity;
        private Vector3 previousGravity;
        private static int nextPlatformId = 700000000;
        public static GameBindings active;
        private readonly List<(Collider Volume, float Modifier)> friction = new();
        private readonly List<GPhysWaterVolume> waterVolumes = new();
        private Vector3 lastCombatPosition;
        private float lastCombatTime = -10f;

        internal static void AttachPlayerInput(GameObject root)
        {
            active = root.AddComponent<GameBindings>();
            active.entityIo = root.GetComponent<GoldSrcEntityIO>();
        }

        internal static void TrackPlayerLighting(GoldSrcLighting lighting)
        {
            var rig = GorillaTagger.Instance?.offlineVRRig;
            if (rig) lighting.Track(rig.gameObject);
            var held = HEVSuit.Instance?.currentHoldable;
            if (held) lighting.Track(held.gameObject);
        }

        internal static Collider PlayerTriggerCollider(GameObject map)
        {
            var player = GTPlayer.Instance;
            if (!player || MapManager.Instance?.CurrentMap?.MapObjectParent != map) return null;
            return player.bodyCollider && player.bodyCollider.enabled && player.bodyCollider.gameObject.activeInHierarchy
                ? (Collider)player.bodyCollider : player.headCollider;
        }

        internal static MovingSurface MarkMovingSurface(GameObject obj)
        {
            if (!obj || !obj.TryGetComponent<Collider>(out _)) return null;
            if (obj.TryGetComponent<MovingSurface>(out var existing)) return existing;
            var manager = MovingSurfaceManager.instance;
            if (!manager)
            {
                var lifetime = Plugin.Instance ? Plugin.Instance.gameObject : obj.transform.root.gameObject;
                manager = lifetime.AddComponent<MovingSurfaceManager>();
            }
            var settings = obj.GetComponent<MovingSurfaceSettings>() ?? obj.AddComponent<MovingSurfaceSettings>();
            do { settings.uniqueId = ++nextPlatformId; }
            while (manager.TryGetMovingSurface(settings.uniqueId, out _));
            var surface = obj.AddComponent<MovingSurface>();
            surface.CopySettings(settings);
            return surface;
        }

        internal static void MakeLadder(GameObject obj)
        {
            if (!obj.TryGetComponent<BoxCollider>(out var collider)) return;
            collider.isTrigger = true;
            GoldSrcEntityIO.AssignPlayerTriggerLayer(obj);
            var climbable = obj.AddComponent<GorillaClimbable>();
            climbable.colliderCache = collider;
            if (active) active.ladders.Add(collider);
        }

        internal static void MakeWater(GameObject obj)
        {
            var parameters = GTPlayer.Instance?.waterParams;
            if (parameters == null || !obj.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) return;
            var bounds = filter.sharedMesh.bounds;
            var child = new GameObject("Water volume");
            child.SetActive(false);
            child.transform.SetParent(obj.transform, false);
            GoldSrcEntityIO.AssignPlayerTriggerLayer(child);
            var trigger = child.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = bounds.center;
            trigger.size = Vector3.Max(bounds.size, Vector3.one * .01f);
            var surface = new GameObject("Water surface").transform;
            surface.SetParent(child.transform, false);
            surface.localPosition = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            var water = child.AddComponent<WaterVolume>();
            water.isStationary = false;
            water.SetPropertiesFromPlaceholder(new WaterVolumeProperties { surfacePlane = surface, surfaceColliders = new List<MeshCollider>() },
                new List<Collider> { trigger }, parameters);
            var gphys = child.AddComponent<GPhysWaterVolume>();
            gphys.water = water;
            Plugin.Instance.allWaterVolumes.Add(gphys);
            active.waterVolumes.Add(gphys);
            child.SetActive(true);
            water.RefreshColliders();
        }

        internal static void RegisterFriction(GameObject obj, float modifier)
        {
            if (active && obj.TryGetComponent<Collider>(out var volume))
                active.friction.Add((volume, Mathf.Clamp(modifier / 100f, 0f, 2f)));
        }

        [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.GetSlidePercentage))]
        private static class FrictionPatch
        {
            private static void Postfix(GTPlayer __instance, RaycastHit raycastHit, ref float __result)
            {
                if (!active || __instance != GTPlayer.Instance || !raycastHit.collider ||
                    raycastHit.collider.transform.root != active.transform) return;
                foreach (var item in active.friction)
                    if (item.Volume && item.Volume.enabled && item.Volume.gameObject.activeInHierarchy &&
                        item.Volume.bounds.Contains(__instance.bodyCollider.bounds.center))
                        __result = Mathf.Clamp01(1f - (1f - __result) * item.Modifier);
            }
        }

        private void Update()
        {
            var player = GTPlayer.Instance;
            if (!player || MapManager.Instance?.CurrentMap is not GoldSrcRoom room || room.MapObjectParent != gameObject)
            {
                ReleaseControl();
                ReleaseLadder();
                return;
            }
            var camera = Camera.main;
            var keyboard = Keyboard.current?.eKey;
            var input = ControllerInputPoller.instance;
            bool vr = IsVr;
            if (controlled)
            {
                bool useLeft = vr && input != null && input.leftControllerPrimaryButton;
                bool useRight = vr && input != null && input.rightControllerPrimaryButton;
                bool dismount = useLeft && !leftPressed || useRight && !rightPressed || !vr && keyboard?.wasPressedThisFrame == true;
                leftPressed = useLeft;
                rightPressed = useRight;
                bool railDismount = controlled.UsesSteppedTrainControls &&
                    (!controlled.CanDrive || !IsStandingOn(player, controlled) || !NearControls(player, station, .65f) ||
                        Mathf.Abs(ReadDriving(player.gameObject).x) > .3f);
                if (dismount || railDismount || controlled.Removed || !station || station.Removed || player != mountedPlayer ||
                    Plugin.Instance.menuEnabled || player.inOverlay || (!ownsMovementLock && !NearControls(player, station, 2.25f)))
                    ReleaseControl();
                return;
            }
            if (!ReferenceEquals(controlled, null)) ReleaseControl();
            if (Plugin.Instance.menuEnabled || player.inOverlay)
            {
                ReleaseLadder();
                return;
            }
            if (!vr && keyboard != null && keyboard.wasPressedThisFrame && camera)
            {
                var actor = Aim(camera.transform.position, camera.transform.forward, 3f);
                if (!actor) actor = NearbyControls(player);
                if (actor && actor.TryUse(player.gameObject) && actor.CanHoldUse) desktop = actor;
            }
            else if (desktop && keyboard?.isPressed == true && camera &&
                Aim(camera.transform.position, camera.transform.forward, 3f) == desktop)
                desktop.TryUse(player.gameObject);
            else desktop = null;
            var rig = GorillaTagger.Instance?.offlineVRRig;
            if (input == null || rig == null || !vr) return;
            UseHand(input.leftControllerPrimaryButton, rig.leftHandTransform, player.gameObject, ref left, ref leftPressed);
            if (!controlled) UseHand(input.rightControllerPrimaryButton, rig.rightHandTransform, player.gameObject, ref right, ref rightPressed);
        }

        private void UseHand(bool pressed, Transform hand, GameObject player, ref GoldSrcActor selection, ref bool previous)
        {
            if (!pressed || !hand)
            {
                selection = null;
                previous = false;
                return;
            }
            if (!previous)
            {
                previous = true;
                Vector3 offset = hand.position;
                float nearest = .35f * .35f;
                int count = Physics.OverlapSphereNonAlloc(offset, .35f, handHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                for (int i = 0; i < count; i++)
                {
                    var collider = handHits[i];
                    if (!collider.TryGetComponent<GoldSrcActor>(out var actor) || !actor.CanUse) continue;
                    float distance = (collider.bounds.ClosestPoint(offset) - offset).sqrMagnitude;
                    if (distance > nearest) continue;
                    nearest = distance;
                    selection = actor;
                }
                if (!selection) selection = Aim(hand.position, hand.forward, 1.5f);
                if (!selection) selection = NearbyControls(GTPlayer.Instance);
            }
            if (selection)
            {
                if (selection.CanHoldUse && selection.TryGetComponent<Collider>(out var surface) &&
                    (surface.bounds.ClosestPoint(hand.position) - hand.position).sqrMagnitude > 1.5f * 1.5f)
                {
                    selection = null;
                    return;
                }
                selection.TryUse(player);
                if (!selection.CanHoldUse) selection = null;
            }
        }

        internal static bool IsVr => XRSettings.isDeviceActive && HEVSuit.Instance?.isPCOrConsoleMode != true;

        private void CheckPlayerClip(GTPlayer player)
        {
            if (entityIo?.PlayerClips == null || MapManager.Instance?.CurrentMap?.MapObjectParent != gameObject ||
                HEVSuit.Instance?.WasNoclipLast == true)
            {
                hasClipOrigin = false;
                return;
            }
            var requested = player.transform.position;
            if (hasClipOrigin && (requested - lastClipOrigin).sqrMagnitude > .000001f)
            {
                bool vr = IsVr && player.bodyCollider;
                bool crouched = vr ? player.bodyCollider.bounds.size.y < 1f : PlayerHull.DesktopCrouched;
                var offset = vr ? player.bodyCollider.bounds.center - requested :
                    Vector3.up * ((PlayerHull.Height(crouched) - PlayerHull.StandingHeight) * .5f);
                offset += Vector3.up * .015f;
                var hull = entityIo.PlayerClips;
                if (hull.Trace(lastClipOrigin + offset, requested + offset, crouched, out float hit, out var normal))
                {
                    var movement = requested - lastClipOrigin;
                    var reachable = Vector3.Lerp(lastClipOrigin, requested, Mathf.Max(0f, hit - .01f / movement.magnitude));
                    var slide = Vector3.ProjectOnPlane(requested - reachable, normal);
                    if (slide.sqrMagnitude > .000001f &&
                        hull.Trace(reachable + offset, reachable + offset + slide, crouched, out float tangent, out _))
                        slide *= Mathf.Max(0f, tangent - .01f / slide.magnitude);
                    requested = reachable + slide;
                    player.TeleportTo(requested, player.transform.rotation, true);
                    if (player.playerRigidBody)
                    {
                        var velocity = player.playerRigidBody.linearVelocity;
                        if (Vector3.Dot(velocity, normal) < 0f) player.SetPlayerVelocity(Vector3.ProjectOnPlane(velocity, normal));
                    }
                }
            }
            lastClipOrigin = requested;
            hasClipOrigin = true;
        }

        [HarmonyPatch(typeof(GTPlayer), "LateUpdate")]
        private static class ClipMovePatch
        {
            private static void Prefix(GTPlayer __instance)
            {
                if (active && __instance == GTPlayer.Instance) active.CheckPlayerClip(__instance);
            }

            private static void Postfix(GTPlayer __instance)
            {
                if (active && __instance == GTPlayer.Instance) active.CheckPlayerClip(__instance);
            }
        }

        [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.TeleportTo), new[] { typeof(Vector3), typeof(Quaternion), typeof(bool), typeof(bool) })]
        private static class ClipTeleportPatch
        {
            private static void Postfix(GTPlayer __instance)
            {
                if (active && __instance == GTPlayer.Instance) active.hasClipOrigin = false;
            }
        }

        internal static bool TrySetDesktopCrouch(bool requested, out bool crouched)
        {
            crouched = requested;
            var player = GTPlayer.Instance;
            if (!player || HEVSuit.Instance?.isPCOrConsoleMode != true) return false;
            return PlayerHull.TrySetDesktop(player, requested, out crouched);
        }

        [HarmonyPatch(typeof(GTPlayer), "BodyCollider")]
        private static class DesktopHullPatch
        {
            private static void Postfix(GTPlayer __instance)
            {
                if (__instance != GTPlayer.Instance) return;
                if (HEVSuit.Instance?.isPCOrConsoleMode == true)
                    PlayerHull.ReapplyDesktop(__instance);
                else
                    PlayerHull.RestoreDesktop();
            }
        }

        private GoldSrcActor NearbyControls(GTPlayer player)
        {
            if (!player || !player.bodyCollider) return null;
            Vector3 centre = player.bodyCollider.bounds.center;
            int count = Physics.OverlapSphereNonAlloc(centre, .5f, handHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
                if (handHits[i].TryGetComponent<GoldSrcActor>(out var actor) && actor.CanUse &&
                    (actor.CanDrive || actor.Entity.ClassName is "func_traincontrols" or "func_tankcontrols" or "func_vehiclecontrols"))
                    return actor;
            return null;
        }

        private static bool NearControls(GTPlayer player, GoldSrcActor controls, float reach) =>
            controls && player.bodyCollider && controls.TryGetComponent<Collider>(out var collider) &&
            (collider.bounds.ClosestPoint(player.bodyCollider.bounds.center) - player.bodyCollider.bounds.center).sqrMagnitude <= reach * reach;

        private bool IsStandingOn(GTPlayer player, GoldSrcActor train)
        {
            if (!player.bodyCollider || !train.PlayerVolume) return false;
            var bounds = player.bodyCollider.bounds;
            float radius = Mathf.Clamp(Mathf.Min(bounds.extents.x, bounds.extents.z) * .7f, .035f, .23f);
            var foot = new Vector3(bounds.center.x, bounds.min.y + radius + .12f, bounds.center.z);
            int count = Physics.SphereCastNonAlloc(foot, radius, Vector3.down, rayHits, .38f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            Collider floor = null;
            for (int i = 0; i < count; i++)
            {
                var hit = rayHits[i];
                if (hit.distance >= nearest || hit.normal.y < .5f || IsPlayer(hit.collider.gameObject)) continue;
                nearest = hit.distance;
                floor = hit.collider;
            }
            return floor == train.PlayerVolume;
        }

        internal static bool TakeControl(GameObject driver, GoldSrcActor controls, GoldSrcActor target)
        {
            if (!active || !IsPlayer(driver) || !target || target.Removed || !(target.CanDrive || target.IsGun)) return false;
            var map = active;
            var driverPlayer = GTPlayer.Instance;
            if (target.UsesSteppedTrainControls &&
                (!NearControls(driverPlayer, controls, .65f) || !map.IsStandingOn(driverPlayer, target))) return false;
            map.ReleaseControl();
            map.ReleaseLadder();
            map.station = controls;
            map.controlled = target;
            map.mountedPlayer = GTPlayer.Instance;
            target.SetPlayerControlled(true);
            if (target.UsesSteppedTrainControls && driverPlayer.playerRigidBody)
                driverPlayer.playerRigidBody.linearVelocity = Vector3.zero;
            if (target.IsGun && IsVr)
            {
                var player = map.mountedPlayer;
                player.CurrentClimber?.ForceStopClimbing();
                map.previousMovementLock = player.disableMovement;
                map.ownsMovementLock = true;
                player.disableMovement = true;
                map.lockedBody = player.playerRigidBody;
                if (map.lockedBody)
                {
                    map.previousConstraints = map.lockedBody.constraints;
                    map.mountedPosition = map.lockedBody.position;
                    map.lockedBody.linearVelocity = Vector3.zero;
                    map.lockedBody.constraints |= RigidbodyConstraints.FreezePosition;
                }
                GlobalEffects.ScreenEffects.Instance?.HidePlayerAndCosmetics();
            }
            return true;
        }

        private void ReleaseControl()
        {
            if (controlled) controlled.SetPlayerControlled(false);
            if (ownsMovementLock)
            {
                if (lockedBody) lockedBody.constraints = previousConstraints;
                if (mountedPlayer) mountedPlayer.disableMovement = previousMovementLock;
                GlobalEffects.ScreenEffects.Instance?.ShowPlayerAndCosmetics();
            }
            ownsMovementLock = false;
            lockedBody = null;
            controlled = station = null;
            mountedPlayer = null;
            previousRailInput = 0;
        }

        private void FixedUpdate()
        {
            if (!controlled || !controlled.CanDrive || !mountedPlayer) return;
            var input = ReadDriving(mountedPlayer.gameObject);
            if (controlled.UsesSteppedTrainControls)
            {
                int pressed = input.y > .3f ? 1 : input.y < -.3f ? -1 : 0;
                if (pressed != 0 && pressed != previousRailInput)
                    controlled.Drive(new Vector2(0f, pressed), mountedPlayer.gameObject, Time.fixedDeltaTime);
                previousRailInput = pressed;
            }
            else controlled.Drive(input, mountedPlayer.gameObject, Time.fixedDeltaTime);
        }

        private void LateUpdate()
        {
            if (!ownsMovementLock || !lockedBody) return;
            if (mountedPlayer && mountedPlayer.CurrentClimber) mountedPlayer.CurrentClimber.ForceStopClimbing();
            if (lockedBody.position != mountedPosition) lockedBody.position = mountedPosition;
        }

        internal static bool IsDrivingTrain => active && active.controlled && active.controlled.CanDrive;

        internal static void LeaveTrainForDesktopInput(bool dismount)
        {
            if (dismount && IsDrivingTrain && active.controlled.UsesSteppedTrainControls) active.ReleaseControl();
        }

        internal static bool TryClimbDesktop(Transform view, Vector2 input, bool jump, bool grounded, out Vector3 velocity,
            out bool consumedJump)
        {
            velocity = Vector3.zero;
            consumedJump = false;
            var map = active;
            var player = GTPlayer.Instance;
            if (!map || !player || !player.bodyCollider || !player.playerRigidBody || !view || IsVr ||
                MapManager.Instance?.CurrentMap?.MapObjectParent != map.gameObject || IsDrivingTrain)
            {
                if (map) map.ReleaseLadder();
                return false;
            }
            return map.desktopLadder.Step(map.ladders, player.bodyCollider, player.playerRigidBody, view.forward,
                view.right, input, jump, grounded, out velocity, out consumedJump);
        }

        internal static void LeaveDesktopLadder()
        {
            if (active) active.ReleaseLadder();
        }

        private void ReleaseLadder() => desktopLadder.Release();

        private GoldSrcActor Aim(Vector3 origin, Vector3 direction, float range)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, rayHits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            GoldSrcActor selected = null;
            float nearest = range;
            for (int i = 0; i < count; i++)
            {
                var hit = rayHits[i];
                if (hit.distance > nearest || IsPlayer(hit.collider.gameObject)) continue;
                hit.collider.TryGetComponent<GoldSrcActor>(out var actor);
                if (hit.collider.isTrigger && (!actor || !actor.CanUse)) continue;
                nearest = hit.distance;
                selected = actor && actor.CanUse ? actor : null;
            }
            return selected;
        }

        internal static bool IsPlayer(GameObject obj)
        {
            var player = GTPlayer.Instance;
            return player && obj && (obj == player.gameObject || obj.transform.IsChildOf(player.transform) ||
                (player.bodyCollider && obj == player.bodyCollider.gameObject) || (player.headCollider && obj == player.headCollider.gameObject));
        }

        internal static void RecordCombat(Vector3 position)
        {
            if (!active) return;
            active.lastCombatPosition = position;
            active.lastCombatTime = Time.time;
        }

        internal static bool NpcHeardCombat(GNPC npc) =>
            active && Time.time - active.lastCombatTime < .75f &&
            Vector3.Distance(npc.transform.position, active.lastCombatPosition) < 768f * GoldSrcBsp.UnitsToMetres;

        internal static bool NpcSeesPlayer(GNPC npc, bool angry)
        {
            var player = GTPlayer.Instance;
            if (!player || (angry && npc is Scientist or Barney)) return false;
            var target = player.headCollider.transform;
            var direction = target.position - npc.transform.position;
            return direction.sqrMagnitude < 40f * 40f && Vector3.Dot(npc.transform.forward, direction.normalized) > .35f && npc.CanSee(target);
        }

        internal static AnimationClip FindScriptClip(GNPC npc, string name)
        {
            if (string.IsNullOrWhiteSpace(name) ||
                !System.Text.RegularExpressions.Regex.IsMatch(name, "^[a-zA-Z0-9_]+$")) return null;
            string path = npc switch
            {
                BigMama => $"assets/bundledassets/gphys/models/bigmama/big_mom.qc_skeleton_{name}Action.anim",
                RetroBullsquid => $"assets/bundledassets/gphys/models/retrosquid/bullsquid.qc_skeleton_{name}Action.anim",
                _ => null
            };
            return path == null ? null : Plugin.Instance.LoadAsset<AnimationClip>(path);
        }

        internal static Vector2 ReadDriving(GameObject driver)
        {
            if (!IsPlayer(driver)) return Vector2.zero;
            if (IsVr && ControllerInputPoller.instance != null)
                return ControllerInputPoller.instance.leftControllerPrimary2DAxis;
            var keyboard = Keyboard.current;
            var pad = Gamepad.current?.leftStick.ReadValue() ?? Vector2.zero;
            if (keyboard == null) return pad;
            var keys = new Vector2((keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
            return keys == Vector2.zero ? pad : keys;
        }

        internal static bool Charge(bool shield, float amount, GameObject obj)
        {
            if (!IsPlayer(obj) || GTHealth.Instance == null) return false;
            var health = GTHealth.Instance;
            if (shield)
            {
                if (HEVSuit.Instance?.hevEquiped != true || health.currentShield >= health.maxShield) return false;
                health.PowerUpShield(amount);
            }
            else
            {
                if (health.currentHealth <= 0f || health.currentHealth >= health.maxHealth) return false;
                health.Heal(amount);
            }
            return true;
        }

        internal static void Hurt(GameObject obj, float amount)
        {
            if (!IsPlayer(obj) || GTHealth.Instance == null) return;
            if (amount > 0) GTHealth.Instance.Damage(amount, "World");
            else if (amount < 0) Charge(false, -amount, obj);
        }

        internal static void BeamDamage(GameObject map, Vector3 from, Vector3 to, float damage, RaycastHit impact)
        {
            if (impact.collider && impact.collider.GetComponentInParent<GNPC>() is GNPC npc && npc && !npc.IsDead)
            {
                npc.TakeDamage(damage);
                return;
            }
            var player = PlayerTriggerCollider(map);
            if (player && player.bounds.IntersectRay(new Ray(from, to - from), out float distance) &&
                (distance <= Vector3.Distance(from, to) + .01f || impact.collider && IsPlayer(impact.collider.gameObject)))
                Hurt(player.gameObject, damage);
        }

        internal static bool BeamDecal(RaycastHit impact) =>
            impact.collider && !IsPlayer(impact.collider.gameObject) && !impact.collider.GetComponentInParent<GNPC>() &&
            DecalSystem.Project(impact, "scorch1", .18f);

        internal static void Mortar(MapEntity entity, Transform field, Vector3 position)
        {
            var shots = ShootLibrary.Instance;
            if (shots != null)
                shots.FireShot(BulletType.Mortar, position, position + Vector3.down * 100f, field,
                    damageMultiplier: shots.ShotDamageMultiplier(BulletType.Mortar, entity.Number("iMagnitude", 200f)));
        }

        internal static void PlayMapEffect(MapEntity entity, Vector3 position)
        {
            var screen = GlobalEffects.ScreenEffects.Instance;
            switch (entity.ClassName)
            {
                case "env_explosion":
                    var explosions = ExplosionLibrary.Instance;
                    var data = explosions?.GetExplosionData("Default");
                    if (data == null) return;
                    var blast = data.WithDamage(entity.HasFlag(1) ? 0f : entity.Number("iMagnitude", data.DamageAmount));
                    if (entity.HasFlag(1)) blast.IsLethal = false;
                    explosions.Explode(blast, position);
                    break;
                case "env_shake":
                    screen?.INTERN_SCREENSHAKE(position, entity.Number("amplitude"), entity.Number("frequency"),
                        entity.Number("duration"), entity.Number("radius") * GoldSrcBsp.UnitsToMetres, false);
                    break;
                case "env_fade":
                    entity.TryGetVector("rendercolor", out var rgb);
                    screen?.FlashScreen(Mathf.Max(.1f, entity.Number("duration", 1f)),
                        new Color(rgb.x / 255f, rgb.y / 255f, rgb.z / 255f, entity.Number("renderamt", 255f) / 255f));
                    break;
            }
        }

        internal static bool TryTankAim(GoldSrcActor tank, bool playerControlled, out Vector3 direction,
            out GameObject driver, out bool fire)
        {
            var player = GTPlayer.Instance;
            direction = Vector3.zero;
            driver = null;
            fire = false;
            if (!player || !player.headCollider) return false;
            if (playerControlled)
            {
                if (!active || active.controlled != tank || active.mountedPlayer != player) return false;
                bool vr = IsVr;
                var view = vr ? player.headCollider.transform : Camera.main ? Camera.main.transform : null;
                if (!view) return false;
                driver = player.gameObject;
                direction = vr ? view.forward : view.position + view.forward * 80f - tank.transform.position;
                fire = vr ? ControllerInputPoller.instance?.rightControllerIndexFloat > .5f : Mouse.current?.leftButton.isPressed == true;
                return true;
            }
            var target = player.headCollider.transform.position;
            direction = target - tank.transform.position;
            fire = true;
            return direction.sqrMagnitude > .0001f;
        }

        internal static bool FireTank(MapEntity entity, Transform gun, Quaternion rotation, GameObject driver)
        {
            var shots = ShootLibrary.Instance;
            var type = GoldSrcWeapons.Projectile(entity);
            if (shots == null || !type.HasValue) return false;
            var direction = rotation * Vector3.right;
            float metre = GoldSrcBsp.UnitsToMetres;
            var barrel = new Vector3(entity.Number("barrel"), entity.Number("barrelz"), entity.Number("barrely")) * metre;
            Vector3 from = gun.position + rotation * barrel;
            if (barrel == Vector3.zero && gun.TryGetComponent<Collider>(out var collider))
            {
                var bounds = collider.bounds;
                from = bounds.center + direction * (Vector3.Dot(bounds.extents,
                    new Vector3(Mathf.Abs(direction.x), Mathf.Abs(direction.y), Mathf.Abs(direction.z))) + .05f);
            }
            if (!driver && (!Physics.Linecast(from, GTPlayer.Instance.headCollider.transform.position, out var hit,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || !IsPlayer(hit.collider.gameObject)))
                return false;
            float configuredDamage = entity.Number("bullet_damage", entity.Number("iMagnitude"));
            shots.FireShot(type.Value, from, from + direction * 80f, driver ? driver.transform : gun,
                (target, damage, point) =>
                {
                    var npc = target.GetComponentInParent<GNPC>();
                    if (npc) npc.TakeDamage(damage);
                    else Hurt(target.gameObject, damage);
                }, shots.ShotDamageMultiplier(type.Value, configuredDamage));
            return true;
        }

        internal static void MoveBarnaclePlayer(Vector3 delta)
        {
            var player = GTPlayer.Instance;
            if (!player) return;
            player.transform.position += delta;
            if (player.playerRigidBody && !player.playerRigidBody.isKinematic)
                player.playerRigidBody.linearVelocity = Vector3.zero;
        }

        internal static void Push(GameObject obj, Vector3 velocity)
        {
            var body = IsPlayer(obj) ? GTPlayer.Instance.playerRigidBody : obj.GetComponentInParent<Rigidbody>();
            if (!body || body.isKinematic || velocity.sqrMagnitude < .00001f) return;
            velocity = Vector3.ClampMagnitude(velocity, 20f);
            float missing = velocity.magnitude - Vector3.Dot(body.linearVelocity, velocity.normalized);
            if (missing > 0) body.AddForce(velocity.normalized * (missing * 12f), ForceMode.Acceleration);
        }

        internal static void Teleport(GameObject obj, Vector3 position, Quaternion rotation)
        {
            if (IsPlayer(obj)) GTPlayer.Instance.TeleportTo(position, rotation, false);
            else if (obj.GetComponentInParent<GNPC>() is GNPC npc && npc)
            {
                var agent = npc.GetComponent<NavMeshAgent>();
                if (agent && agent.isActiveAndEnabled && agent.Warp(position)) npc.transform.rotation = rotation;
                else npc.transform.SetPositionAndRotation(position, rotation);
            }
        }

        internal static GoldSrcLevelChange TryChangeLevel(GoldSrcActor exit)
        {
            var player = GTPlayer.Instance;
            var manager = MapManager.Instance;
            if (!player || manager?.CurrentMap is not GoldSrcRoom room) return GoldSrcLevelChange.Rejected;
            if (!manager.CanChangeMap) return GoldSrcLevelChange.Retry;
            return room.Travel(exit.Entity, player.transform.position, player.transform.rotation)
                ? GoldSrcLevelChange.Started : GoldSrcLevelChange.Rejected;
        }

        internal static void Gravity(GameObject obj, float scale)
        {
            if (!IsPlayer(obj) || MapManager.Instance.CurrentMap?.MapObjectParent == null ||
                !MapManager.Instance.CurrentMap.MapObjectParent.TryGetComponent<GameBindings>(out var map)) return;
            if (!map.changedGravity) map.previousGravity = Physics.gravity;
            map.changedGravity = true;
            Physics.gravity = map.previousGravity * Mathf.Clamp(scale, 0f, 4f);
        }

        private void OnDestroy()
        {
            ReleaseControl();
            ReleaseLadder();
            if (active == this) active = null;
            var volumes = Plugin.Instance?.allWaterVolumes;
            if (volumes != null)
                foreach (var volume in waterVolumes) volumes.Remove(volume);
            if (changedGravity) Physics.gravity = previousGravity;
        }

        private void OnDisable()
        {
            ReleaseControl();
            ReleaseLadder();
        }

        internal static bool HasPickup(string kind) => kind is "item_suit" or "item_healthkit" or "item_healthvial" or "item_battery" or "item_longjump" or
            "weapon_crowbar" or "ammo_9mmclip" or "ammo_glockclip" or "ammo_9mmAR" or "ammo_mp5clip" or "ammo_gaussclip" or
            "ammo_rpgclip" or "ammo_9mmbox" || WeaponSlot(kind) >= 0 ||
            kind.StartsWith("item_ammo", StringComparison.Ordinal) || kind.StartsWith("item_box_", StringComparison.Ordinal) ||
            kind.StartsWith("weapon_", StringComparison.Ordinal);

        internal static bool PlayerHasSuit => HEVSuit.Instance?.hevEquiped == true;

        internal static void AddPickupCollider(GameObject obj, string kind)
        {
            PickupTrigger.Attach(obj);
            var weapons = HEVSuit.Instance?.allHoldables;
            int slot = WeaponSlot(kind);
            GameObject reference = kind switch
            {
                "item_suit" => Plugin.Instance.LoadAsset<GameObject>("HEVSuitStationary_P"),
                "item_battery" => Plugin.Instance.BatteryPrefab,
                "item_longjump" => Plugin.Instance.LongJumpModel,
                "weapon_crowbar" => Plugin.Instance.CrowbarPrefab,
                _ => weapons != null && slot >= 0 && slot < weapons.Length && weapons[slot] ? weapons[slot].gameObject : null
            };
            PickupVisual.Attach(obj, reference, kind == "item_suit");
        }

        internal static bool Pickup(MapEntity entity, Transform origin, GameObject obj)
        {
            var suit = HEVSuit.Instance;
            if (!IsPlayer(obj) || suit == null) return false;
            string kind = entity.ClassName;
            switch (kind)
            {
                case "item_healthkit": return Charge(false, 15f, obj);
                case "item_healthvial": return Charge(false, 10f, obj);
                case "item_battery": return Charge(true, 15f, obj);
                case "item_ammo_pistol": return GiveAmmo(1, 20);
                case "item_ammo_pistol_large": return GiveAmmo(1, 100);
                case "item_ammo_smg1": return GiveAmmo(7, 45);
                case "item_ammo_smg1_large": return GiveAmmo(7, 225);
                case "item_ammo_ar2": return GiveAmmo(2, 20);
                case "item_ammo_ar2_large": return GiveAmmo(2, 100);
                case "item_ammo_ar2_altfire": return HLVRAmmo.Give(HLVRAmmoKind.AR2AltFire, 1) > 0;
                case "item_ammo_357": return HLVRAmmo.Give(HLVRAmmoKind.Magnum, 6) > 0;
                case "item_ammo_357_large": return HLVRAmmo.Give(HLVRAmmoKind.Magnum, 20) > 0;
                case "item_ammo_crossbow": return HLVRAmmo.Give(HLVRAmmoKind.Bolt, 6) > 0;
                case "item_ammo_smg1_grenade": return HLVRAmmo.Give(HLVRAmmoKind.SMG1Grenade, 1) > 0;
                case "item_rpg_round": return GiveAmmo(6, 1);
                case "item_box_buckshot": return HLVRAmmo.Give(HLVRAmmoKind.Buckshot, 20) > 0;
                case "item_suit":
                    if (!suit.hevEquiped)
                    {
                        suit.hevEquiped = true;
                        suit.PlayPredefinedSequence(entity.HasFlag(1) ? "logon_short" : "logon", true);
                    }
                    return true;
                case "item_longjump":
                    return Plugin.Instance.SpawnHEVLongJumpModule(origin.position, origin.rotation) != null;
                case "weapon_crowbar":
                    return Plugin.Instance.SpawnCrowbar(origin.position, origin.rotation) != null;
            }
            int slot = WeaponSlot(kind);
            var loadout = suit.allHoldables;
            if (slot >= 0)
            {
                if (loadout == null || slot >= loadout.Length || !loadout[slot]) return false;
                suit.SetHoldable(loadout[slot]);
                return true;
            }
            slot = kind switch
            {
                "ammo_9mmclip" or "ammo_glockclip" => 1,
                "ammo_9mmar" or "ammo_mp5clip" or "ammo_9mmbox" => 7,
                "ammo_gaussclip" => 5,
                "ammo_rpgclip" => 6,
                _ => -1
            };
            return loadout != null && slot >= 0 && slot < loadout.Length && loadout[slot] &&
                loadout[slot].TryGetComponent<GWeapon>(out var weapon) && weapon.AddMapAmmo(slot == 6 ? 1 : 20);

            bool GiveAmmo(int weaponSlot, int rounds)
            {
                var held = suit.allHoldables;
                if (held == null || weaponSlot < 0 || weaponSlot >= held.Length || !held[weaponSlot]) return true;
                return !held[weaponSlot].TryGetComponent<GWeapon>(out var weapon) || weapon.AddMapAmmo(rounds);
            }
        }

        internal static string WeaponKind(int slot) => slot switch
        {
            1 => "weapon_pistol",
            2 => "weapon_ar2",
            4 => "weapon_physcannon",
            6 => "weapon_rpg",
            7 => "weapon_smg1",
            11 => "weapon_shotgun",
            12 => "weapon_357",
            13 => "weapon_crossbow",
            14 => "weapon_crowbar",
            _ => ""
        };

        private static int WeaponSlot(string kind) => kind switch
        {
            "weapon_9mmhandgun" or "weapon_glock" or "weapon_pistol" => 1,
            "weapon_ar2" => 2,
            "weapon_gauss" => 5,
            "weapon_rpg" => 6,
            "weapon_mp5" or "weapon_9mmar" or "weapon_smg1" => 7,
            "weapon_shotgun" => 11,
            "weapon_357" or "weapon_python" => 12,
            "weapon_crossbow" => 13,
            "weapon_crowbar" => 14,
            "weapon_physcannon" or "weapon_physgun" => 4,
            _ => -1
        };
    }
}
