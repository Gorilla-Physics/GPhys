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
using UnityEngine;

namespace GPhys.Types.PlayerAnims
{
    // which gmod holdtype each of our guns pretends to be.
    internal sealed class GModHold
    {
        internal readonly string type;
        internal readonly bool aims, twoHanded;
        internal readonly bool hasSupport;
        internal readonly Pose support;   // the off hand's target seen from the right one
        internal Vector3 shoulder;        // moves both hands in the view, to get the stock where it belongs
        internal bool pumps;              // the off hand rides the pump
        internal Vector3 seat;            // how far the gun moves in the hand to fit the pose

        private static readonly FingerCurl Loose = new(.35f, .4f, .5f);
        internal static readonly FingerCurl Fist = new(.8f, .95f, 1f);

        // gmod runs with its fists shut and does everything else with loose hands.
        internal static FingerCurl EmptyHand(Vector3 velocity, bool running)
        {
            velocity.y = 0f;
            float t = running ? Mathf.InverseLerp(2.2f, 3.4f, velocity.magnitude) : 0f;
            return new FingerCurl(Mathf.Lerp(Loose.thumb, Fist.thumb, t), Mathf.Lerp(Loose.index, Fist.index, t), Mathf.Lerp(Loose.middle, Fist.middle, t));
        }

        private GModHold(string type, bool aims, bool twoHanded)
        {
            this.type = type;
            this.aims = aims;
            this.twoHanded = twoHanded;
        }

        // measured off HLVRWeaponBase.SupportHandPose by Tests/PlayerAnims. asking the gun would chase our own hand around.
        private GModHold(string type, Vector3 offHand, Vector3 offHandTurn) : this(type, true, true)
        {
            hasSupport = true;
            support = new Pose(offHand, Quaternion.Euler(offHandTurn));
        }

        internal static readonly GModHold Empty = new("", false, false);
        // somebody's custom gun. held like a pistol until it says otherwise.
        internal static readonly GModHold Unknown = new("_PISTOL", true, false);

        internal static readonly Dictionary<string, GModHold> Known = new()
        {
            { "ToolGun", new GModHold("_PISTOL", new Vector3(0.09f, 0.018f, 0.004f), new Vector3(0f, 0f, 0f)) { seat = new Vector3(.01f, -.04f, -.073f) } },
            { "Pistol", new GModHold("_PISTOL", new Vector3(0.09f, 0.018f, 0.004f), new Vector3(0f, 0f, 0f)) },
            { "Revolver", new GModHold("_REVOLVER", new Vector3(0.108f, 0.036f, -0.062f), new Vector3(15.2f, 0f, 0f)) },
            { "AR2", new GModHold("_AR2", new Vector3(0.143f, 0.219f, -0.029f), new Vector3(270f, 57.7f, 0f)) },
            { "SMG", new GModHold("_SMG1", new Vector3(0.109f, 0.198f, -0.052f), new Vector3(0f, 0f, 0f)) },
            { "Shotgun", new GModHold("_SHOTGUN", new Vector3(0.119f, 0.6f, 0.019f), new Vector3(270f, 70.7f, 0f)) },
            { "Crossbow", new GModHold("_CROSSBOW", new Vector3(0.136f, 0.352f, 0.006f), new Vector3(270f, 70.7f, 0f)) },
            { "SniperRifle", new GModHold("_AR2", new Vector3(0.149f, 0.325f, 0.019f), new Vector3(270f, 70.7f, 0f)) { shoulder = new Vector3(.05f, -.02f, -.12f), pumps = true } },
            { "RocketLauncher", new GModHold("_RPG", new Vector3(0.114f, 0.109f, -0.043f), new Vector3(356f, 0f, 0f)) },
            { "PortalGun", new GModHold("_PHYSGUN", true, true) },
            { "GravGun", new GModHold("_PHYSGUN", true, true) },
            { "PhysGun", new GModHold("_PHYSGUN", true, true) },
            { "DisplacerCannon", new GModHold("_PHYSGUN", true, true) },
            { "StasisCannon", new GModHold("_PHYSGUN", true, true) },
            { "Bugbait", new GModHold("_GRENADE", false, false) },
            { "Crowbar", new GModHold("_MELEE", false, false) },
            { "Fists", new GModHold("_FIST", false, false) },
        };
    }
}
