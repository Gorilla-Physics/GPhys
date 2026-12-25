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

namespace GPhys.Types
{
    public struct FingerCurl
    {
        public float thumb, index, middle;

        public FingerCurl(float thumb, float index, float middle)
        {
            this.thumb = thumb;
            this.index = index;
            this.middle = middle;
        }

        public float this[int finger] => finger == 0 ? thumb : finger == 1 ? index : middle;

        public static FingerCurl Max(FingerCurl a, FingerCurl b) =>
            new FingerCurl(Mathf.Max(a.thumb, b.thumb), Mathf.Max(a.index, b.index), Mathf.Max(a.middle, b.middle));

        public static readonly FingerCurl GunGrip = new FingerCurl(.7f, .3f, .85f);
        public static readonly FingerCurl Handle = new FingerCurl(.75f, .8f, .8f);
        public static readonly FingerCurl CupHand = new FingerCurl(.6f, .75f, .75f);
        public static readonly FingerCurl Cradle = new FingerCurl(.55f, .6f, .65f);
        public static readonly FingerCurl Slide = new FingerCurl(.6f, .7f, .7f);
        public static readonly FingerCurl Pinch = new FingerCurl(.7f, .65f, .45f);
        public static readonly FingerCurl Magazine = new FingerCurl(.65f, .7f, .8f);
        public static readonly FingerCurl Speedloader = new FingerCurl(.55f, .55f, .55f);
        public static readonly FingerCurl Grenade = new FingerCurl(.75f, .8f, .8f);
    }

    public enum GripStyle
    {
        Vertical,
        Cup,
        Under,
        Over,
    }

    public struct HandRest
    {
        public GripStyle style;
        public string at;
        public Vector3 offset;
        public FingerCurl curl;
        public Vector3 turn;

        public HandRest(GripStyle style, string at, Vector3 offset, FingerCurl curl, Vector3 turn = default)
        {
            this.style = style;
            this.at = at;
            this.offset = offset;
            this.curl = curl;
            this.turn = turn;
        }
    }

    internal static class GorillaHand
    {
        private static readonly Vector3 GripCentreRight = new Vector3(.046f, .095f, .015f);

        internal static Vector3 GripCentre(bool left) =>
            left ? new Vector3(-GripCentreRight.x, GripCentreRight.y, GripCentreRight.z) : GripCentreRight;

        internal static Pose Grip(bool left, Vector3 centre, Vector3 thumb, Vector3 palm, float scale)
        {
            Vector3 z = thumb.normalized;
            Vector3 x = Vector3.ProjectOnPlane(left ? -palm : palm, z);
            if (x.sqrMagnitude < 1e-6f) x = Vector3.ProjectOnPlane(Vector3.up, z);
            x.Normalize();
            var rotation = Quaternion.LookRotation(z, Vector3.Cross(z, x));
            return new Pose(centre - rotation * (GripCentre(left) * scale), rotation);
        }

        internal static void Axes(GripStyle style, Vector3 forward, Vector3 up, Vector3 right, out Vector3 thumb, out Vector3 palm)
        {
            switch (style)
            {
                case GripStyle.Under: thumb = forward; palm = (up + right * .35f).normalized; break;
                case GripStyle.Over: thumb = -forward; palm = (-up + right * .25f).normalized; break;
                default: thumb = up; palm = right; break;
            }
        }
    }

    internal static class HandPoser
    {
        private static readonly FingerCurl[] wanted = new FingerCurl[2];
        private static readonly int[] requestedFrame = { -10, -10 };
        private static readonly float[] weight = new float[2];
        private static readonly int[] weighedFrame = { -1, -1 };

        internal static void Request(bool left, FingerCurl curl)
        {
            int i = left ? 0 : 1;
            int frame = Time.frameCount;
            wanted[i] = requestedFrame[i] == frame ? FingerCurl.Max(wanted[i], curl) : curl;
            requestedFrame[i] = frame;
        }

        internal static bool Requested(bool left) => Time.frameCount - requestedFrame[left ? 0 : 1] <= 1;

        internal static float Weight(bool left)
        {
            int i = left ? 0 : 1;
            if (weighedFrame[i] != Time.frameCount)
            {
                weighedFrame[i] = Time.frameCount;
                weight[i] = Mathf.MoveTowards(weight[i], Requested(left) ? 1f : 0f, Time.unscaledDeltaTime / (Requested(left) ? .08f : .15f));
            }
            return weight[i];
        }

        internal static float Curl(bool left, int finger, float controller)
        {
            float w = Weight(left);
            if (w <= 0f) return controller;
            float held = Mathf.Max(controller, wanted[left ? 0 : 1][finger]);
            return Mathf.Lerp(controller, held, w);
        }

        internal static void Bend(Transform bone, Quaternion open, Quaternion closed, float t)
        {
            if (bone) bone.localRotation = Quaternion.Lerp(open, closed, t);
        }
    }
}
