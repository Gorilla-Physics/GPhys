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

using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using GPhys.Types.Studio;
using UnityEngine;

namespace GPhys.Types.PlayerAnims
{
    // garry's mod's player animation state: CMultiPlayerAnimState (multiplayer_animstate.cpp) for the feet and aim,
    // gamemodes/base/gamemode/animations.lua for which activity plays, and the real m_anm.mdl sequences underneath.
    // everything is in the player's own space: +z is where the feet point, metres, hu * .019.
    internal sealed class GModPlayerAnimState
    {
        internal struct Input
        {
            public Vector3 velocity;       // world metres per second
            public float eyeYaw, eyePitch; // unity degrees, pitch is positive looking down
            public bool onGround, ducking, noclip, swimming, driving;
            public string holdType, seat;
        }

        internal struct HandPose
        {
            public Vector3 position;
            public Quaternion rotation;
        }

        // what the gorilla needs from the human skeleton.
        internal struct Result
        {
            public Quaternion chest;
            public Vector3 neck, leftShoulder, rightShoulder, leftElbow, rightElbow;
            public HandPose left, right;
            public Quaternion weapon;
        }

        private struct Playing
        {
            public int sequence;
            public float cycle, rate, start, fade;
        }

        private sealed class Gesture
        {
            public int sequence = -1;
            public float cycle, weight = 1f, target = 1f;
            public bool autoKill;
            public bool Active => sequence >= 0;
        }

        private enum Slot { Jump, Attack, Custom, Count }

        internal const string ResourceName = "GPhys.GModPlayerAnims";
        private const float HU = StudioAnimLibrary.HU;
        private const float MaxBodyYaw = 45f, FeetYawRate = 720f, FadeTurnDegrees = 60f;
        private const float RunSpeed = 150f * HU, MinSpeed = .5f * HU;
        // the ground check blinks on stairs. a real jump doesn't wait for this.
        private const float GroundGrace = .1f, JumpSpeed = 1.8f;

        internal static StudioAnimLibrary Load(Stream packed, bool wholeBody = false)
        {
            using var zip = new GZipStream(packed, CompressionMode.Decompress);
            using var raw = new MemoryStream();
            zip.CopyTo(raw);
            var lib = new StudioAnimLibrary(raw.ToArray());
            // nobody will ever see gmod's legs or fingers on a gorilla, so don't decode them.
            for (int i = 0; i < lib.Bones.Length && !wholeBody; i++)
            {
                string bone = lib.Bones[i].name;
                if (!bone.Contains("Thigh") && !bone.Contains("Calf") && !bone.Contains("Foot") && !bone.Contains("Toe") && !bone.Contains("Finger")) continue;
                foreach (var s in lib.Sequences) s.weights[i] = 0f;
            }
            return lib;
        }

        private readonly StudioAnimLibrary lib;
        private readonly StudioPose pose;
        private readonly float[] poseParameters;
        private readonly Vector3[] pos, modelPos;
        private readonly Quaternion[] q, modelRot;
        private readonly List<Playing> fading = new();
        private readonly Gesture[] gestures = new Gesture[(int)Slot.Count];
        private readonly int spine4, neck, leftArm, rightArm, leftForearm, rightForearm, leftHand, rightHand, weaponBone, moveX, moveY, aimYaw, aimPitch, verticalVelocity;
        private readonly Quaternion chestRest;

        private Playing main = new() { sequence = -1 };
        private string activity = "";
        private float time, goalFeetYaw, feetYaw, jumpStart, airTime;
        private bool started, jumping, airborne, wasOnGround = true, wasNoclipping;
        private Vector2 move;

        internal float FeetYaw => feetYaw;
        internal Vector3[] ModelPositions => modelPos;
        internal Quaternion[] ModelRotations => modelRot;
        internal string SequenceName => main.sequence >= 0 ? lib.Sequences[main.sequence].name : "";
        internal string Activity => activity;

