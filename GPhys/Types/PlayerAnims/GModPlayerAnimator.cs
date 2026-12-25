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
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types.Monster;
using GPhys.Types.Objects;
using UnityEngine;
using UnityEngine.XR;

namespace GPhys.Types.PlayerAnims
{
    // hev movement has no hands to track, so everyone else saw a gorilla statue sliding about. now it's a gmod player.
    // writes the same rig root and hand targets a headset would, so vanilla networking carries it and nobody needs gphys to see it.
    internal static class GModPlayerAnimator
    {
        internal static readonly GConsole.ConVar Enabled = new("gphys_player_anims", "1", "Garry's Mod player animations in HEV movement");

        internal static readonly GConsole.ConVar FullBody = new("gphys_player_anims_fullbody", "1", "Lean only the chest through the full body tracking IK. 0 tilts the whole player instead");

        private static GModPlayerAnimState state;
        private static readonly GModGorillaRetarget retarget = new();
        private static VRRig driving;
        private static GorillaIK ik;
        private static bool broken, wasReloading;
        private static Pose leftRest, rightRest;
        private static Quaternion headRotation;
        private static float weight, lastShot;
        private static GPhysHoldable held;
        private static GModHold hold = GModHold.Empty;
        private static GWeapon weapon;
        private static HLVRWeaponBase hlvr;
        private static Fists fists;
        private static Crowbar crowbar;
        private static readonly GModFistsView fistsView = new();
        private static int lastSwing;

        // the rig whose chest is ours right now. FullBodyChestPatch hands it to the game as if a body tracker said so.
        internal static GorillaIK ChestIK { get; private set; }

        // before PostTick turns the body, because the head hangs off it and would come along.
        internal static void BeforeTick(VRRig rig)
        {
            if (rig.headConstraint) headRotation = rig.headConstraint.rotation;
        }

