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
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        // episodic/npc_advisor.cpp. a grub that hates furniture. floats it, lines it up, throws it at your face.
        internal sealed class Advisor : ModelMob
        {
            private const float ThrowSpeed = 1100f, WarnTime = 1f, ClearSpeed = 200f, Falloff = .15f, Remember = 3f, MinMass = 10f, MaxMass = 220f;
            private enum Job { Idle, Levitate, Stage, Barrage }
            private static readonly (float Speed, float Damage)[] Impact = { (1000f, 100f), (500f, 75f), (350f, 50f), (250f, 25f), (100f, 10f) };
            private readonly List<(Actor Actor, Rigidbody Body)> floating = new(), staged = new();
            private readonly Dictionary<Rigidbody, (MapBeam Sprite, SourceParticleEffect Effect)> beams = new();
            private readonly Dictionary<Rigidbody, float> thrown = new();
            private readonly HashSet<Rigidbody> armed = new();
            private Actor area, low, high;
            private List<Actor> spots = new();
            private Job job;
            private float until, rate = 4f, idleUntil;
            private int amount = 1;
            private Light glow;
            private bool wasBusy;
            internal override AiClass Class => AiClass.Combine;
            internal override bool TakesHits => false; // DAMAGE_NO, and nobody ever turns it back on.
            internal override Vector3 Eyes => Pose.position + Vector3.up * (80f * SourceBsp.Units);
            internal string Doing => job.ToString();
            internal int Floating => floating.Count;
            internal bool Glowing => glow;

            internal Advisor() : base(Role.Generic) { }

            internal override void Spawn()
            {
                base.Spawn();
                Health = 0f; // sk_advisor_health
                ViewCone = -1f;
            }

            internal override void Activate()
            {
                base.Activate();
                area = Named("levitationarea");
                low = Named("levitategoal_bottom");
                high = Named("levitategoal_top");
                // sorted by the number in their name's keyvalue, so the mapper decides who gets hit first.
                if (Keys.Get("staging_ent_names").Length > 0)
                    spots = Map.FindAll(Keys.Get("staging_ent_names")).OrderBy(spot => spot.Entity.Keys.Number("staging_num")).ToList();
            }

            private Actor Named(string key) => Keys.Get(key).Length > 0 ? Map.FindTarget(Keys.Get(key)) : null;

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                TryNumber(parameter, out float number);
                switch (input)
                {
                    case "setthrowrate": rate = number; return true;
                    case "setstagingnum": amount = (int)number; return true;
                    case "elighton":
                        if (glow) return true;
                        glow = new GameObject("advisor light").AddComponent<Light>();
                        glow.transform.SetParent(Pose, false);
                        glow.transform.position = CenterOf(Actor);
                        glow.color = new Color(235f / 255f, 1f, 1f);
                        glow.range = 624f * SourceBsp.Units;
                        glow.intensity = 3f;
                        return true;
                    case "elightoff":
                        if (glow) Destroy(glow.gameObject);
                        glow = null;
                        return true;
                    case "turnbeamon": case "turnbeamoff":
                        var target = Map.FindTarget(parameter, activator, caller);
                        var body = target == null ? null : BodyOf(target);
                        if (!body) Log.Warn($"[Source] advisor has no '{parameter}' to point a beam at.");
                        else if (input == "turnbeamon") Beam(body);
                        else Unbeam(body);
                        return true;
                    case "wrenchimmediate":
                        foreach (var actor in Map.FindAll(parameter)) Wrench(actor);
                        return true;
                    // the sdk has this one commented out from end to end. it still answers.
                    case "pinplayer": return true;
                    default: return base.Input(input, parameter, activator, caller);
                }
            }

            private void Wrench(Actor actor)
            {
                var body = BodyOf(actor);
                if (!body || floating.Any(item => item.Body == body)) return;
                body.isKinematic = false;
                Vector3 way = Pose.position + Pose.right * (36f * SourceBsp.Units) - body.position;
                // HL2: distance over one and a half frames of a 66 tick server. physx would tunnel, so it's capped at source's own 4000.
                body.linearVelocity = Vector3.ClampMagnitude(way * (Random.Range(.25f, 1f) / (1.5f * .015f)), 4000f * SourceBsp.Units);
                floating.Add((actor, body));
            }

            internal override void Tick()
            {
                CheckEnemy();
                if (!Busy) Look();
                if (Busy != wasBusy)
                {
                    wasBusy = Busy;
                    Drop();
                }
                foreach (var (body, beam) in beams.ToArray())
                {
                    if (body) beam.Sprite?.Points(CenterOf(Actor), body.worldCenterOfMass);
                    else Unbeam(body);
                }
                if (Busy) return;
                if (!Enemy || EnemyDied)
                {
                    if (job != Job.Idle) Drop();
                    return;
                }
                switch (job)
                {
                    case Job.Idle:
                        if (Time.time < idleUntil) return;
                        if (!Gather()) { idleUntil = Time.time + 1f; return; }
                        job = Job.Levitate;
                        until = Time.time + rate;
                        break;
                    case Job.Levitate:
                        if (Time.time < until) return;
                        Unstage();
                        Fire("OnPickingThrowable");
                        job = Job.Stage;
                        until = Time.time + 1f;
                        break;
                    case Job.Stage:
                        amount = Mathf.Min(amount, spots.Count);
                        if (staged.Count < amount && Pick(until - Time.time >= .5f) is { Body: not null } next)
                        {
                            staged.Add(next);
                            Beam(next.Body);
                        }
                        if (Time.time <= until) return;
                        job = Prepare() ? Job.Barrage : Job.Idle;
                        break;
                    case Job.Barrage:
                        if (staged.Count == 0 || !staged[0].Body)
                        {
                            if (!Prepare()) job = Job.Idle;
                            return;
                        }
                        if (Time.time <= until) return;
                        Throw();
                        if (!Prepare()) job = Job.Idle;
                        until = Mathf.Max(until, Time.time + .75f);
                        break;
                }
            }

            private void Drop()
            {
                Unstage();
                job = Job.Idle;
            }

            private void Unstage()
            {
                foreach (var body in beams.Keys.ToArray()) Unbeam(body);
                staged.Clear();
            }

            private bool Gather()
            {
                if (area == null || !area.Object)
                {
                    Log.Chatty("[Source] advisor has no levitation area, so it just stares.");
                    return false;
                }
                floating.Clear();
                var volumes = area.Object.GetComponentsInChildren<Collider>();
                foreach (var actor in Map.actors)
                {
                    if (actor.Removed || !actor.Object || actor == Actor) continue;
                    var body = BodyOf(actor);
                    if (!body || body.isKinematic || body.mass is < MinMass or > MaxMass) continue;
                    Vector3 at = body.worldCenterOfMass;
                    if (volumes.Any(volume => volume.bounds.Contains(at) && (volume.ClosestPoint(at) - at).sqrMagnitude < 1e-6f)) floating.Add((actor, body));
                }
                return floating.Count > 0;
            }

            private bool Threw(Rigidbody body) => thrown.TryGetValue(body, out float when) && Time.time - when < Remember;

            private (Actor Actor, Rigidbody Body) Pick(bool inView)
            {
                var eye = Map.PlayerEye;
                if (!Enemy || !Map.IsLocalPlayer(Enemy.gameObject)) return default;
                bool Fits((Actor Actor, Rigidbody Body) item) => item.Body && !item.Actor.Removed && item.Body.useGravity && !staged.Contains(item) &&
                    (!inView || !eye || Vector3.Dot(item.Body.position - eye.position, eye.forward) > 0f);
                string favourite = Keys.Get("priority_grab_name");
                var options = favourite.Length > 0 ? floating.Where(item => Fits(item) && Match(item.Actor.Entity.Keys.Get("targetname"), favourite)).ToList() : new();
                if (options.Count == 0) options = floating.Where(Fits).ToList();
                return options.Count > 0 ? options[Random.Range(0, options.Count)] : default;
            }

            private bool Prepare()
            {
                staged.RemoveAll(item => !item.Body);
                if (staged.Count == 0) return false;
                var next = staged[0];
                Map.MapSound("NPC_Advisor.ObjectChargeUp", Pose.position, Pose.gameObject);
                Map.Effect("advisor_object_charge")?.Follow(0, next.Body.transform, true);
                Fire("OnThrowWarn", next.Body.gameObject);
                until = Time.time + WarnTime;
                // PreHurlClearTheWay
                Vector3 from = next.Body.position, to = Map.EyesOf(Enemy) - from;
                float size = Reach(next.Body), length = to.magnitude;
                foreach (var item in floating)
                {
                    if (!item.Body || staged.Contains(item) || Threw(item.Body)) continue;
                    float along = Mathf.Clamp(Vector3.Dot(item.Body.position - from, to / length), 0f, length);
                    Vector3 off = item.Body.position - (from + to / length * along);
                    if (off.magnitude < size + Reach(item.Body)) item.Body.linearVelocity += off.normalized * (ClearSpeed * SourceBsp.Units);
                }
                return true;
            }

            private static float Reach(Rigidbody body)
            {
                var part = body.GetComponentInChildren<Collider>();
                return part ? part.bounds.extents.magnitude : .2f;
            }

            private void Throw()
            {
                var (actor, body) = staged[0];
                staged.RemoveAt(0);
                Unbeam(body);
                body.linearVelocity = (Map.EyesOf(Enemy) - body.worldCenterOfMass).normalized * (ThrowSpeed * SourceBsp.Units);
                thrown[body] = Time.time;
                if (armed.Add(body)) body.gameObject.AddComponent<HitRelay>().Hit = contact => Bonk(body, contact);
                Map.MapSound("NPC_Advisor.Blast", Pose.position, Pose.gameObject);
                Fire("OnThrow", body.gameObject);
            }

            // advisorLinearTable. how fast it was going decides how much of you is left.
            private void Bonk(Rigidbody body, Collision contact)
            {
                if (!Alive || !Threw(body) || !Map.IsLocalPlayer(contact.collider.gameObject)) return;
                float speed = contact.relativeVelocity.magnitude / SourceBsp.Units;
                foreach (var row in Impact)
                {
                    if (speed < row.Speed) continue;
                    thrown.Remove(body);
                    GoldSrc.GameBindings.Hurt(contact.collider.gameObject, row.Damage * Number("physdamagescale", 1f));
                    return;
                }
            }

            internal override void FixedTick()
            {
                if (floating.Count == 0) return;
                float gravity = -Physics.gravity.y, dt = Time.fixedDeltaTime;
                bool old = low == null || high == null;
                float bottom = old ? 0f : low.Object.transform.position.y, top = old ? 0f : high.Object.transform.position.y;
                if (bottom > top) (bottom, top) = (top, bottom);
                foreach (var item in floating)
                {
                    var body = item.Body;
                    if (!body || body.isKinematic || !body.useGravity || Threw(body)) continue;
                    int spot = staged.IndexOf(item);
                    if (spot >= 0 && job == Job.Stage && spot < spots.Count)
                    {
                        Vector3 gap = spots[spot].Object.transform.position - body.worldCenterOfMass;
                        body.linearVelocity = gap * ((1f - Mathf.Pow(.01f, dt / Falloff)) / dt);
                        continue;
                    }
                    float lift, spin = 10f;
                    if (old) lift = job == Job.Levitate && until - Time.time > 2f ? 1.06f : .94f;
                    else if (body.linearVelocity.y > 0f) lift = body.position.y > top ? .94f * .94f : 1.06f;
                    else lift = body.position.y < bottom ? 1.06f * 1.06f : .94f;
                    body.AddForce(Vector3.up * (gravity * lift), ForceMode.Acceleration);
                    body.AddTorque(Vector3.down * (spin * Mathf.Deg2Rad), ForceMode.Acceleration);
                }
            }

            // C_NPC_Advisor: the client hangs Advisor_Psychic_Beam between the big worm and the thing. no ep2, then it's the lightning sprite the sdk still precaches.
            private void Beam(Rigidbody body)
            {
                if (beams.ContainsKey(body)) return;
                if (Map.Effect("Advisor_Psychic_Beam") is { } effect)
                {
                    effect.Follow(0, Pose, true);
                    effect.Follow(1, body.transform, true);
                    beams.Add(body, (null, effect));
                    return;
                }
                var beam = new MapBeam(Map, "sprites/lgtning", new Color(.6f, .9f, 1f), 6f, 12f);
                beam.Noise(6f);
                beams.Add(body, (beam, null));
            }

            private void Unbeam(Rigidbody body)
            {
                if (body is null || !beams.TryGetValue(body, out var beam)) return;
                beam.Sprite?.Remove();
                beam.Effect?.Stop();
                beams.Remove(body);
            }

            internal override void Removed()
            {
                Unstage();
                if (glow) Destroy(glow.gameObject);
                base.Removed();
            }
        }
    }
}
