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
using System.Collections;
using System.Collections.Generic;
using GPhys.Abstracts;
using GPhys.Types.Objects;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        // hl2/proto_sniper.cpp. a laser, a grudge and really good aim.
        internal sealed class Sniper : Mob
        {
            private const uint Hidden = 1 << 16, FogCone = 1 << 17, NoCorpse = 1 << 18, StartOff = 1 << 19, Fast = 1 << 20, NoSweep = 1 << 21;
            private const uint ShootMe = 1, NoInterrupt = 2, SnapShot = 4, Resume = 8, SnapTo = 16;
            private const float Range = 8192f, Subsequent = .4f, FogPaint = .25f, Frustration = 1f, NoShotPaint = .7f;

            private readonly List<Actor> group = new();
            private readonly Collider[] nearby = new Collider[50];
            private MapBeam laser;
            private IEnumerator plan;
            private Func<bool> interrupted;
            private Vector3 cursor, paintStart, decoyAt, frustratedAt, lastKnown;
            private float waitUntil, paintTime, lastFired, lastSeen, lastAttackedPlayer = -100f, missedAt = -100f;
            private float paintKey, paintNoise, patience, decoyRadius = 256f;
            private int misses;
            private bool on, loaded = true, patient, sees, canAttack, noShot, canDecoy, frustrated, heard, heardDanger, snap, sweepFirst;
            private bool warned, killedPlayer, playerWasAlive = true, chestShots;
            private Actor sweep, guard;
            private Transform decoy, corpse;

            internal bool Aiming => laser != null;
            internal Vector3 Cursor => cursor;
            internal bool Loaded => loaded;
            internal override AiClass Class => on ? AiClass.Protosniper : AiClass.None;
            internal override Vector3 Eyes => HasFlag(Hidden) ? Pose.position : Pose.position + Vector3.up * (60f * SourceBsp.Units);
            internal Vector3 BulletOrigin => HasFlag(Hidden) ? Pose.position :
                Pose.position + Vector3.up * (32f * SourceBsp.Units) + Facing * (20f * SourceBsp.Units);
            private float BulletSpeed => (HasFlag(Fast) ? 15000f : 6000f) * SourceBsp.Units;
            private bool Waited => Time.time >= waitUntil;

            internal override void Spawn()
            {
                Health = 10f;
                ViewCone = .2f;
                LookDistance = 32768f * SourceBsp.Units;
                on = !HasFlag(StartOff);
                patience = Number("radius") * SourceBsp.Units;
                patient = patience > 0f;
                misses = (int)Number("misses");
                paintKey = Number("PaintInterval", 1f);
                paintNoise = Number("PaintIntervalVariance", .75f);
                chestShots = Number("shootZombiesInChest") != 0f;
                cursor = BulletOrigin + Facing * (1024f * SourceBsp.Units);
                if (HasFlag(Hidden) || Map.visualGeometry == null) return;
                var body = Map.visualGeometry.SpawnModel("models/combine_soldier.mdl", 0, Pose.position,
                    FacingOf(Actor) * Quaternion.Euler(0, -90f, 0));
                if (!body) return;
                body.transform.SetParent(Pose, true);
                var hull = body.AddComponent<CapsuleCollider>();
                hull.radius = 16f * SourceBsp.Units;
                hull.height = 64f * SourceBsp.Units;
                hull.center = Vector3.up * (32f * SourceBsp.Units);
            }

            internal override void Removed() => LaserOff();

            // only a proper bang right next to it counts. shooting the window does nothing, sorry.
            internal override bool Hurt(float damage, Hit kind, Vector3 from, GameObject attacker)
            {
                if (!on || kind == Hit.Bullet) return false;
                if (kind != Hit.Generic)
                {
                    if (kind == Hit.Blast && damage < Health || Vector3.Distance(from, Pose.position) > 180f * SourceBsp.Units) return false;
                    if (kind == Hit.Burn) damage = Health;
                }
                return base.Hurt(damage, kind, from, attacker);
            }

            protected override void Die(Hit kind, GameObject attacker)
            {
                if (!HasFlag(NoCorpse))
                    SourceGameHooks.CombineCorpse(Map.transform, Pose.position, FacingOf(Actor),
                        (Facing * (Random.Range(500f, 700f) * 10f) + Vector3.up * 600f) * SourceBsp.Units, HasFlag(512) ? 5f : 0f);
                Map.MapSound("NPC_Sniper.Die", Pose.position, Pose.gameObject);
                base.Die(kind, attacker);
            }

            internal override void Hear(int mask, Vector3 at)
            {
                if (!on || (mask & DangerSound) == 0) return;
                heard = true;
                heardDanger = !Map.WorldTrace(Eyes, at, out _);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "enablesniper": on = true; return true;
                    case "disablesniper": on = false; return true;
                    case "setdecoyradius": if (TryNumber(parameter, out float radius)) decoyRadius = (int)radius; return true;
                    case "setpaintinterval": if (TryNumber(parameter, out float paint)) paintKey = paint; return true;
                    case "setpaintintervalvariance": if (TryNumber(parameter, out float noise)) paintNoise = noise; return true;
                    case "sweeptarget":
                    case "sweeptargethighestpriority":
                        group.Clear();
                        sweep = Map.FindTarget(parameter, activator, caller);
                        if (sweep == null) Log.Chatty($"[Source] sniper {Keys.Get("targetname")} can't find sweep target '{parameter}'.");
                        if (input != "sweeptarget")
                        {
                            sweepFirst = true;
                            if (loaded) Scrap();
                        }
                        return true;
                    case "sweepgrouprandomly":
                        group.Clear();
                        foreach (var actor in Map.actors)
                            if (group.Count < 16 && !actor.Removed && !actor.TemplateOnly && actor.Entity.Kind == "info_snipertarget" &&
                                actor.Entity.Keys.Get("groupname").Equals(parameter, StringComparison.OrdinalIgnoreCase)) group.Add(actor);
                        sweep = group.Count > 0 ? group[Random.Range(0, group.Count)] : null;
                        return true;
                    case "stopsweeping": sweep = null; Scrap(); return true;
                    case "protecttarget": guard = Map.FindTarget(parameter, activator, caller); guardsPlayer = guard == null && IsPlayerName(parameter); return true;
                    default: return base.Input(input, parameter, activator, caller);
                }
            }

            private bool guardsPlayer;

            protected override float Priority(Transform target)
            {
                float priority = base.Priority(target);
                var ward = guardsPlayer ? Map.Player ? Map.Player.transform : null : guard is { Removed: false } ? BodyObject(guard).transform : null;
                if (!ward) return priority;
                float close = (target.position - ward.position).sqrMagnitude / Mathf.Pow(1024f * SourceBsp.Units, 2f);
                return close <= 1f ? priority + (int)((1f - close) * 100f) : priority;
            }

            private bool IsPlayer(Transform target) => target && Map.IsLocalPlayer(target.gameObject);

            protected override bool InView(Transform target)
            {
                if (!IsPlayer(target) || !HasFlag(FogCone)) return base.InView(target);
                Vector3 line = (cursor - Eyes).normalized, eye = Map.EyesOf(target) - Eyes;
                float along = Mathf.Clamp(Vector3.Dot(eye, line), 0f, Range * SourceBsp.Units);
                return Vector3.Distance(eye, line * along) <= 35f * SourceBsp.Units;
            }

            // both of the player's eyes have to be in the open, peeking around a corner with one is allowed.
            protected override bool Sees(Transform target)
            {
                if (HasFlag(FogCone) && laser == null) return false;
                if (!IsPlayer(target)) return base.Sees(target);
                Vector3 eye = Map.EyesOf(target), side = (Map.PlayerEye ? Map.PlayerEye.right : target.right) * (.75f * SourceBsp.Units);
                if (Mathf.Abs(Pose.position.y - BodyTarget(target).y) > 120f * SourceBsp.Units) eye += Vector3.down * (5f * SourceBsp.Units);
                return Map.SeesTarget(Eyes, eye + side, target, Self) && Map.SeesTarget(Eyes, eye - side, target, Self);
            }

            protected override bool Notices(Transform target) => on && base.Notices(target) && CleanShot(target);

            private bool CleanShot(Transform target)
            {
                Vector3 from = BulletOrigin;
                if (!Map.MapTrace(from, BodySpot(target), out var hit, Self) || Map.TraceReaches(hit, target)) return true;
                if (IsPlayer(target) && Map.SeesTarget(from, Map.EyesOf(target), target, Self)) return true;
                return Map.CanHurt(hit.collider);
            }

            // sniper.cpp aims for the head on zombies and the feet on small stuff.
            private Vector3 BodySpot(Transform target)
            {
                Vector3 spot = BodyTarget(target);
                float u = SourceBsp.Units;
                if (IsPlayer(target)) return Map.MapTrace(Eyes, spot, out var hit, Self) && !Map.TraceReaches(hit, target) ? Map.EyesOf(target) + Vector3.up * u : spot;
                var npc = target.GetComponentInParent<GNPC>();
                var kind = npc && Map.npcActors.TryGetValue(npc, out var actor) ? Map.Classify(actor) : null;
                return kind switch
                {
                    AiClass.Headcrab => target.position + Vector3.up * (4f * u),
                    AiClass.Zombie when !chestShots => Time.time - missedAt < 4f ? spot : npc.EyePosition(),
                    AiClass.Antlion => target.position + Vector3.up * (18f * u),
                    AiClass.EarthFauna => spot,
                    _ => spot + Vector3.up * (8f * u)
                };
            }

            private Vector3 Lead(Transform target)
            {
                Vector3 spot = BodySpot(target);
                if (misses > 0 && !(target.GetComponentInParent<GNPC>() is { } npc && Map.npcActors.TryGetValue(npc, out var actor) && IsBullseyeKind(actor.Entity.Kind)))
                {
                    misses--;
                    return spot + Vector3.up * (16f * SourceBsp.Units);
                }
                Vector3 velocity = Map.VelocityOf(target);
                if (IsPlayer(target)) velocity.y *= .25f;
                return spot + velocity * (Vector3.Distance(spot, BulletOrigin) / BulletSpeed);
            }

            internal override void Tick()
            {
                if (!Actor.Enabled) return;
                bool playerDead = SourceGameHooks.PlayerDead;
                if (playerDead && playerWasAlive && Time.time - lastAttackedPlayer < 3f) killedPlayer = true;
                playerWasAlive = !playerDead;
                if (!playerDead) killedPlayer = false;
                CheckEnemy();
                Look();
                Judge();
                if (plan != null && interrupted()) Scrap();
                if (plan == null) Choose();
                if (plan != null && !plan.MoveNext()) Scrap();
            }

            private void Scrap()
            {
                plan = null;
                LaserOff();
            }

            // the conditions.
            private void Judge()
            {
                canAttack = canDecoy = frustrated = sees = false;
                if (!Enemy) return;
                sees = on && (HasFlag(FogCone) && laser == null ? Time.time - lastSeen < .2f : InView(Enemy) && Sees(Enemy));
                if (sees)
                {
                    lastSeen = Time.time;
                    lastKnown = Enemy.position;
                    noShot = !CleanShot(Enemy);
                    canAttack = !noShot && (!patient || Flat(Enemy.position - Pose.position).magnitude <= patience);
                    return;
                }
                if (Time.time - lastSeen > 30f)
                {
                    SetEnemy(null);
                    return;
                }
                float bored = Time.time - lastFired;
                if (bored < 2f || patient) return;
                canDecoy = !HasFlag(NoSweep) && !decoy && FindDecoy();
                frustrated = !canDecoy && bored >= 2.5f;
            }

            private bool WantsSweep => sweep is { Removed: false } && (sweepFirst || !canAttack && !noShot);

            private void Choose()
            {
                if (!loaded) { Begin(Reload(), () => heard); return; }
                if (killedPlayer && Map.Player) { Begin(Gloat(), () => false); return; }
                if (heard)
                {
                    Glint();
                    if (heardDanger && !(Map.Player && Map.AllowedTarget(Actor, Map.Player.transform) == false))
                        Map.MapSound("NPC_Sniper.HearDanger", Pose.position, Pose.gameObject);
                    heard = heardDanger = false;
                    Begin(Hold(2f), () => false);
                    return;
                }
                if (!on) { Begin(Hold(.5f), () => on || NewEnemy || EnemyDied); return; }
                if (WantsSweep)
                {
                    bool stubborn = sweepFirst || sweep.Entity.HasFlag(NoInterrupt);
                    Begin(Sweep(), stubborn ? () => !on : () => NewEnemy || !on || canAttack || heard || noShot);
                    return;
                }
                if (!Enemy) { Begin(Hold(1e6f), () => NewEnemy || heard || !on || WantsSweep); return; }
                if (frustrated) { Begin(Frustrated(), () => NewEnemy || EnemyDied || !on || canAttack || sees || heard || WantsSweep); return; }
                if (canDecoy) { Begin(ShootDecoy(), () => NewEnemy || EnemyDied || heard || canAttack || !on || WantsSweep); return; }
                if (noShot) { Begin(Blocked(), () => NewEnemy || EnemyDied || !on || canAttack || heard); return; }
                if (!canAttack)
                {
                    Begin(Hold(1e6f), () => NewEnemy || EnemyDied || canAttack || canDecoy || frustrated || heard || !on || WantsSweep || noShot);
                    return;
                }
                if (sweep != null && snap && (!IsPlayer(Enemy) || Map.VelocityOf(Enemy).magnitude >= 125f * SourceBsp.Units))
                    Begin(Snap(), () => !sees || EnemyDied || NewEnemy || heard || !on);
                else Begin(Attack(), () => !sees || EnemyDied || heard || !on);
            }

            private void Begin(IEnumerator tasks, Func<bool> stop)
            {
                plan = tasks;
                interrupted = stop;
            }

            private IEnumerator Hold(float seconds)
            {
                for (float until = Time.time + seconds; Time.time < until;) yield return null;
            }

            private IEnumerator Reload()
            {
                Map.MapSound("NPC_Sniper.Reload", Pose.position, Pose.gameObject);
                loaded = true;
                for (float until = Time.time + 1f; Time.time < until;) yield return null;
            }

            private IEnumerator Attack()
            {
                warned = false;
                if (sweep != null && !sweep.Entity.HasFlag(Resume))
                {
                    group.Clear();
                    sweep = null;
                }
                bool player = IsPlayer(Enemy);
                if (HasFlag(FogCone))
                {
                    paintTime = FogPaint;
                    LaserOn(cursor, 0f);
                }
                else
                {
                    if (player) paintTime = Time.time - lastAttackedPlayer <= 3f ? Subsequent : paintKey;
                    else
                    {
                        paintTime = paintKey + (paintNoise > 0f ? Random.Range(0f, paintNoise) : 0f);
                        if (HasFlag(Fast)) paintTime *= .75f;
                    }
                    if (HasFlag(NoSweep)) LaserOn(cursor, 0f);
                    else LaserOn(Map.EyesOf(Enemy) + Enemy.forward * (300f * SourceBsp.Units), 16f);
                }
                Wait(paintTime);
                if (player) Glint();
                while (!Waited)
                {
                    Paint(Lead(Enemy), paintTime);
                    yield return null;
                }
                Vector3 at = Lead(Enemy);
                if (player) lastAttackedPlayer = Time.time;
                Shoot(at, true);
            }

            private IEnumerator Snap()
            {
                Shoot(cursor, true);
                yield break;
            }

            private IEnumerator ShootDecoy()
            {
                LaserOn(decoyAt, 64f);
                Wait(2f);
                while (!Waited)
                {
                    Paint(decoyAt, 2f);
                    yield return null;
                }
                if (decoy) Shoot(decoyAt, false);
            }

            private IEnumerator Frustrated()
            {
                for (float until = Time.time + 2f; Time.time < until;) yield return null;
                for (int i = 0; i < 3; i++)
                {
                    PickSpot();
                    paintTime = Frustration + Random.Range(0f, Frustration);
                    LaserOff();
                    LaserOn(frustratedAt, 0f);
                    Wait(paintTime);
                    while (!Waited)
                    {
                        Paint(frustratedAt, paintTime);
                        yield return null;
                    }
                }
                Shoot(frustratedAt, false);
            }

            private IEnumerator Blocked()
            {
                for (int i = 0; i < 4; i++)
                {
                    PickSpot();
                    LaserOff();
                    LaserOn(frustratedAt, 0f);
                    Wait(NoShotPaint);
                    while (!Waited)
                    {
                        Paint(frustratedAt, NoShotPaint);
                        yield return null;
                    }
                }
                noShot = false;
            }

            private IEnumerator Sweep()
            {
                if (sweep.Entity.HasFlag(SnapTo)) cursor = sweep.Object.transform.position;
                LaserOn(sweep.Object.transform.position, 0f);
                Wait(sweep.Entity.Keys.Number("speed"));
                while (sweep is { Removed: false } spot && spot.Object)
                {
                    Vector3 at = spot.Object.transform.position;
                    if (!Waited)
                    {
                        if (spot.Entity.HasFlag(SnapShot)) snap = true;
                        Paint(at, spot.Entity.Keys.Number("speed"));
                        yield return null;
                        continue;
                    }
                    bool shoot = spot.Entity.HasFlag(ShootMe);
                    if (shoot) Shoot(at, false);
                    var next = Map.Find(spot.Entity.Keys.Get("target"));
                    if (next == null && group.Count == 0)
                    {
                        sweep = null;
                        yield break;
                    }
                    cursor = at;
                    if (group.Count > 1)
                        do sweep = group[Random.Range(0, group.Count)];
                        while (sweep == spot);
                    else if (group.Count == 0) sweep = next;
                    paintStart = cursor;
                    Wait(sweep.Entity.Keys.Number("speed"));
                    if (shoot) yield break;
                    yield return null;
                }
            }

            // player's down. wave the laser over the body and whatever's lying around it.
            private IEnumerator Gloat()
            {
                corpse = Map.Player.transform;
                LaserOn(corpse.position, 0f);
                Wait(4f);
                while (killedPlayer && Map.Player)
                {
                    if (Waited)
                    {
                        corpse = Map.Player.transform;
                        int count = Physics.OverlapSphereNonAlloc(corpse.position, 180f * SourceBsp.Units, nearby);
                        for (int i = 0; i < 10 && count > 0; i++)
                        {
                            var pick = nearby[Random.Range(0, count)];
                            if (pick.GetComponentInParent<GNPC>() || !base.InView(pick.transform)) continue;
                            corpse = pick.transform;
                            break;
                        }
                        paintStart = cursor;
                        Wait(4f);
                    }
                    Paint(corpse ? corpse.position : Map.Player.transform.position, 4f);
                    yield return null;
                }
            }

            private void Wait(float seconds) => waitUntil = Time.time + seconds;

            private void Glint() => Map.FlashSprite("sprites/light_glow03", Pose.position, .3f, .25f, true);

            private void LaserOn(Vector3 at, float deviance)
            {
                laser ??= new MapBeam(Map, "effects/bluelaser1", new Color(0f, 100f / 255f, 1f), 1f, 0f);
                Vector3 aim = deviance == 0f ? cursor : at;
                aim += new Vector3(Random.Range(-deviance, deviance), Random.Range(-deviance, deviance), Random.Range(-deviance, deviance)) * SourceBsp.Units;
                laser.Points(aim, BulletOrigin);
                paintStart = aim;
            }

            private void LaserOff()
            {
                laser?.Remove();
                laser = null;
            }

            private void Paint(Vector3 at, float seconds)
            {
                seconds = Mathf.Max(seconds, .000001f);
                Vector3 from = BulletOrigin;
                float raw = (seconds - (waitUntil - Time.time)) / seconds;
                float p = (1f + Mathf.Sin(Mathf.PI * raw - Mathf.PI / 2f)) / 2f;
                if (p > .25f && !warned && sees && Enemy && Enemy.GetComponentInParent<GNPC>() is { } ally)
                {
                    warned = true;
                    if (Map.npcActors.TryGetValue(ally, out var actor) && Map.Classify(actor) == AiClass.PlayerAllyVital &&
                        !Map.WorldTrace(ally.EyePosition(), Eyes, out _))
                        Map.InsertAiSound(ally.EyePosition(), DangerSound, 16f, 1f, Pose);
                }
                Vector3 start = paintStart - from, end = at - from;
                if (start.sqrMagnitude < 1e-8f || end.sqrMagnitude < 1e-8f) return;
                Vector3 aim = Quaternion.Slerp(Quaternion.LookRotation(start), Quaternion.LookRotation(end), Mathf.Clamp01(p)) * Vector3.forward;
                float noise = p >= .8f ? 1f - 5f * (p - .8f) : p <= .2f ? p / .2f : 1f, t = Time.time * Mathf.PI;
                aim += new Vector3(Mathf.Sin(3f * t), Mathf.Sin(1.5f * t + Mathf.PI), Mathf.Sin(2f * t + Mathf.PI * .5f)) * (noise * .0006f);
                Vector3 far = from + aim * (Range * SourceBsp.Units);
                cursor = Map.MapTrace(from, far, out var hit, Self) ? hit.point : far;
                laser?.Points(cursor, from);
            }

            private void PickSpot()
            {
                float u = SourceBsp.Units;
                Vector3 from = Pose.position;
                for (int i = 0; i < 15; i++)
                {
                    // the sdk pushes the spot away from the world origin by 32. it is what it is.
                    Vector3 spot = lastKnown + new Vector3(Random.Range(-64f, 64f), Random.Range(-40f, 40f), Random.Range(-64f, 64f)) * u;
                    spot.x += Mathf.Sign(spot.x) * 32f * u;
                    spot.z += Mathf.Sign(spot.z) * 32f * u;
                    if (Enemy && i < 14 && Map.WorldTrace(Map.EyesOf(Enemy), spot, out _)) continue;
                    Vector3 far = from + (spot - from).normalized * (Range * u);
                    frustratedAt = Map.MapTrace(from, far, out var hit, Self) ? hit.point : far;
                    if (i == 14 || !Enemy || !Map.WorldTrace(Map.EyesOf(Enemy), Vector3.MoveTowards(frustratedAt, from, .02f), out _)) return;
                }
            }

            // something light near the victim to shoot at, it keeps them awake.
            private bool FindDecoy()
            {
                float reach = decoyRadius * SourceBsp.Units;
                int count = Physics.OverlapBoxNonAlloc(BodyTarget(Enemy), Vector3.one * reach, nearby, Quaternion.identity,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                var picks = new List<Collider>();
                for (int i = 0; i < count && picks.Count < 5; i++)
                {
                    var body = nearby[i].attachedRigidbody;
                    if (!body || body.mass > 200f || Map.ActorOf(body.gameObject)?.Entity.Kind is not { } kind ||
                        kind != "func_breakable" && kind != "prop_physics" && kind != "func_physbox") continue;
                    picks.Add(nearby[i]);
                }
                Vector3 from = BulletOrigin;
                for (int i = 0; i < 4 && picks.Count > 0; i++)
                {
                    var pick = picks[Random.Range(0, picks.Count)];
                    var bounds = pick.bounds;
                    Vector3 at = bounds.min + Vector3.Scale(bounds.size, new Vector3(Random.Range(.1f, .6f), Random.Range(.1f, .6f), Random.Range(.1f, .6f)));
                    bool hit = Map.MapTrace(from, at + (at - from).normalized * (32f * SourceBsp.Units), out var trace, Self);
                    if (hit && !trace.collider.transform.IsChildOf(pick.attachedRigidbody.transform)) continue;
                    decoy = pick.transform;
                    decoyAt = hit ? trace.point : at;
                    return true;
                }
                return false;
            }

            private void Shoot(Vector3 at, bool direct)
            {
                Vector3 from = BulletOrigin;
                Map.MapSound("NPC_Sniper.FireBullet", from, Pose.gameObject, 1f, true);
                Map.FlashSprite("sprites/muzzleflash1", from, .3f, .1f, true);
                new Round(this, from, at, direct);
                loaded = false;
                patient = false;
                lastFired = Time.time;
                snap = false;
                sweepFirst = false;
                cursor = at;
                decoy = null;
                Fire("OnShotFired", Enemy ? Enemy.gameObject : null);
            }

            // sniperbullet. it actually flies, so you can hear it, and it goes through thin walls.
            private sealed class Round
            {
                private const int Penetrations = 3;
                private readonly Sniper owner;
                private readonly SourceEntityIO map;
                private readonly Vector3 direction;
                private readonly float speed, boom;
                private readonly bool direct;
                private readonly MapBeam tracer;
                private readonly Transform shooter;
                private Vector3 at;
                private int impacts;
                private bool boomed;

                internal Round(Sniper owner, Vector3 from, Vector3 to, bool direct)
                {
                    this.owner = owner;
                    this.direct = direct;
                    map = owner.Map;
                    shooter = owner.Pose;
                    at = from;
                    direction = (to - from).normalized;
                    speed = owner.BulletSpeed;
                    float length = map.WorldTrace(from, from + direction * (Range * SourceBsp.Units), out var wall) ? wall.distance : Range * SourceBsp.Units;
                    boom = Time.time + length / speed * .5f;
                    tracer = new MapBeam(map, "effects/gunshiptracer", new Color(.6f, .8f, 1f), 0f, 3f);
                    tracer.Points(from, from);
                    map.Chore(Fly);
                }

                private bool Stop()
                {
                    tracer.Remove();
                    return false;
                }

                private bool Fly()
                {
                    if (!owner.Alive) return Stop();
                    if (!boomed && Time.time >= boom)
                    {
                        boomed = true;
                        map.MapSound("NPC_Sniper.SonicBoom", at, shooter.gameObject, 1f, true);
                        if (owner.Enemy && owner.Enemy.GetComponentInParent<GNPC>() is { } npc && !map.WorldTrace(npc.EyePosition(), owner.Eyes, out _))
                            map.InsertAiSound(npc.EyePosition(), DangerSound, 16f, 1f, shooter);
                    }
                    float step = speed * Time.fixedDeltaTime, reach = SourceBsp.Units;
                    if (!map.MapTrace(at, at + direction * step, out var hit, shooter))
                    {
                        at += direction * step;
                        tracer.Points(at - direction * Mathf.Min(step * 2f, 256f * reach), at);
                        return Vector3.Distance(at, shooter.position) < Range * 2f * reach || Stop();
                    }
                    map.FireMapBullet(at, direction, 0f, 100f, 20f, shooter, step / reach + 1f, shooter);
                    impacts++;
                    if (hit.collider.GetComponentInParent<GNPC>() || map.IsLocalPlayer(hit.collider.gameObject) || impacts >= Penetrations) return Stop();
                    // six steps of 2 units looking for air on the other side.
                    Vector3 past = hit.point + direction * (12f * reach);
                    if (hit.collider.Raycast(new Ray(past, -direction), out var exit, 12f * reach))
                    {
                        at = exit.point + direction * (.5f * reach);
                        return true;
                    }
                    if (direct) owner.missedAt = Time.time;
                    return Stop();
                }
            }
        }
    }
}
