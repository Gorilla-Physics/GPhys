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
using System.Globalization;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    // CFuncTrackTrain and CPathTrack, minus the buttons gordon presses to drive one.
    internal sealed partial class SourceEntityIO
    {
        internal sealed class TrainFx
        {
            internal Actor Actor, Track;
            internal float Speed, OldSpeed, TopSpeed, WantedSpeed, ForwardScale = 1f;
            internal float Length, Height, Accel, Decel;
            internal int Turning, Blending;
            internal bool Forward = true, Easing, Running, Started;
            internal AudioClip MoveClip, StartClip, StopClip;
            internal AudioSource Rumble;
        }

        private const uint TrainNoPitch = 1, TrainNoControl = 2, TrainPassable = 8, TrainFixed = 16, TrainOwnPitch = 256;
        private const uint PathClosed = 1, PathAltReverse = 4, PathFreesTrain = 8, PathTeleports = 16;
        private const uint PathOnAlternate = 0x8000;
        private readonly List<TrainFx> trains = new();
        private readonly Dictionary<Actor, (Actor Next, Actor Previous, Actor Alternate)> trackLinks = new();
        private readonly HashSet<Actor> knownTracks = new();
        private readonly HashSet<Actor> closedTracks = new();
        private readonly HashSet<Actor> alternateTracks = new();
        internal IReadOnlyList<TrainFx> Trains => trains;

        private static bool IsPathTrack(Actor actor) => actor?.Entity.Kind is "path_track" or "env_portal_path_track";

        private void BindTracks()
        {
            foreach (var actor in actors)
            {
                if (!IsPathTrack(actor) || actor.TemplateOnly) continue;
                // only the first time, somebody may have flipped the switches since.
                if (knownTracks.Add(actor))
                {
                    if (actor.Entity.HasFlag(PathClosed)) closedTracks.Add(actor);
                    if (actor.Entity.HasFlag(PathOnAlternate)) alternateTracks.Add(actor);
                }
                var next = Named("target");
                var alternate = Named("altpath");
                var links = trackLinks.GetValueOrDefault(actor);
                trackLinks[actor] = (next, links.Previous, alternate);
                if (next != null) SetPrevious(next);
                if (alternate != null) SetPrevious(alternate);

                Actor Named(string key)
                {
                    var found = Find(actor.Entity.Keys.Get(key));
                    return IsPathTrack(found) && found != actor ? found : null;
                }

                void SetPrevious(Actor other)
                {
                    var theirs = trackLinks.GetValueOrDefault(other);
                    // the other line of a junction already points here. it stays the way back.
                    if (theirs.Previous != null && trackLinks.GetValueOrDefault(theirs.Previous).Alternate == other) return;
                    trackLinks[other] = (theirs.Next, actor, theirs.Alternate);
                }
            }
        }

        private Actor NextTrack(Actor track, bool forward)
        {
            if (track == null) return null;
            var links = trackLinks.GetValueOrDefault(track);
            bool alternate = links.Alternate != null && alternateTracks.Contains(track) && track.Entity.HasFlag(PathAltReverse) != forward;
            return alternate ? links.Alternate : forward ? links.Next : links.Previous;
        }

        private Actor OpenTrack(Actor track, bool forward) =>
            NextTrack(track, forward) is { Removed: false } next && next.Object && !closedTracks.Contains(next) ? next : null;

        private void PlaceTrain(Actor actor)
        {
            var track = Find(actor.Entity.Keys.Get("target"));
            if (!IsPathTrack(track) || trains.Exists(other => other.Actor == actor)) return;
            var keys = actor.Entity.Keys;
            var train = new TrainFx
            {
                // "startspeed" is the top speed and "speed" is what it starts with. valve named them, not me.
                Actor = actor, Track = track, Speed = keys.Number("speed"), TopSpeed = keys.Number("startspeed"),
                Length = keys.Number("wheels") * SourceBsp.Units, Height = keys.Number("height") * SourceBsp.Units,
                Accel = keys.Number("ManualAccelSpeed"), Decel = keys.Number("ManualDecelSpeed"),
                Turning = (int)keys.Number("orientationtype", 1), Blending = (int)keys.Number("velocitytype")
            };
            if (train.TopSpeed == 0f) train.TopSpeed = train.Speed == 0f ? 100f : train.Speed;
            var pose = actor.Object.transform;
            pose.position = track.Object.transform.position + Vector3.up * train.Height;
            if (!actor.Entity.HasFlag(TrainFixed)) FaceAlong(train, LookAhead(train, track.Object.transform.position, train.Length) - track.Object.transform.position);
            actor.Home = pose.localPosition;
            actor.Track = track;
            if (actor.Entity.HasFlag(TrainPassable))
                foreach (var collider in actor.Object.GetComponents<Collider>()) collider.enabled = false;
            trains.Add(train);
        }

        // trains that showed up after the map did still need to be put on the rails.
        private void JoinTracks(IReadOnlyCollection<Actor> joining)
        {
            bool any = false;
            foreach (var actor in joining) any |= IsTrackTrain(actor.Entity.Kind) || IsPathTrack(actor);
            if (!any) return;
            BindTracks();
            foreach (var actor in joining)
                if (!actor.TemplateOnly && IsTrackTrain(actor.Entity.Kind)) PlaceTrain(actor);
        }

        private void StartTrains()
        {
            JoinTracks(actors);
            foreach (var train in trains.ToArray())
            {
                if (train.Actor.Removed || train.Started) continue;
                train.Started = true;
                train.MoveClip = Clip("MoveSound");
                train.StartClip = Clip("StartSound");
                train.StopClip = Clip("StopSound");
                ArriveAt(train, train.Track);
                if (train.Speed != 0f) train.Running = true;

                AudioClip Clip(string key) => train.Actor.Entity.Keys.Get(key) is { Length: > 0 } name ? loadSound?.Invoke(name) : null;
            }
        }

        private bool TrainInput(Actor actor, string input, string parameter)
        {
            if (IsPathTrack(actor)) return TrackInput(actor, input);
            if (!IsTrackTrain(actor.Entity.Kind) || trains.Find(other => other.Actor == actor) is not { } train) return false;
            TryNumber(parameter, out float number);
            switch (input)
            {
                case "stop": StopTrain(train); return true;
                case "startforward":
                    train.Forward = true;
                    SetTrainSpeed(train, train.TopSpeed);
                    return true;
                case "startbackward":
                    train.Forward = false;
                    SetTrainSpeed(train, train.TopSpeed);
                    return true;
                case "toggle": SetTrainSpeed(train, train.Speed == 0f ? train.TopSpeed : 0f); return true;
                case "resume":
                    train.Speed = train.OldSpeed;
                    RunTrain(train);
                    return true;
                case "reverse":
                    train.Forward = !train.Forward;
                    SetTrainSpeed(train, train.Speed);
                    return true;
                case "setspeed": SetTrainSpeed(train, train.TopSpeed * Mathf.Clamp01(number)); return true;
                case "setspeedreal": SetTrainSpeed(train, Mathf.Clamp(number, 0f, train.TopSpeed)); return true;
                case "setspeeddir": case "setspeeddiraccel":
                    train.Forward = number >= 0f;
                    SetTrainSpeed(train, train.TopSpeed * Mathf.Clamp01(Mathf.Abs(number)), input == "setspeeddiraccel");
                    return true;
                case "setspeedforwardmodifier":
                    train.ForwardScale = Mathf.Clamp01(Mathf.Abs(number));
                    SetTrainSpeed(train, train.WantedSpeed, true);
                    return true;
                case "teleporttopathtrack":
                    if (Find(parameter) is { } track && IsPathTrack(track))
                    {
                        TeleportTrain(train, track);
                        train.Track = track;
                    }
                    return true;
            }
            return false;
        }

        private bool TrackInput(Actor track, string input)
        {
            switch (input)
            {
                case "enablepath": closedTracks.Remove(track); break;
                case "disablepath": closedTracks.Add(track); break;
                case "togglepath": if (!closedTracks.Remove(track)) closedTracks.Add(track); break;
                case "enablealternatepath": alternateTracks.Add(track); break;
                case "disablealternatepath": alternateTracks.Remove(track); break;
                case "togglealternatepath": if (!alternateTracks.Remove(track)) alternateTracks.Add(track); break;
            }
            // aircraft read the same tracks through PathTrack, so it gets to hear this too.
            return false;
        }

        private void SetTrainSpeed(TrainFx train, float speed, bool ease = false)
        {
            train.WantedSpeed = speed = Mathf.Abs(speed);
            if (train.Forward) speed *= train.ForwardScale;
            train.Easing = ease;
            if (ease)
            {
                train.OldSpeed = speed;
                if (!train.Running && speed > 0f) RunTrain(train);
                return;
            }
            float before = train.Speed;
            train.Speed = speed;
            if (speed == 0f) { if (before != 0f) StopTrain(train); }
            else if (!train.Running) RunTrain(train);
        }

        private void RunTrain(TrainFx train)
        {
            train.Running = true;
            Fire(train.Actor, "OnStart", train.Actor.Object);
        }

        private static void StopTrain(TrainFx train)
        {
            if (train.Speed != 0f) train.OldSpeed = train.Speed;
            train.Speed = 0f;
            train.Easing = train.Running = false;
            if (!train.Rumble || !train.Rumble.isPlaying) return;
            train.Rumble.Stop();
            if (train.StopClip) train.Rumble.PlayOneShot(train.StopClip);
        }

        private void ArriveAt(TrainFx train, Actor track)
        {
            train.Track = train.Actor.Track = track;
            Fire(track, "OnPass", train.Actor.Object);
            if (track.Entity.HasFlag(PathFreesTrain)) train.Actor.Entity.Keys["spawnflags"] =
                (train.Actor.Entity.SpawnFlags | TrainNoControl).ToString(CultureInfo.InvariantCulture);
            float speed = track.Entity.Keys.Number("speed");
            if (speed != 0f && train.Actor.Entity.HasFlag(TrainNoControl)) SetTrainSpeed(train, speed);
        }

        private void MoveTrains(float time)
        {
            for (int i = 0; i < trains.Count; i++)
            {
                var train = trains[i];
                if (train.Actor.Removed || !train.Actor.Object || !train.Running) continue;
                if (train.Easing)
                {
                    float rate = train.OldSpeed > train.Speed ? train.Accel : train.Decel;
                    train.Speed = Mathf.MoveTowards(train.Speed, train.OldSpeed, rate * time);
                }
                RollTrain(train, time);
                if (train.Actor.Object && !train.Actor.Removed) Rumble(train);
            }
        }

        private void RollTrain(TrainFx train, float time)
        {
            var pose = train.Actor.Object.transform;
            // a train can pass a few short bits of track in one step, and any of them can change its mind about the speed.
            for (int hops = 0; hops < 32 && time > 0f && train.Running && train.Speed != 0f; hops++)
            {
                var next = OpenTrack(train.Track, train.Forward);
                if (next == null)
                {
                    StopTrain(train);
                    Fire(train.Track, "OnPass", train.Actor.Object);
                    return;
                }
                BlendSpeed(train, next, pose.position);
                Vector3 goal = next.Object.transform.position + Vector3.up * train.Height;
                float distance = Vector3.Distance(pose.position, goal), reach = train.Speed * SourceBsp.Units * time;
                if (distance > reach)
                {
                    pose.position = Vector3.MoveTowards(pose.position, goal, reach);
                    time = 0f;
                }
                else
                {
                    pose.position = goal;
                    time -= distance / Mathf.Max(1e-5f, train.Speed * SourceBsp.Units);
                    train.Track = train.Actor.Track = next;
                    // the last one gets its say when the train finds out there is nothing after it.
                    if (OpenTrack(next, train.Forward) == null) continue;
                    ArriveAt(train, next);
                    if (!train.Actor.Object || train.Actor.Removed) return;
                    if (NextTrack(next, train.Forward) is { } portal && portal.Entity.HasFlag(PathTeleports)) TeleportTrain(train, portal);
                }
            }
            Steer(train, pose);
            Fire(train.Actor, "OnNextPoint", train.Actor.Object);
        }

        private static void BlendSpeed(TrainFx train, Actor next, Vector3 position)
        {
            if (train.Blending is not (1 or 2) || train.Easing) return;
            float from = train.Track.Entity.Keys.Number("speed"), to = next.Entity.Keys.Number("speed");
            if (from == 0f) from = train.Speed;
            if (to == 0f) to = from;
            if (from == to) { train.Speed = from; return; }
            train.Speed = Mathf.Max(.1f, Mathf.Lerp(from, to, Along(train, next, position, train.Blending == 2)));
        }

        private static float Along(TrainFx train, Actor next, Vector3 position, bool smooth)
        {
            Vector3 start = train.Track.Object.transform.position;
            float length = Vector3.Distance(start, next.Object.transform.position);
            float along = length > 0f ? Mathf.Clamp01(Vector3.Distance(position - Vector3.up * train.Height, start) / length) : 0f;
            return smooth ? Mathf.SmoothStep(0f, 1f, along) : along;
        }

        private void Steer(TrainFx train, Transform pose)
        {
            if (train.Actor.Entity.HasFlag(TrainFixed) || train.Turning == 0) return;
            if (train.Turning == 1)
            {
                Vector3 from = pose.position - Vector3.up * train.Height;
                Vector3 ahead = LookAhead(train, from, train.Length > 0f ? train.Length : 100f * SourceBsp.Units) - from;
                FaceAlong(train, train.Forward ? ahead : -ahead);
                return;
            }
            var next = OpenTrack(train.Track, train.Forward);
            var here = TrackFacing(train.Track, train);
            pose.rotation = next == null ? here : Quaternion.Slerp(here, TrackFacing(next, train), Along(train, next, pose.position, train.Turning == 3));
        }

        private Quaternion TrackFacing(Actor track, TrainFx train)
        {
            if (track.Entity.Keys.Number("orientationtype", 1) == 2) return track.Object.transform.rotation * Quaternion.AngleAxis(-90f, Vector3.up);
            var before = NextTrack(track, false);
            var after = NextTrack(track, true);
            Vector3 way = after != null ? after.Object.transform.position - track.Object.transform.position :
                before != null ? track.Object.transform.position - before.Object.transform.position : Vector3.zero;
            return Facing(train, way);
        }

        private static Quaternion Facing(TrainFx train, Vector3 way)
        {
            if (train.Actor.Entity.HasFlag(TrainNoPitch)) way.y = 0f;
            return way.x * way.x + way.z * way.z < 1e-8f ? train.Actor.Object.transform.rotation
                : Quaternion.LookRotation(way) * Quaternion.AngleAxis(-90f, Vector3.up);
        }

        private static void FaceAlong(TrainFx train, Vector3 way) => train.Actor.Object.transform.rotation = Facing(train, way);

        // where the front wheels are.
        private Vector3 LookAhead(TrainFx train, Vector3 from, float distance)
        {
            var track = train.Track;
            for (int i = 0; i < 64 && distance > 0f; i++)
            {
                var next = OpenTrack(track, train.Forward);
                if (next == null)
                {
                    var before = NextTrack(track, !train.Forward);
                    return before == null ? from : track.Object.transform.position +
                        (track.Object.transform.position - before.Object.transform.position).normalized * distance;
                }
                Vector3 goal = next.Object.transform.position;
                float length = Vector3.Distance(from, goal);
                if (length > distance) return Vector3.MoveTowards(from, goal, distance);
                distance -= length;
                from = goal;
                track = next;
            }
            return from;
        }

        private void TeleportTrain(TrainFx train, Actor track)
        {
            var pose = train.Actor.Object.transform;
            pose.position = track.Object.transform.position + Vector3.up * train.Height;
            if (!train.Actor.Entity.HasFlag(TrainFixed)) pose.rotation = TrackFacing(track, train);
            Fire(track, "OnTeleport", train.Actor.Object);
        }

        private static void Rumble(TrainFx train)
        {
            if (!train.Running || !train.MoveClip && !train.StartClip) return;
            var keys = train.Actor.Entity.Keys;
            if (!train.Rumble)
            {
                train.Rumble = train.Actor.Object.AddComponent<AudioSource>();
                train.Rumble.spatialBlend = 1f;
                train.Rumble.loop = true;
                train.Rumble.maxDistance = 1500f * SourceBsp.Units;
                train.Rumble.volume = Mathf.Clamp01(keys.Number("volume", 10f));
                train.Rumble.clip = train.MoveClip;
            }
            if (!train.Rumble.isPlaying && train.MoveClip) train.Rumble.Play();
            if (!train.Rumble.isPlaying) return;
            const float fast = 1000f;
            float ratio = Mathf.Clamp01(train.Speed / (train.Actor.Entity.HasFlag(TrainOwnPitch) ? train.TopSpeed : fast));
            train.Rumble.pitch = Mathf.Lerp(Pitch("MoveSoundMinPitch", 60f), Pitch("MoveSoundMaxPitch", 200f), ratio) * .01f;

            float Pitch(string key, float normal) => keys.Number(key) is > 0f and var value ? value : normal;
        }
    }
}