        internal GModPlayerAnimState(StudioAnimLibrary library)
        {
            lib = library;
            poseParameters = new float[lib.PoseParams.Length];
            for (int i = 0; i < poseParameters.Length; i++) poseParameters[i] = lib.PoseToControl(i, 0f);
            pose = new StudioPose(lib, poseParameters);
            int n = lib.Bones.Length;
            pos = new Vector3[n]; modelPos = new Vector3[n];
            q = new Quaternion[n]; modelRot = new Quaternion[n];
            for (int i = 0; i < gestures.Length; i++) gestures[i] = new Gesture();
            spine4 = lib.LookupBone("ValveBiped.Bip01_Spine4");
            neck = lib.LookupBone("ValveBiped.Bip01_Neck1");
            leftArm = lib.LookupBone("ValveBiped.Bip01_L_UpperArm");
            rightArm = lib.LookupBone("ValveBiped.Bip01_R_UpperArm");
            leftForearm = lib.LookupBone("ValveBiped.Bip01_L_Forearm");
            rightForearm = lib.LookupBone("ValveBiped.Bip01_R_Forearm");
            leftHand = lib.LookupBone("ValveBiped.Bip01_L_Hand");
            rightHand = lib.LookupBone("ValveBiped.Bip01_R_Hand");
            weaponBone = lib.LookupBone("ValveBiped.Anim_Attachment_RH");
            moveX = lib.LookupPoseParameter("move_x");
            moveY = lib.LookupPoseParameter("move_y");
            aimYaw = lib.LookupPoseParameter("aim_yaw");
            aimPitch = lib.LookupPoseParameter("aim_pitch");
            verticalVelocity = lib.LookupPoseParameter("vertical_velocity");
            pose.InitPose(pos, q);
            ToModel();
            // the rest pose faces sideways and the animations don't, so square it up by the shoulders first.
            Vector3 across = modelPos[rightArm] - modelPos[leftArm];
            across.y = 0f;
            chestRest = Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(across, Vector3.up))) * ChestFrame();
        }

        internal void Reset()
        {
            main.sequence = -1;
            activity = "";
            fading.Clear();
            foreach (var g in gestures) g.sequence = -1;
            started = jumping = airborne = wasNoclipping = false;
            wasOnGround = true;
            move = Vector2.zero;
        }

        // PLAYERANIMEVENT_JUMP
        internal void Jump()
        {
            if (jumping && time - jumpStart < .25f) return;
            jumping = true;
            jumpStart = time;
            main.sequence = -1;
        }

        // PLAYERANIMEVENT_ATTACK_PRIMARY
        internal void Attack(string holdType) => Restart(Slot.Attack, "ACT_HL2MP_GESTURE_RANGE_ATTACK" + holdType);

        // gmod rolls a dice for which fist. ours should be the one you clicked.
        internal void Punch(bool right) => Restart(Slot.Attack, right ? "range_fists_r" : "range_fists_l");

        // PLAYERANIMEVENT_RELOAD. gmod has no reload for some guns, those just don't.
        internal void Reload(string holdType) => Restart(Slot.Attack, "ACT_HL2MP_GESTURE_RELOAD" + holdType);

        // the left hand is off with a magazine for the middle of these.
        internal bool Reloading
        {
            get
            {
                var g = gestures[(int)Slot.Attack];
                return g.Active && g.cycle < .8f && lib.Sequences[g.sequence].activity.StartsWith("ACT_HL2MP_GESTURE_RELOAD");
            }
        }

        private void Restart(Slot slot, string act, bool autoKill = true)
        {
            int s = lib.LookupSequence(act);
            if (s < 0) s = lib.SelectWeightedSequence(act);
            if (s < 0) return;
            var g = gestures[(int)slot];
            g.sequence = s;
            g.cycle = 0f;
            g.autoKill = autoKill;
            g.weight = autoKill ? 1f : 0f;
            g.target = 1f;
        }

        // gm:CalcMainActivity
        private string CalcMainActivity(in Input input, float speed)
        {
            if (input.onGround && !wasOnGround && !input.noclip) Restart(Slot.Jump, "ACT_LAND");

            if (input.noclip != wasNoclipping)
            {
                if (input.noclip) Restart(Slot.Custom, "ACT_GMOD_NOCLIP_LAYER", false);
                else gestures[(int)Slot.Custom].target = 0f;
            }
            wasOnGround = input.onGround;
            wasNoclipping = input.noclip;

            string hold = input.holdType;
            if (input.noclip)
            {
                jumping = false;
                return "ACT_HL2MP_IDLE" + hold;
            }
            if (input.driving) return input.seat;
            if (HandleJumping(input, speed)) return hold.Length == 0 ? "ACT_HL2MP_JUMP_SLAM" : "ACT_HL2MP_JUMP" + hold;
            if (input.swimming) return "ACT_HL2MP_SWIM" + hold;
            if (input.ducking) return (speed > MinSpeed ? "ACT_HL2MP_WALK_CROUCH" : "ACT_HL2MP_IDLE_CROUCH") + hold;
            if (speed > RunSpeed) return "ACT_HL2MP_RUN" + hold;
            if (speed > MinSpeed) return "ACT_HL2MP_WALK" + hold;
            return "ACT_HL2MP_IDLE" + hold;
        }

        // gm:HandlePlayerJumping. airwalk off ledges until we stop moving sideways, then it's the jump.
        private bool HandleJumping(in Input input, float speed)
        {
            if (!jumping && !input.onGround && !input.swimming && speed < MinSpeed)
            {
                jumping = true;
                jumpStart = time;
            }
            if (jumping && (input.swimming || time - jumpStart > .2f && input.onGround)) jumping = false;
            return jumping;
        }

        // CMultiPlayerAnimState::ComputePoseParam_AimYaw
        private void ComputeAim(in Input input, bool moving, float dt)
        {
            if (!started || input.driving)
            {
                goalFeetYaw = feetYaw = input.eyeYaw;
                started = true;
            }
            else if (moving || jumping || input.noclip || input.swimming) goalFeetYaw = input.eyeYaw;
            else
            {
                float off = Mathf.DeltaAngle(input.eyeYaw, goalFeetYaw);
                if (Mathf.Abs(off) > MaxBodyYaw) goalFeetYaw -= MaxBodyYaw * Mathf.Sign(off);
                off = Mathf.DeltaAngle(input.eyeYaw, goalFeetYaw);
                if (Mathf.Abs(off) > MaxBodyYaw) goalFeetYaw = input.eyeYaw + MaxBodyYaw * Mathf.Sign(off);
            }

            // ConvergeYawAngles
            float delta = Mathf.DeltaAngle(feetYaw, goalFeetYaw);
            float step = FeetYawRate * dt * Mathf.Clamp(Mathf.Abs(delta) / FadeTurnDegrees, .01f, 1f);
            feetYaw = Mathf.Repeat(Mathf.Abs(delta) < step ? goalFeetYaw : feetYaw + step * Mathf.Sign(delta), 360f);

            Set(aimYaw, StudioAnimLibrary.YawToUnity(Mathf.DeltaAngle(feetYaw, input.eyeYaw)));
            Set(aimPitch, input.eyePitch);
        }

        private void Set(int parameter, float value)
        {
            if (parameter >= 0) poseParameters[parameter] = lib.PoseToControl(parameter, value);
        }

        private void SetSequence(string act)
        {
            if (main.sequence >= 0 && act == activity) return;
            int next = lib.LookupSequence(act);
            if (next < 0) next = lib.SelectWeightedSequence(act);
            if (next < 0) return;
            bool stride = Strides(act) && Strides(activity) && main.sequence >= 0;
            float fade = lib.Sequences[next].fadeIn > 0f ? lib.Sequences[next].fadeIn : .2f;
            activity = act;
            var last = previous;
            if (last.sequence >= 0)
            {
                last.start = time;
                last.fade = fade;
                fading.Add(last);
                if (fading.Count > 4) fading.RemoveAt(0);
            }
            // walk to run keeps its foot (well, knuckle) phase.
            main = new Playing { sequence = next, cycle = stride ? last.cycle : 0f, rate = 1f };
        }

        private Playing previous = new() { sequence = -1 };
        private static bool Strides(string act) => act.StartsWith("ACT_HL2MP_WALK") || act.StartsWith("ACT_HL2MP_RUN");

        internal void Update(in Input world, float dt)
        {
            time += dt;
            var input = world;
            input.holdType ??= "";
            airTime = input.onGround ? 0f : airTime + dt;
            if (input.onGround && !(jumping && time - jumpStart < .2f)) airborne = false;
            else if (jumping || airTime > GroundGrace) airborne = true;
            if (!input.onGround && !jumping && !input.noclip && !input.swimming && !input.driving && input.velocity.y > JumpSpeed) Jump();
            input.onGround = !airborne;

            float speed = new Vector2(input.velocity.x, input.velocity.z).magnitude;
            string act = CalcMainActivity(input, speed);
            SetSequence(act);
            ComputeAim(input, speed > MinSpeed, dt);

            Vector3 local = Quaternion.Euler(0f, -input.eyeYaw, 0f) * new Vector3(input.velocity.x, 0f, input.velocity.z);
            Vector2 wish = speed > MinSpeed ? new Vector2(local.x, local.z) / speed : Vector2.zero;
            move = Vector2.Lerp(move, wish, 1f - Mathf.Exp(-14f * dt));
            Set(moveX, move.y);
            Set(moveY, move.x);
            Set(verticalVelocity, Mathf.Clamp(input.velocity.y * .2f, -1f, 1f));

            // gm:UpdateAnimation
            if (main.sequence >= 0)
            {
                var s = lib.Sequences[main.sequence];
                float ground = wish == Vector2.zero ? 0f : lib.GroundSpeed(s, poseParameters);
                float rate = speed > .2f * HU && ground > .01f ? Mathf.Min(speed / ground, 2f) : 1f;
                if (input.swimming) rate = Mathf.Max(rate, .5f);
                main.rate = rate;
                Advance(ref main, dt);
            }
            previous = main;

            for (int i = fading.Count - 1; i >= 0; i--)
            {
                var f = fading[i];
                if (time - f.start >= f.fade)
                {
                    fading.RemoveRange(0, i + 1);
                    break;
                }
                Advance(ref f, dt);
                fading[i] = f;
            }
            foreach (var g in gestures)
            {
                if (!g.Active) continue;
                var s = lib.Sequences[g.sequence];
                g.cycle += dt * lib.CyclesPerSecond(s, poseParameters);
                if (g.autoKill)
                {
                    if (g.cycle >= 1f) g.sequence = -1;
                    continue;
                }
                g.cycle -= Mathf.Floor(g.cycle);
                g.weight = Mathf.MoveTowards(g.weight, g.target, dt / .3f);
                if (g.weight <= 0f && g.target <= 0f) g.sequence = -1;
            }
        }

        private void Advance(ref Playing p, float dt)
        {
            var s = lib.Sequences[p.sequence];
            p.cycle += dt * lib.CyclesPerSecond(s, poseParameters) * p.rate;
            p.cycle = (s.flags & StudioAnimLibrary.Looping) != 0 ? p.cycle - Mathf.Floor(p.cycle) : Mathf.Clamp01(p.cycle);
        }

        // steady is the same frame without the gestures, so the aim fix can't iron out the recoil.
        internal void Evaluate(out Result steady, out Result final)
        {
            pose.InitPose(pos, q);
            float w = 1f;
            foreach (var f in fading)
            {
                pose.AccumulatePose(pos, q, f.sequence, f.cycle, w, time);
                w = StudioMath.SimpleSpline(Mathf.Clamp01((time - f.start) / f.fade));
            }
            if (main.sequence >= 0) pose.AccumulatePose(pos, q, main.sequence, main.cycle, w, time);
            pose.CalcAutoplaySequences(pos, q, time);
            steady = Read();
            bool any = false;
            foreach (var g in gestures)
            {
                if (!g.Active || g.weight <= 0f) continue;
                pose.AccumulatePose(pos, q, g.sequence, g.cycle, g.weight, time);
                any = true;
            }
            final = any ? Read() : steady;
        }

        private Result Read()
        {
            ToModel();
            return new Result
            {
                chest = ChestFrame() * Quaternion.Inverse(chestRest),
                neck = modelPos[neck],
                leftShoulder = modelPos[leftArm],
                rightShoulder = modelPos[rightArm],
                leftElbow = modelPos[leftForearm],
                rightElbow = modelPos[rightForearm],
                left = new HandPose { position = modelPos[leftHand], rotation = modelRot[leftHand] * LeftPalm },
                right = new HandPose { position = modelPos[rightHand], rotation = modelRot[rightHand] * RightPalm },
                weapon = modelRot[weaponBone] * WeaponForward,
            };
        }

        // valvebiped hands: fingers +x, palm -y, thumb +z on the left and -z on the right.
        // gorilla hands (GorillaHand.Grip): fingers +y, thumb +z, palm +x on the right and -x on the left.
        internal static readonly Quaternion LeftPalm = Quaternion.LookRotation(Vector3.up, Vector3.forward);
        internal static readonly Quaternion RightPalm = Quaternion.LookRotation(Vector3.down, Vector3.forward);

        // the anim_attachment_RH attachment: its bone's z is down the barrel and y is up.
        private static readonly Quaternion WeaponForward = Quaternion.LookRotation(Vector3.up, Vector3.left);

        private Quaternion ChestFrame() => modelRot[spine4];

        private void ToModel()
        {
            for (int i = 0; i < pos.Length; i++)
            {
                int parent = lib.Bones[i].parent;
                modelPos[i] = parent < 0 ? pos[i] : modelPos[parent] + modelRot[parent] * pos[i];
                modelRot[i] = parent < 0 ? q[i] : modelRot[parent] * q[i];
            }
        }
    }
}
