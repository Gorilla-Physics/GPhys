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

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private static Logic MagnussonLogic(string kind) => kind switch
        {
            "weapon_striderbuster" => new Buster(),
            "info_radar_target" => new RadarTarget(),
            "game_weapon_manager" => new WeaponManager(),
            _ => null
        };

        // episodic/weapon_striderbuster.cpp. the teleporter's trigger notices it leaving, spins up and makes a new one,
        // so all this has to do is be a real thing you can carry away.
        internal sealed class Buster : Logic
        {
            private const uint Frozen = 8, NotManaged = 0x800000;
            private SourceBuster bomb;
            private GameObject shell;
            internal bool Works => bomb != null && Alive;

            internal override void Activate()
            {
                var old = Actor.Object;
                bomb = SourceBuster.Spawn(Pose.position, Pose.rotation, Number("dud") != 0f, !HasFlag(NotManaged), Map, Say, Finish);
                if (bomb == null)
                {
                    Log.Warn($"[Source] {Keys.Get("targetname")} has no strider buster to spawn, it stays a prop.");
                    return;
                }
                shell = old;
                Actor.Object = bomb.Object;
                old.SetActive(false);
                Map.visualGeometry?.Ambient.Track(bomb.Object);
                if (!bomb.Object.TryGetComponent<Rigidbody>(out var body)) return;
                body.isKinematic = HasFlag(Frozen);
                Map.WaterPhysics?.Configure(body, Actor.Entity);
                Map.FilterContacts(bomb.Object, SourceMask.Physics, Actor);
                Map.RegisterPhysicsObject?.Invoke(body);
                Map.ConfigureRest(Actor, body);
            }

            private void Say(string output)
            {
                if (Alive) Fire(output);
            }

            private void Finish()
            {
                if (!Actor.Removed) Map.RemoveActor(Actor, null);
            }

            internal override void Removed()
            {
                if (shell) Destroy(shell);
                // same story as the cars. kill already got it, a level change didn't.
                if (bomb?.Object) Destroy(bomb.Object);
                bomb = null;
            }
        }

        // vehicle_jeep_episodic.cpp CRadarTarget.
        internal sealed class RadarTarget : Logic, IRadarTrackable
        {
            private bool off, sticky;
            private float radius;

            public Vector3 Position => Pose.position;
            public RadarContact Contact => off || !Alive ? RadarContact.None : (RadarContact)(int)Number("type");
            public float Reach => radius < 0f ? -1f : radius * SourceBsp.Units;
            public GameObject GameObject => Alive ? Actor.Object : null;
            // once it's been seen it never goes away again.
            public void Spotted() { if (sticky) radius = -1f; }

            internal override void Spawn()
            {
                off = Number("StartDisabled") != 0f;
                sticky = (int)Number("mode") == 1;
                radius = Number("radius");
            }

            internal override void Activate() => RadarSystem.RegisterTarget(this);
            internal override void Removed() => RadarSystem.UnregisterTarget(this);

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input is not ("enable" or "disable")) return false;
                off = input == "disable";
                return true;
            }
        }

        // gameweaponmanager.cpp, the half that sweeps up busters. nothing else in here leaves its guns on the floor as map entities.
        internal sealed class WeaponManager : Logic
        {
            private const float Tidy = 2f, Near = 30f * 12f;
            private int most;
            private float next;

            internal override void Spawn() => most = (int)Number("maxpieces");

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input == "setmaxpieces")
                {
                    if (TryNumber(parameter, out float pieces)) most = (int)pieces;
                    return true;
                }
                return input == "setammomodifier";
            }

            internal override void Tick()
            {
                if (Time.time < next) return;
                next = Time.time + Tidy;
                if (!Keys.Get("weaponname").Equals("weapon_striderbuster", StringComparison.OrdinalIgnoreCase)) return;
                var litter = SourceBuster.Litter();
                int extra = litter.Count - most;
                foreach (var item in litter)
                {
                    if (extra <= 0) break;
                    if (Watching(item.transform.position)) continue;
                    extra--;
                    if (Map.ActorOf(item) is { } actor) Map.RemoveActor(actor, null);
                    else Destroy(item);
                }
            }

            // never while you're looking at it from close by.
            private bool Watching(Vector3 at)
            {
                var eye = Camera.main;
                if (!eye || !Map.InPlayerPvs(at)) return false;
                Vector3 way = at - eye.transform.position;
                return way.magnitude <= Near * SourceBsp.Units && Vector3.Dot(eye.transform.forward, way.normalized) > Mathf.Cos(eye.fieldOfView * .5f * Mathf.Deg2Rad);
            }
        }
    }
}
