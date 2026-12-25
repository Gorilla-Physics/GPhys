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

using UnityEngine;

namespace GPhys.Types.PlayerAnims
{
    // weapon_fists' viewmodel. in gmod your own fists are a separate pair of arms glued to your eyes, here your real ones go where those would be.
    internal sealed class GModFistsView
    {
        internal struct Pose
        {
            internal WeaponSelectPack.Arm left, right;
        }

        // SWEP.ViewModelFOV, which source means as the width of a 4:3 screen. unity counts the height.
        private const float ViewModelFOV = 54f;
        private static readonly float ViewModelTan = Mathf.Tan(ViewModelFOV * .5f * Mathf.Deg2Rad) * .75f;
        private const float Fade = .1f;

        private WeaponSelectPack.ArmTrack track;
        private bool looping;
        private float time, rate, fade;
        private Pose from, last;
        private bool hasLast;

        // Deploy, at sv_defaultdeployspeed.
        internal void Deploy()
        {
            hasLast = false;
            Play("fists_draw", 4f, false);
        }

        internal void Punch(string anim) => Play(anim, 1f, false);

        private void Play(string name, float playbackRate, bool loop)
        {
            track = WeaponSelectPack.Arms(name);
            (time, rate, looping) = (0f, playbackRate, loop);
            from = last;
            fade = hasLast ? Fade : 0f;
        }

        // positions come out relative to the camera, spread to match its fov so they sit on the same bit of the screen as in gmod.
        internal bool Evaluate(float dt, float verticalFov, out Pose pose)
        {
            pose = default;
            if (track == null) return false;
            time += dt * rate;
            // UpdateNextIdle
            if (time > track.Duration)
            {
                if (looping) time %= track.Duration;
                else Play(Random.Range(0, 2) == 0 ? "fists_idle_01" : "fists_idle_02", 1f, true);
                if (track == null) return false;
            }
            float f = time * track.fps;
            int a = Mathf.Min((int)f, track.arms.Length / 2 - 1), b = Mathf.Min(a + 1, track.arms.Length / 2 - 1);
            float t = f - a;
            pose.left = Mix(track.arms[a * 2], track.arms[b * 2], t);
            pose.right = Mix(track.arms[a * 2 + 1], track.arms[b * 2 + 1], t);
            if (fade > 0f)
            {
                fade -= dt;
                float k = Mathf.SmoothStep(0f, 1f, 1f - fade / Fade);
                pose.left = Mix(from.left, pose.left, k);
                pose.right = Mix(from.right, pose.right, k);
            }
            last = pose;
            hasLast = true;

            float spread = Mathf.Clamp(Mathf.Tan(verticalFov * .5f * Mathf.Deg2Rad) / ViewModelTan, 1f, 2f);
            pose.left = Spread(pose.left, spread);
            pose.right = Spread(pose.right, spread);
            return true;
        }

        private static WeaponSelectPack.Arm Mix(in WeaponSelectPack.Arm a, in WeaponSelectPack.Arm b, float t) => new()
        {
            hand = Vector3.Lerp(a.hand, b.hand, t),
            rotation = Quaternion.Slerp(a.rotation, b.rotation, t),
        };

        private static WeaponSelectPack.Arm Spread(WeaponSelectPack.Arm arm, float k)
        {
            arm.hand.Scale(new Vector3(k, k, 1f));
            return arm;
        }
    }
}