        internal static void Apply(VRRig rig)
        {
            var suit = HEVSuit.Instance;
            if (!Wanted(rig, suit))
            {
                Stop();
                return;
            }
            if (driving != rig) Begin(rig);
            if (broken) return;

            var player = GTPlayer.Instance;
            var view = GorillaTagger.Instance.mainCamera.transform;
            float dt = Mathf.Min(Time.deltaTime, .1f);
            RefreshHold(suit.currentHoldable);

            Vector3 look = view.eulerAngles;
            var input = new GModPlayerAnimState.Input
            {
                velocity = suit.DesktopVelocity,
                eyeYaw = look.y,
                eyePitch = Mathf.DeltaAngle(0f, look.x),
                onGround = suit.DesktopGrounded,
                ducking = suit.DesktopCrouching,
                noclip = suit.noclip.GetInt() == 1,
                holdType = hold.type,
            };
            if (player.playerRigidBody && !input.noclip) input.velocity.y = player.playerRigidBody.linearVelocity.y;

            var vehicle = GPhysGorTag.Vehicle;
            if (vehicle && vehicle.seatTransform)
            {
                input.driving = true;
                input.onGround = true;
                input.velocity = Vector3.zero;
                input.eyeYaw = VehicleSeatPose.Frame(vehicle.seatTransform).rotation.eulerAngles.y;
                input.seat = vehicle.GetType().Name switch
                {
                    "Jalopy" or "ScoutCar" or "APC" => "drive_jeep",
                    "Airboat" => "drive_airboat",
                    _ => "sit_rollercoaster",
                };
                input.holdType = "";
            }
            else if (player.InWater && !input.onGround && !input.noclip)
            {
                input.swimming = true;
                input.velocity = player.playerRigidBody ? player.playerRigidBody.linearVelocity : input.velocity;
            }
            bool armed = held && !input.driving;

            state.Update(input, dt);
            if (armed) Gestures();
            state.Evaluate(out var steady, out var pose);

            float scale = rig.scaleFactor > 0f ? rig.scaleFactor : 1f;
            var grip = new GModGorillaRetarget.Grip
            {
                armed = armed,
                aims = hold.aims,
                twoHanded = hold.twoHanded,
                hasSupport = hold.hasSupport,
                support = new Pose((hold.support.position + (hold.pumps && hlvr ? Vector3.down * (hlvr.RackValue * hlvr.RackTravelWorld) : Vector3.zero)) * scale, hold.support.rotation),
                shoulder = hold.shoulder,
                reloading = weapon && weapon.IsReloading() || state.Reloading,
            };
            if (armed && fists && !HEVThirdPerson.Showing)
            {
                grip.eye = view.position;
                grip.hasView = fistsView.Evaluate(dt, Fov(view), out grip.viewArms);
            }
            weight = Mathf.MoveTowards(weight, 1f, dt / .25f);
            bool fullBody = FullBody.GetInt() != 0 && ik.bodyBone;
            if (!fullBody) ReleaseChest();
            retarget.Apply(new GModGorillaRetarget.Rig
            {
                root = rig.transform,
                leftUpperArm = ik.leftUpperArm,
                rightUpperArm = ik.rightUpperArm,
                leftTarget = rig.leftHand.rigTarget,
                rightTarget = rig.rightHand.rigTarget,
                headBodyOffset = rig.headBodyOffset,
                bodyBone = fullBody ? ik.bodyBone : null,
                bodyRest = ik.bodyInitialRot,
                scale = scale,
            }, steady, pose, Quaternion.Euler(0f, state.FeetYaw, 0f), view.rotation, grip, player.locomotionEnabledLayers, Mathf.SmoothStep(0f, 1f, weight), dt);
            rig.headConstraint.rotation = headRotation;
            if (fullBody) DriveChest();

            var empty = GModHold.EmptyHand(input.velocity, input.onGround && !input.ducking && !input.noclip);
            if (armed && fists) empty = GModHold.Fist;
            Fingers(rig, true, armed && hold.twoHanded ? hlvr ? hlvr.SupportCurl : FingerCurl.Cradle : empty);
            Fingers(rig, false, armed && !fists ? hold.aims ? FingerCurl.GunGrip : FingerCurl.Handle : empty);
        }

        private static Camera eyes;

        private static float Fov(Transform view)
        {
            if (!eyes || eyes.transform != view) eyes = view.GetComponent<Camera>();
            return eyes ? eyes.fieldOfView : 60f;
        }

        private static void DriveChest()
        {
            ChestIK = ik;
            // no smoothing on our own body, that's for other people's lag.
            ik.targetBodyRot = ik.lerpBodyRot = retarget.BodyRotation;
            ik.leftElbowDirection = ik.lerpLeftElbowDirection = retarget.LeftElbow;
            ik.rightElbowDirection = ik.lerpRightElbowDirection = retarget.RightElbow;
            if (ik.projectedBodyRotation) ik.projectedBodyRotation.localRotation = retarget.BodyRotation;
        }

        private static void ReleaseChest()
        {
            if (ChestIK)
            {
                bool tracked = ChestIK.usingUpdatedIK;
                ChestIK.ResetIKData();
                ChestIK.usingUpdatedIK = tracked;
            }
            ChestIK = null;
        }

        private static void Fingers(VRRig rig, bool left, FingerCurl curl)
        {
            HandPoser.Request(left, curl);
            // calcT is what gets sent.
            (left ? rig.leftThumb : rig.rightThumb).calcT = curl.thumb;
            (left ? rig.leftIndex : rig.rightIndex).calcT = curl.index;
            (left ? rig.leftMiddle : rig.rightMiddle).calcT = curl.middle;
        }

        private static bool Wanted(VRRig rig, HEVSuit suit)
        {
            if (broken || !suit || !suit.isActiveAndEnabled || !suit.isPCOrConsoleMode || Enabled.GetInt() == 0) return false;
            // real hands win.
            if (XRSettings.isDeviceActive || NpcPossession.Active || ChainsawMonster.IsMonster(rig) || !GTPlayer.Instance || !GorillaTagger.Instance?.mainCamera) return false;
            return rig.leftHand?.rigTarget && rig.rightHand?.rigTarget && rig.headConstraint;
        }

        private static void Begin(VRRig rig)
        {
            Stop();
            ik = rig.GetComponent<GorillaIK>();
            if (!Ready() || !ik || !ik.leftUpperArm || !ik.rightUpperArm)
            {
                broken = true;
                return;
            }
            driving = rig;
            leftRest = Local(rig.leftHand.rigTarget);
            rightRest = Local(rig.rightHand.rigTarget);
            weight = 0f;
            state.Reset();
            retarget.Reset();
        }

        private static bool Ready()
        {
            if (state != null) return true;
            try
            {
                using var packed = typeof(GModPlayerAnimator).Assembly.GetManifestResourceStream(GModPlayerAnimState.ResourceName);
                if (packed == null) throw new InvalidOperationException("the animations aren't in the dll");
                var library = GModPlayerAnimState.Load(packed);
                state = new GModPlayerAnimState(library);
                Log.Info($"[playeranims] {library.Sequences.Length} gmod sequences ready, stop standing there like a statue");
                return true;
            }
            catch (Exception e)
            {
                Log.Exception(e);
                return false;
            }
        }

        private static void Stop()
        {
            ReleaseChest();
            if (driving)
            {
                Restore(driving.leftHand?.rigTarget, leftRest);
                Restore(driving.rightHand?.rigTarget, rightRest);
            }
            driving = null;
            held = null;
            weapon = null;
            hlvr = null;
            fists = null;
            crowbar = null;
            hold = GModHold.Empty;
        }

        private static Pose Local(Transform t) => new(t.localPosition, t.localRotation);

        private static void Restore(Transform target, Pose pose)
        {
            if (target) target.SetLocalPositionAndRotation(pose.position, pose.rotation);
        }

        private static void RefreshHold(GPhysHoldable current)
        {
            if (current && !current.isHeld) current = null;
            if (current == held) return;
            held = current;
            weapon = held ? held.GetComponent<GWeapon>() : null;
            hlvr = held ? held.GetComponent<HLVRWeaponBase>() : null;
            fists = held ? held.GetComponent<Fists>() : null;
            crowbar = held ? held.GetComponent<Crowbar>() : null;
            lastSwing = fists ? fists.Swings : crowbar ? crowbar.Swings : 0;
            if (fists) fistsView.Deploy();
            hold = held ? FindHold(held) : GModHold.Empty;
            lastShot = weapon ? weapon.LastShotTime : 0f;
            wasReloading = false;
        }

        private static GModHold FindHold(GPhysHoldable holdable)
        {
            foreach (var behaviour in holdable.GetComponents<MonoBehaviour>())
                if (behaviour && GModHold.Known.TryGetValue(behaviour.GetType().Name, out var known)) return known;
            return GModHold.Unknown;
        }

        private static void Gestures()
        {
            if (fists)
            {
                if (fists.Swings != lastSwing)
                {
                    state.Punch(fists.RightHand);
                    fistsView.Punch(fists.ViewAnim);
                }
                lastSwing = fists.Swings;
                return;
            }
            if (crowbar)
            {
                if (crowbar.Swings != lastSwing) state.Attack(hold.type);
                lastSwing = crowbar.Swings;
                return;
            }
            bool shot = false, reload = false;
            if (weapon)
            {
                shot = weapon.LastShotTime > lastShot;
                lastShot = weapon.LastShotTime;
                bool reloading = weapon.IsReloading();
                reload = reloading && !wasReloading;
                wasReloading = reloading;
            }

            // only the hl2 guns say when they went off, the rest just get the click.
            if (!shot && !hlvr) shot = DesktopMouse.AttackPressed;
            if (shot) state.Attack(hold.type);
            else if (reload) state.Reload(hold.type);
        }
    }
}
