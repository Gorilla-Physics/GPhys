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
using System.Globalization;
using GPhys.Abstracts;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private static Logic TankLogic(string kind) => kind switch
        {
            "func_tank" => new Tank(),
            "func_tankrocket" => new RocketTank(),
            "func_tankairboatgun" => new AirboatTank(),
            "func_tankmortar" => new MortarTank(),
            "func_tank_combine_cannon" => new CannonTank(),
            _ => null
        };

        // things that fly around on their own until they say they're done.
        private readonly List<Func<bool>> chores = new();
        internal void Chore(Func<bool> step) => chores.Add(step);

        private void RunChores()
        {
            for (int i = chores.Count - 1; i >= 0; i--)
                if (i < chores.Count && !chores[i]()) chores.RemoveAt(i);
        }

        // hl2/func_tank.cpp CFuncTank and CFuncTankGun. all the angles in here are source ones: pitch down, yaw left.
        internal class Tank : Logic
        {
            private const uint Active = 1, LineOfSight = 0x10, CanControl = 0x20, DamageKick = 0x40, AimAssist = 0x100,
                NpcControl = 0x400, NpcSetController = 0x800, PlayerHits = 0x1000, IgnoreRange = 0x2000, NotSolid = 0x8000,
                HackPlayerHit = 0x20000;
            private static readonly float[] Spreads = { 0f, .025f, .05f, .1f, .25f };

            protected float FireRate, Damage, PlayerDamage, Speed;
            private float yawRate, yawRange, yawTolerance, pitchRate, pitchRange, pitchTolerance;
            private float persist, persist2, persist2Burst, minRange, maxRange, grace, ignoreGrace, lockTime;
            private float yaw, pitch, yawCenter, pitchCenter, yawSpeed, pitchSpeed;
            private float nextThink, nextSearch, lastSight = -100f, lastOther = -100f;
            private float leadFrom = 1f, leadTo = 1f, leadFromTime, leadToTime;
            private int spread, ammo, burst;
            private float burstTime;
            private bool leading, findNpcs = true, ready, posed, turning;
            private string yawParam, pitchParam, targetName = "";
            private Actor parent, controlVolume;
            private Transform mount;
            private SourceRig rig;
            private Transform muzzle;
            private Vector3 barrel, localOrigin, idleTarget;
            private AudioSource turnLoop;
            private GoalRun manning;
            private bool sawPlayer;

            protected Transform Target;
            protected bool AimAtPosition;
            protected Vector3 TargetPosition;
            protected float NextAttack, LastFire;
            internal bool PlayerManned { get; private set; }
            internal Actor NpcController { get; private set; }
            internal bool InRoute { get; private set; }
            internal float Yaw => yaw;
            internal float Pitch => pitch;
            internal bool IsActive { get; private set; }
            internal bool Controllable { get; private set; }
            private bool HasController => PlayerManned || NpcController != null;
            private bool NpcControllable => Controllable && HasFlag(NpcControl);
            private int Effects => (int)Number("effecthandling");
            protected Transform[] Ignored => new[] { Pose, parent?.Object ? parent.Object.transform : null };

            internal override void Spawn()
            {
                FireRate = Number("firerate");
                Damage = Number("bullet_damage");
                PlayerDamage = Number("bullet_damage_vs_player");
                yawRate = Number("yawrate");
                yawRange = Number("yawrange");
                yawTolerance = Number("yawtolerance");
                pitchRate = Number("pitchrate");
                pitchRange = Number("pitchrange");
                pitchTolerance = Number("pitchtolerance");
                persist = Number("persistence");
                persist2 = Number("persistence2");
                minRange = Number("minRange") * SourceBsp.Units;
                maxRange = Number("maxRange") * SourceBsp.Units;
                grace = Number("playergraceperiod");
                ignoreGrace = Number("ignoregraceupto") * SourceBsp.Units;
                lockTime = Number("playerlocktimebeforefire");
                spread = (int)Number("firespread");
                if (spread < 0 || spread >= Spreads.Length) spread = 0;
                ammo = (int)Number("ammo_count", -1f);
                string lead = Keys.Get("LeadTarget");
                leading = lead.Equals("yes", StringComparison.OrdinalIgnoreCase) || Number("LeadTarget") != 0f;
                yawParam = Keys.Get("gun_yaw_pose_param");
                pitchParam = Keys.Get("gun_pitch_pose_param");
                IsActive = HasFlag(Active);
                Controllable = HasFlag(CanControl);
                barrel = new Vector3(Number("barrel"), Number("barrely"), Number("barrelz"));
                leadToTime = Time.time + 1f;
                if (HasFlag(NotSolid)) SetSolid(false);
            }

            internal override void Activate()
            {
                parent = Map.ParentActor(Actor);
                string root = Keys.Get("gun_base_attach"), tip = Keys.Get("gun_barrel_attach");
                if (parent != null && Map.visualGeometry != null && (root.Length > 0 || tip.Length > 0 || yawParam.Length > 0))
                    rig = Map.visualGeometry.Rig(parent.Object, parent.Entity.Keys.Get("model"), (int)parent.Entity.Keys.Number("skin"));
                if (rig && root.Length > 0) mount = rig.Attachment(root);
                posed = rig && yawParam.Length > 0 && pitchParam.Length > 0;
                if (posed)
                {
                    rig.SetPose(yawParam, 0f);
                    rig.SetPose(pitchParam, 0f);
                    rig.Pose();
                }

                Frame(out var origin, out var facing);
                if (!mount)
                {
                    localOrigin = ToSource(Quaternion.Inverse(facing) * (Pose.position - origin));
                    var local = (Quaternion.Inverse(facing) * FacingOf(Actor)).eulerAngles;
                    pitch = Mathf.DeltaAngle(0f, local.x);
                    yaw = -Mathf.DeltaAngle(0f, local.y);
                }
                if (rig && tip.Length > 0) muzzle = rig.Attachment(tip);
                if (muzzle)
                {
                    var turn = facing * Turn(pitch, yaw);
                    barrel = ToSource(Quaternion.Inverse(turn) * (muzzle.position - Origin(origin, facing)));
                }
                if (posed)
                {
                    // the gun you see belongs to the parent model, the brush was only ever the editor handle.
                    foreach (var renderer in Pose.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
                    SetSolid(false);
                    pitch = Number("gun_pitch_pose_center");
                    yaw = Number("gun_yaw_pose_center");
                }
                yawCenter = yaw;
                pitchCenter = pitch;
                if (Controllable)
                {
                    foreach (var part in Pose.GetComponentsInChildren<Collider>()) Map.usable[part] = Actor;
                    if (posed) foreach (var part in parent.Object.GetComponentsInChildren<Collider>()) Map.usable[part] = Actor;
                }
                targetName = Keys.Get("target");
                nextThink = nextSearch = Time.time + 1f;
                Settle();
                if (IsActive) Fire("OnReadyToFire");
            }

            private void SetSolid(bool on)
            {
                foreach (var part in Pose.GetComponentsInChildren<Collider>()) part.enabled = on;
            }

            // source xyz (forward, left, up) packed out of a unity local offset, still in source units.
            private static Vector3 ToSource(Vector3 local) => new Vector3(local.z, -local.x, local.y) / SourceBsp.Units;
            private static Vector3 FromSource(Vector3 local) => new Vector3(-local.y, local.z, local.x) * SourceBsp.Units;
            private static Quaternion Turn(float pitch, float yaw) => Quaternion.Euler(pitch, -yaw, 0f);

            private void Frame(out Vector3 origin, out Quaternion facing)
            {
                if (mount)
                {
                    origin = mount.position;
                    facing = mount.rotation * Quaternion.AngleAxis(90f, Vector3.up);
                }
                else if (parent != null && BodyObject(parent))
                {
                    origin = BodyObject(parent).transform.position;
                    facing = FacingOf(parent);
                }
                else
                {
                    origin = Vector3.zero;
                    facing = Quaternion.LookRotation(Vector3.right);
                }
            }

            private Vector3 Origin(Vector3 origin, Quaternion facing) => origin + facing * FromSource(localOrigin);
            internal Vector3 GunOrigin { get { Frame(out var origin, out var facing); return Origin(origin, facing); } }
            internal Vector3 Forward { get { Frame(out _, out var facing); return facing * Turn(pitch, yaw) * Vector3.forward; } }

            internal virtual Vector3 Barrel
            {
                get
                {
                    if (muzzle) return muzzle.position;
                    Frame(out var origin, out var facing);
                    return Origin(origin, facing) + facing * Turn(pitch, yaw) * FromSource(barrel);
                }
            }

            private void Settle()
            {
                Frame(out var origin, out var facing);
                Place(Actor, Origin(origin, facing), facing * Turn(pitch, yaw));
                if (!posed || !rig) return;
                rig.SetPose(yawParam, yaw);
                rig.SetPose(pitchParam, pitch);
                rig.Pose();
            }

            // func_tank.cpp:1652
            private void AimAt(Vector3 world, out float aimPitch, out float aimYaw)
            {
                Frame(out var origin, out var facing);
                Vector3 target = ToSource(Quaternion.Inverse(facing) * (world - Origin(origin, facing)));
                float quad = target.sqrMagnitude, flat = target.x * target.x + target.y * target.y;
                aimPitch = pitch;
                aimYaw = yaw;
                if (quad <= barrel.sqrMagnitude) return;
                float centerYaw = Mathf.Atan2(target.y, target.x);
                float gunYaw = Mathf.Atan2(barrel.y, Mathf.Sqrt(quad - barrel.y * barrel.y));
                float centerPitch = Mathf.Atan2(target.z, Mathf.Sqrt(flat));
                float gunPitch = Mathf.Atan2(-barrel.z, Mathf.Sqrt(quad - barrel.z * barrel.z));
                aimPitch = -Mathf.Rad2Deg * (centerPitch + gunPitch);
                aimYaw = Mathf.Rad2Deg * (centerYaw + gunYaw);
            }

            // func_tank.cpp:1775
            private bool Rotate(Vector3 world, out float distPitch, out float distYaw)
            {
                AimAt(world, out float aimPitch, out float aimYaw);
                float offsetYaw = Mathf.DeltaAngle(yawCenter, aimYaw), offsetPitch = Mathf.DeltaAngle(pitchCenter, aimPitch);
                bool clamped = Mathf.Abs(offsetYaw) > yawRange + yawTolerance || Mathf.Abs(offsetPitch) > pitchRange + pitchTolerance;
                if (clamped)
                {
                    offsetYaw = Mathf.Clamp(offsetYaw, -yawRange, yawRange);
                    offsetPitch = Mathf.Clamp(offsetPitch, -pitchRange, pitchRange);
                }
                distYaw = Mathf.DeltaAngle(yaw, yawCenter + offsetYaw);
                distPitch = Mathf.DeltaAngle(pitch, pitchCenter + offsetPitch);
                yawSpeed = Mathf.Clamp(distYaw * 10f, -yawRate, yawRate);
                pitchSpeed = Mathf.Clamp(distPitch * 10f, -pitchRate, pitchRate);
                return clamped;
            }

            internal bool InViewCone(Transform target)
            {
                if (!target) return false;
                float distance = Vector3.Distance(target.position, Barrel);
                if (!HasFlag(IgnoreRange) && !InRange(distance)) return false;
                bool player = Map.IsLocalPlayer(target.gameObject);
                if (grace != 0f && player && Time.time - lastOther < grace && distance > ignoreGrace) return false;
                AimAt(target.position, out float aimPitch, out float aimYaw);
                if (Mathf.Abs(Mathf.DeltaAngle(yawCenter, aimYaw)) > yawRange + yawTolerance ||
                    Mathf.Abs(Mathf.DeltaAngle(pitchCenter, aimPitch)) > pitchRange + pitchTolerance) return false;
                if (!player) lastOther = Time.time;
                return true;
            }

            private bool InRange(float distance) => distance >= minRange && (maxRange <= 0f || distance <= maxRange);

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "activate":
                        IsActive = true;
                        nextThink = Time.time + .1f;
                        LastFire = Time.time;
                        return true;
                    case "deactivate": TurnOff(); return true;
                    case "setfirerate": if (TryNumber(parameter, out float rate)) FireRate = rate; return true;
                    case "setdamage": if (TryNumber(parameter, out float damage)) Damage = damage; return true;
                    case "setmaxrange": if (TryNumber(parameter, out float range)) maxRange = range * SourceBsp.Units; return true;
                    case "settargetposition":
                    case "settargetdir":
                        if (!TryVector(parameter, out var vector)) return true;
                        AimAtPosition = true;
                        Target = null;
                        // the sdk scales the direction by barrel length squared. it's a ray either way, so push it out properly.
                        TargetPosition = input == "settargetposition" ? SourceBsp.World(vector) :
                            GunOrigin + SourceBsp.Direction(vector).normalized * Mathf.Max(1f, barrel.sqrMagnitude * SourceBsp.Units);
                        return true;
                    case "settargetentityname":
                        targetName = parameter;
                        Target = Seek(parameter, activator, caller);
                        AimAtPosition = false;
                        return true;
                    case "settargetentity":
                        Target = parameter.Length > 0 ? Seek(parameter, activator, caller) : activator ? activator.transform : null;
                        targetName = Target && Map.ActorOf(Target.gameObject) is { } named ? named.Entity.Keys.Get("targetname") :
                            Target && Map.IsLocalPlayer(Target.gameObject) ? "!player" : "";
                        AimAtPosition = false;
                        return true;
                    case "cleartargetentity":
                        targetName = "";
                        Target = null;
                        AimAtPosition = false;
                        return true;
                    case "findnpctomantank":
                        if (!Controllable || !HasFlag(NpcControl) && !HasFlag(NpcSetController) || HasController || InRoute) return true;
                        if (Map.FindTarget(parameter, activator, caller) is { } chosen && Man(chosen)) return true;
                        FindNpc();
                        return true;
                    case "stopfindingnpcs": findNpcs = false; return true;
                    case "startfindingnpcs": findNpcs = true; return true;
                    case "forcenpcoff": DismissNpc(); return true;
                    case "use": Use(activator); return true;
                    default: return false;
                }
            }

            protected virtual void TurnOff()
            {
                IsActive = false;
                LastFire = 0f;
                Rumble(false);
            }

            private Transform Seek(string name, GameObject activator, GameObject caller)
            {
                if (string.IsNullOrEmpty(name)) return null;
                if (IsPlayerName(name)) return Map.Player ? Map.Player.transform : null;
                if (name.StartsWith("!", StringComparison.Ordinal))
                    return BodyObject(Map.FindTarget(name, activator, caller)) is { } special && special ? special.transform : null;
                Transform best = null;
                float nearest = float.PositiveInfinity;
                foreach (var actor in Map.FindAll(name, true))
                {
                    var body = BodyObject(actor);
                    if (!body) continue;
                    float distance = (body.transform.position - Pose.position).sqrMagnitude;
                    if (distance >= nearest) continue;
                    nearest = distance;
                    best = body.transform;
                }
                return best;
            }

            // func_tank.cpp:1443. use while manning lets go again.
            private void Use(GameObject activator)
            {
                if (!Controllable || !activator || !Map.IsLocalPlayer(activator)) return;
                if (PlayerManned) { StopControl(); return; }
                if (!TouchingControls()) return;
                if (InRoute) DismissNpc();
                if (NpcController != null)
                {
                    if (Map.Classify(NpcController) is not (AiClass.PlayerAlly or AiClass.PlayerAllyVital)) return;
                    DismissNpc();
                }
                StartControl(null);
            }

            private bool TouchingControls()
            {
                controlVolume ??= Map.Find(Keys.Get("control_volume"));
                return Map.TouchingVolume(controlVolume);
            }

            private void StartControl(Actor npc)
            {
                if (Keys.Get("master") is { Length: > 0 } master && Map.Find(master) is { } gate && gate.Value == 0f && !gate.Open) return;
                InRoute = false;
                NpcController = npc;
                PlayerManned = npc == null;
                Map.MapSound("Func_Tank.BeginUse", Pose.position, Pose.gameObject);
                nextThink = Time.time + .1f;
                Fire(PlayerManned ? "OnGotPlayerController" : "OnGotController");
            }

            protected virtual void OnStopControlled() { }

            private void StopControl()
            {
                if (!HasController) return;
                OnStopControlled();
                bool player = PlayerManned;
                PlayerManned = false;
                NpcController = null;
                yawSpeed = pitchSpeed = 0f;
                nextThink = nextSearch = Time.time + 5f;
                Fire(player ? "OnLostPlayerController" : "OnLostController");
            }

            private void DismissNpc()
            {
                var run = manning;
                manning = null;
                InRoute = false;
                if (run != null && Map.goals.TryGetValue(run.Npc, out var current) && current == run) Map.StopGoal(run.Npc, false);
                if (run != null) Map.tankBusy[run.Npc] = Time.time + 10f;
                if (NpcController != null) StopControl();
                nextSearch = Mathf.Max(nextSearch, Time.time + 5f);
            }

            private bool Man(Actor npc)
            {
                if (!CanMan(npc)) return false;
                return Map.StartGoal(npc, "functank", Actor, 2, (run, alive) =>
                {
                    manning = run;
                    InRoute = true;
                    return Crew(run, npc, alive);
                });
            }

            private static bool CanMan(Actor npc) => npc.Npc && !npc.Npc.IsDead && !npc.Removed && npc.Entity.Kind is
                "npc_combine_s" or "npc_metropolice" or "npc_citizen" or "npc_alyx" or "npc_barney";

            private bool ManPoint(out Vector3 at)
            {
                at = Pose.position;
                if (Map.Find(Keys.Get("npc_man_point")) is not { } point || !point.Object) return false;
                at = point.Object.transform.position;
                return true;
            }

            // func_tank.cpp:439
            private void FindNpc()
            {
                if (!NpcControllable || HasFlag(NpcSetController) || !ManPoint(out var at)) return;
                Actor best = null;
                float nearest = 1200f * SourceBsp.Units, close = 180f * SourceBsp.Units;
                foreach (var npc in Map.mapNpcs)
                {
                    if (!CanMan(npc) || npc.Npc.isBeingMindControlled || Map.reservedNpcs.ContainsKey(npc) || Map.goals.ContainsKey(npc) ||
                        Map.tankBusy.TryGetValue(npc, out float busy) && Time.time < busy) continue;
                    if (EnemyOf(npc.Npc) is { } enemy && enemy)
                    {
                        if (!InViewCone(enemy) || Vector3.Distance(enemy.position, npc.Npc.transform.position) < close ||
                            Vector3.Distance(at, enemy.position) < close ||
                            Map.WorldTrace(npc.Npc.EyePosition(), at + Vector3.up * (64f * SourceBsp.Units), out _)) continue;
                    }
                    float distance = Vector3.Distance(at, npc.Npc.transform.position);
                    if (distance >= nearest) continue;
                    nearest = distance;
                    best = npc;
                }
                if (best != null) Man(best);
            }

            // hl2/ai_behavior_functank.cpp, move there, face it, put the gun away and hold the trigger.
            private IEnumerator Crew(GoalRun run, Actor npc, Func<bool> alive)
            {
                ManPoint(out var at);
                var move = new MoveResult();
                yield return Map.MoveNpc(run.State, at, true, .3f, 45f, move, alive);
                if (!alive()) yield break;
                Vector3 off = (at - npc.Npc.transform.position) / SourceBsp.Units;
                if (Mathf.Abs(off.x) > 16f || Mathf.Abs(off.z) > 16f || Mathf.Abs(off.y) > 48f || !Controllable || PlayerManned)
                {
                    InRoute = false;
                    manning = null;
                    Map.tankBusy[npc] = Time.time + 10f;
                    nextSearch = Time.time + 5f;
                    yield break;
                }
                yield return Map.TurnNpc(run.State, YawTowards(npc.Npc.transform, GunOrigin), alive);
                if (!alive()) yield break;
                if (Map.PlaySequenceClip(run.State, "ACT_IDLE_MANNEDGUN") <= 0f) Map.PlaySequenceClip(run.State, "Man_Gun");
                StartControl(npc);
                float health = npc.Npc.CurrentHealth, scan = 0f, forget = 0f;
                int side = 1;
                while (alive() && NpcController == npc && ammo != 0)
                {
                    var enemy = PickEnemy(npc);
                    bool hurt = npc.Npc.CurrentHealth < health - .01f;
                    health = npc.Npc.CurrentHealth;
                    // shot by the player from somewhere the gun can't reach, time to leg it.
                    if (hurt && Map.Player && !InViewCone(Map.Player.transform)) break;
                    if (enemy)
                    {
                        if (Map.IsLocalPlayer(enemy.gameObject))
                        {
                            if (!sawPlayer) NextAttack = Time.time + lockTime;
                            sawPlayer = true;
                        }
                        Target = enemy;
                        forget = Time.time + 1f;
                        NpcFire(npc, enemy);
                    }
                    else
                    {
                        if (Time.time >= forget) { Target = null; sawPlayer = false; }
                        if (Time.time >= scan)
                        {
                            scan = Time.time + 4f;
                            Frame(out _, out var facing);
                            idleTarget = npc.Npc.EyePosition() + facing * Turn(0f, yawCenter + side * Random.Range(0f, yawRange)) *
                                Vector3.forward * (256f * SourceBsp.Units);
                            side = -side;
                        }
                    }
                    yield return null;
                }
                if (NpcController != npc) yield break;
                manning = null;
                Map.tankBusy[npc] = Time.time + 10f;
                Target = null;
                StopControl();
            }

            private float nextLook;
            private Transform lastPick;
            private Transform PickEnemy(Actor npc)
            {
                if (Time.time < nextLook && lastPick && Map.TargetAlive(lastPick)) return lastPick;
                if (Time.time < nextLook) return null;
                nextLook = Time.time + .1f;
                lastPick = null;
                float nearest = float.PositiveInfinity;
                Consider(Map.Player ? Map.Player.transform : null);
                foreach (var other in Map.mapNpcs)
                    if (other != npc && other.Npc && !other.Npc.IsDead && !other.Removed) Consider(other.Npc.transform);
                return lastPick;

                void Consider(Transform target)
                {
                    if (!target || !Map.TargetAlive(target) || Map.AllowedTarget(npc, target) != true) return;
                    float distance = Vector3.Distance(Barrel, target.position);
                    if (distance >= nearest || !InViewCone(target) ||
                        !Map.SeesTarget(Barrel, BodyTarget(target), target, Pose, parent?.Object ? parent.Object.transform : null,
                            npc.Npc.transform)) return;
                    nearest = distance;
                    lastPick = target;
                }
            }

            // func_tank.cpp:1249
            private void NpcFire(Actor npc, Transform enemy)
            {
                if (Time.time < NextAttack || FireRate <= 0f) return;
                if (burst == 0)
                {
                    burst = Mathf.Max(1, Random.Range((int)FireRate - 2, (int)FireRate + 3));
                    burstTime = 1f;
                }
                Vector3 from = Barrel, forward = Forward;
                foreach (var friend in Map.mapNpcs)
                {
                    if (friend == npc || !friend.Npc || friend.Npc.IsDead || Map.AllowedTarget(npc, friend.Npc.transform) == true ||
                        friend.Entity.Keys.Get("squadname") is not { Length: > 0 } squad ||
                        !squad.Equals(npc.Entity.Keys.Get("squadname"), StringComparison.OrdinalIgnoreCase)) continue;
                    if (InSpread(from, forward, friend.Npc.WorldSpaceCenter())) return;
                }
                bool player = Map.IsLocalPlayer(enemy.gameObject);
                if (!HasFlag(PlayerHits) && !player && Map.Player && Map.AllowedTarget(npc, Map.Player.transform) != true &&
                    InSpread(from, forward, BodyTarget(Map.Player.transform))) return;
                bool exact = HasFlag(HackPlayerHit) && player && burst % 2 == 0;
                if (exact) forward = (BodyTarget(enemy) - from).normalized;
                Shoot(1, from, forward, npc.Npc.transform, exact);
                burst--;
                if (UseAmmo()) return;
                float wait = Random.Range(.25f, .5f) / FireRate;
                if (burst != 0)
                {
                    burstTime -= wait;
                    HoldFire(Time.time + wait);
                }
                else HoldFire(Time.time + burstTime);
            }

            private bool InSpread(Vector3 from, Vector3 forward, Vector3 point)
            {
                Vector3 delta = (point - from) / SourceBsp.Units;
                float along = Vector3.Dot(delta, forward);
                return along > 0f && along < 2048f && (delta - forward * along).magnitude < 96f * .25f + along * Spreads[spread];
            }

            private bool UseAmmo()
            {
                if (ammo <= -1 || --ammo != 0) return false;
                Controllable = false;
                Fire("OnAmmoDepleted");
                if (NpcController != null) DismissNpc();
                else StopControl();
                return true;
            }

            protected virtual void HoldFire(float until) => NextAttack = until;

            internal override void Tick()
            {
                if (NpcController != null || InRoute)
                {
                    // scripts and bullets can take our gunner away without telling anybody.
                    if (manning == null || !Map.goals.TryGetValue(manning.Npc, out var run) || run != manning)
                    {
                        manning = null;
                        InRoute = false;
                        if (NpcController != null) StopControl();
                    }
                }
                if (PlayerManned)
                {
                    if (!Map.Player || SourceGameHooks.PlayerDead || !TouchingControls()) StopControl();
                    else PlayerFrame(SourceGameHooks.AttackHeld);
                }
            }

            // func_tank.cpp:1135
            protected virtual void PlayerFrame(bool attack)
            {
                if (!attack || Time.time < NextAttack || FireRate <= 0f) return;
                Vector3 from = Barrel, forward = Forward;
                if (HasFlag(AimAssist) && Physics.SphereCast(from, 8f * SourceBsp.Units, forward, out var hit, 8192f * SourceBsp.Units,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<GNPC>() is { } npc)
                    forward = (npc.WorldSpaceCenter() - from).normalized;
                LastFire = Time.time;
                Shoot(1, from, forward, Map.Player.transform, false);
                Map.RecordNoise(Pose.position, Map.Player.transform, CombatNoise, 1000f, .2f);
                if (UseAmmo()) return;
                HoldFire(Time.time + 1f / FireRate);
            }

            internal override void FixedTick()
            {
                float dt = Time.fixedDeltaTime;
                yaw += yawSpeed * dt;
                pitch += pitchSpeed * dt;
                Settle();
                if (Time.time < nextThink) return;
                Think();
            }

            private void Think()
            {
                float now = Time.time;
                nextThink = now + .1f;
                if (Controllable && !HasController && nextSearch <= now)
                {
                    if (findNpcs && !InRoute) FindNpc();
                    nextSearch = now + 2f;
                }
                yawSpeed = pitchSpeed = 0f;
                if (!ready && NextAttack <= now)
                {
                    Fire("OnReadyToFire");
                    ready = true;
                    if (!Alive) return;
                }
                if (PlayerManned)
                {
                    nextThink = now + .05f;
                    Rotate(CrosshairTarget(), out _, out _);
                }
                else if (NpcController != null)
                {
                    nextThink = now + .05f;
                    Rotate(NpcTarget(), out _, out _);
                }
                else if (IsActive) AimAtTarget();
                Rumble(Mathf.Abs(yawSpeed) > 1f || Mathf.Abs(pitchSpeed) > 1f);
                PostThink();
            }

            protected virtual void PostThink() { }

            protected Vector3 CrosshairTarget()
            {
                var eye = Map.PlayerEye;
                if (!eye) return Pose.position + Forward;
                Vector3 from = eye.position + eye.forward * (24f * SourceBsp.Units), to = eye.position + eye.forward * (8192f * SourceBsp.Units);
                return Map.MapTrace(from, to, out var hit, Pose, parent?.Object ? parent.Object.transform : null, Map.Player.transform) ? hit.point : to;
            }

            protected Vector3 NpcTarget()
            {
                if (Target) return idleTarget = BodyTarget(Target);
                if (idleTarget != Vector3.zero) return idleTarget;
                Frame(out _, out var facing);
                return Barrel + facing * Turn(0f, yawCenter) * Vector3.forward * (1024f * SourceBsp.Units);
            }

            private void LoseTarget()
            {
                if (LastFire == 0f) return;
                Fire("OnLoseTarget");
                LastFire = 0f;
            }

            // func_tank.cpp:1907
            private void AimAtTarget()
            {
                Vector3 barrelEnd = Barrel, sight;
                bool update = false, visible = true;
                if (AimAtPosition) sight = TargetPosition;
                else
                {
                    if (!Target || SourceGameHooks.NoTarget && Map.IsLocalPlayer(Target.gameObject))
                    {
                        if (targetName.Length > 0) Target = Seek(targetName, null, null);
                        LoseTarget();
                        return;
                    }
                    sight = Map.EyesOf(Target);
                }
                if (!InRange(Vector3.Distance(sight, barrelEnd)))
                {
                    if (Target) { Target = null; LoseTarget(); }
                    return;
                }
                if (AimAtPosition) update = true;
                else
                {
                    if (HasFlag(LineOfSight)) visible = Map.SeesTarget(barrelEnd, sight, Target, Ignored);
                    if (visible && Map.TargetAlive(Target))
                    {
                        update = true;
                        lastAim = leading ? Lead(barrelEnd) : BodyTarget(Target);
                    }
                    sight = lastAim != Vector3.zero ? lastAim : sight;
                }
                if (Rotate(sight, out float distPitch, out float distYaw)) update = false;
                float now = Time.time;
                if (update)
                {
                    if (now - lastSight >= 1f && now > NextAttack) NextAttack = now + .5f;
                    lastSight = now;
                    persist2Burst = 0f;
                }
                if (CanFire() && (Mathf.Abs(distPitch) <= pitchTolerance && Mathf.Abs(distYaw) <= yawTolerance || HasFlag(LineOfSight)) &&
                    (!HasFlag(LineOfSight) || Target && Map.SeesTarget(barrelEnd, BodyTarget(Target), Target, Ignored)))
                {
                    if (LastFire == 0f) Fire("OnAquireTarget");
                    if (Alive) FiringSequence(barrelEnd, Forward);
                }
                else LoseTarget();
            }

            private Vector3 lastAim;

            private bool CanFire()
            {
                float delay = Time.time - lastSight;
                if (delay <= persist || delay <= persist2Burst) return true;
                if (delay > persist2 || Random.Range(0, 31) != 0) return false;
                persist2Burst = delay + .5f;
                return true;
            }

            // func_tank.cpp:1838, plus the wobble so it isn't a perfect shot.
            private Vector3 Lead(Vector3 from)
            {
                Vector3 target = BodyTarget(Target);
                float shot = Speed * SourceBsp.Units;
                if (shot <= 0f) return target;
                Vector3 velocity = Flat(Map.VelocityOf(Target));
                float now = Time.time;
                if (leadToTime < now)
                {
                    leadFrom = leadTo;
                    leadFromTime = now;
                    leadTo = Random.Range(.8f, 1.3f);
                    leadToTime = now + Random.Range(2f, 4f);
                }
                float speed = velocity.magnitude * Mathf.SmoothStep(leadFrom, leadTo, (now - leadFromTime) / Mathf.Max(.001f, leadToTime - leadFromTime));
                velocity.Normalize();
                Vector3 delta = from - target;
                float distance = delta.magnitude, cos = Vector3.Dot(delta.normalized, velocity);
                float a = speed * speed - shot * shot, b = -2f * distance * cos * speed, c = distance * distance;
                float root = b * b - 4f * a * c;
                if (root < 0f || Mathf.Abs(a) < 1e-6f) return target;
                root = Mathf.Sqrt(root);
                float time = Mathf.Max((-b + root) / (2f * a), (-b - root) / (2f * a));
                return time <= 0f ? target : target + velocity * (speed * time);
            }

            protected virtual void FiringSequence(Vector3 from, Vector3 forward)
            {
                if (LastFire == 0f) { LastFire = Time.time; return; }
                int bullets = (int)((Time.time - LastFire) * FireRate);
                if (bullets <= 0) return;
                LastFire = Time.time;
                Shoot(bullets, from, forward, Pose, false);
            }

            protected virtual void Shoot(int bullets, Vector3 from, Vector3 forward, Transform shooter, bool exact)
            {
                // no ammotype and no bullet size means the mapper only wanted the noise.
                string ammoType = Keys.Get("ammotype");
                int size = (int)Number("bullet");
                if (ammoType.Length > 0 || size > 0)
                {
                    float stock = ammoType.Equals("Pistol", StringComparison.OrdinalIgnoreCase) || ammoType.Length == 0 && size == 1 ? 5f :
                        ammoType.Equals("SMG1", StringComparison.OrdinalIgnoreCase) || ammoType.Length == 0 && size == 2 ? 4f : 8f;
                    float damage = Damage > 0f ? Damage : PlayerManned ? stock : 3f;
                    float hurt = PlayerDamage > 0f ? PlayerDamage : Damage > 0f ? Damage : 3f;
                    var ignored = Ignored;
                    if (shooter != Pose) { Array.Resize(ref ignored, 3); ignored[2] = shooter; }
                    for (int i = 0; i < bullets; i++)
                        Map.FireMapBullet(from, forward, exact ? 0f : Spreads[spread], damage, hurt, shooter, 8192f, ignored);
                }
                ShotEffects(from, forward);
            }

            // func_tank.cpp:2204 CFuncTank::Fire
            protected void ShotEffects(Vector3 from, Vector3 forward)
            {
                if (Effects is 1 or 2)
                {
                    if (posed && muzzle) SourceGameHooks.MuzzleFlash(muzzle, forward, Effects == 2);
                    Map.MapSound(Effects == 1 ? "Weapon_functank.Single" : "NPC_Combine_Cannon.FireBullet", from, Pose.gameObject);
                }
                else
                {
                    float scale = Number("spritescale", 1f);
                    if (Keys.Get("spritesmoke") is { Length: > 0 } smoke)
                        Map.FlashSprite(smoke, from, scale, .8f, false, Random.Range(40f, 80f));
                    if (Keys.Get("spriteflash") is { Length: > 0 } flash) Map.FlashSprite(flash, from, scale, .2f, true);
                }
                ready = false;
                Fire("OnFire");
            }

            private void Rumble(bool on)
            {
                if (on == turning) return;
                turning = on;
                if (on)
                {
                    turnLoop = Map.LoopSound(Keys.Get("rotatesound"), Pose, .85f);
                    Map.MapSound(Keys.Get("rotatestartsound"), Pose.position, Pose.gameObject);
                    return;
                }
                if (turnLoop) Destroy(turnLoop.gameObject);
                Map.MapSound(Keys.Get("rotatestopsound"), Pose.position, Pose.gameObject);
            }

            // func_tank.cpp:632, whack the barrel and it swings.
            internal void Kick(Vector3 attackerEye, Vector3 point)
            {
                if (!HasFlag(DamageKick)) return;
                Vector3 a = SourceBsp.Direction(attackerEye - Pose.position), b = SourceBsp.Direction(point - Pose.position);
                yaw = Mathf.Clamp(yaw + (a.x * b.y - a.y * b.x > 0f ? 10f : -10f), yawCenter - yawRange, yawCenter + yawRange);
            }

            internal override void Removed()
            {
                if (turnLoop) Destroy(turnLoop.gameObject);
                if (manning != null) DismissNpc();
                else if (PlayerManned) StopControl();
            }
        }

        private readonly Dictionary<Actor, float> tankBusy = new();

        // func_tank.cpp:2727
        private sealed class RocketTank : Tank
        {
            internal override void Spawn()
            {
                base.Spawn();
                Speed = Number("rocketspeed");
            }

            protected override void Shoot(int bullets, Vector3 from, Vector3 forward, Transform shooter, bool exact)
            {
                float damage = PlayerManned ? Damage : PlayerDamage;
                Map.FireMissile(from, forward * (Speed * SourceBsp.Units), damage, 200f, Pose.gameObject, null, Ignored);
                ShotEffects(from, forward);
            }
        }

        // func_tank.cpp:2791
        private sealed class AirboatTank : Tank
        {
            private Transform gun;
            private AudioSource loop;
            private float nextHeavy;
            private bool firing;

            internal override void Activate()
            {
                if (Map.Find(Keys.Get("airboat_gun_model")) is { } model && Map.visualGeometry != null)
                    gun = Map.visualGeometry.Rig(model.Object, model.Entity.Keys.Get("model"), (int)model.Entity.Keys.Number("skin"))?.Attachment("muzzle");
                base.Activate();
            }

            internal override Vector3 Barrel => gun ? gun.position : base.Barrel;

            protected override void PlayerFrame(bool attack)
            {
                SetFiring(attack);
                base.PlayerFrame(attack);
            }

            protected override void OnStopControlled() => SetFiring(false);

            private void SetFiring(bool on)
            {
                if (on == firing) return;
                firing = on;
                if (on) loop = Map.LoopSound("Airboat.FireGunLoop", Pose);
                else
                {
                    if (loop) Destroy(loop.gameObject);
                    Map.MapSound("Airboat.FireGunRevDown", Barrel, Pose.gameObject);
                }
            }

            protected override void Shoot(int bullets, Vector3 from, Vector3 forward, Transform shooter, bool exact)
            {
                bool heavy = Time.time >= nextHeavy;
                var ignored = new[] { Ignored[0], Ignored[1], shooter, gun ? gun.root == Pose.root ? gun.GetComponentInParent<SourceRig>().transform : gun : null };
                // sk_plr_dmg_airboat and sk_npc_dmg_airboat are both 3. 5 degrees of cone unless it's the heavy one.
                for (int i = 0; i < (heavy ? 1 : 2); i++)
                    Map.FireMapBullet(from, forward, heavy ? 0f : .08716f, 3f, 3f, shooter, 4096f, ignored);
                if (gun) SourceGameHooks.MuzzleFlash(gun, forward, false);
                if (heavy) nextHeavy = Time.time + .2f;
            }

            internal override void Removed()
            {
                SetFiring(false);
                base.Removed();
            }
        }

        // func_tank.cpp:3780
        private sealed class MortarTank : Tank
        {
            protected override void HoldFire(float until)
            {
                float variance = Number("firevariance");
                base.HoldFire(variance > .09f ? until + Random.Range(-variance, variance) : until);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "shootgun": Shoot(1, Barrel, Forward, Pose, false); return true;
                    case "fireatwill": HoldFire(Time.time); return true;
                    default: return base.Input(input, parameter, activator, caller);
                }
            }

            protected override void FiringSequence(Vector3 from, Vector3 forward)
            {
                if (Time.time > NextAttack && FireRate > 0f)
                {
                    Shoot(1, from, forward, Pose, false);
                    HoldFire(Time.time + 1f / FireRate);
                }
                LastFire = Time.time;
            }

            protected override void Shoot(int bullets, Vector3 from, Vector3 forward, Transform shooter, bool exact)
            {
                float unit = SourceBsp.Units, delay = Number("firedelay");
                Vector3 spot;
                if (Target)
                {
                    var npc = Target.GetComponentInParent<GNPC>();
                    spot = BodyTarget(Target) + Map.VelocityOf(Target) * (npc ? 1.25f : delay * 1.1f);
                    if (Map.ActorOf(Target.gameObject) is not { } actor || !IsBullseyeKind(actor.Entity.Kind))
                        spot += new Vector3(Random.Range(-72f, 72f), 0f, Random.Range(-72f, 72f)) * unit;
                }
                else if (PlayerManned) spot = CrosshairTarget();
                else if (NpcController != null) spot = NpcTarget();
                else return;
                Vector3 top = (spot + GunOrigin) * .5f;
                top.y = GunOrigin.y;
                Vector3 roof = top + Vector3.up * (1024f * unit);
                top = Map.WorldTrace(top, roof, out var ceiling) ? ceiling.point : roof;
                Vector3 land = Map.WorldTrace(top, spot, out var hit) ? hit.point : spot;
                Map.MapSound(Keys.Get("firestartsound"), from, Pose.gameObject, 1f, true);
                Map.MortarShell(from, land, (land - top).normalized, delay, Number("warningtime"), Keys.Get("incomingsound"), Pose.gameObject);
                ShotEffects(from, forward);
            }
        }

        // func_tank.cpp:4040, the bunker laser that bullies you even when it can't see anybody.
        private sealed class CannonTank : Tank
        {
            private MapBeam beam;
            private float beamOn, nextSweep, nextBeam;
            private bool harass = true, beamAllowed = true;
            private Vector3 trueForward;

            internal override void Activate()
            {
                base.Activate();
                trueForward = Forward;
                beamOn = Time.time;
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "enableharrass": harass = true; return true;
                    case "disableharrass": harass = false; return true;
                    case "activate": beamAllowed = true; break;
                }
                return base.Input(input, parameter, activator, caller);
            }

            protected override void TurnOff()
            {
                DropBeam();
                beamOn = Time.time + 1f;
                beamAllowed = false;
                base.TurnOff();
            }

            private void DropBeam()
            {
                beam?.Remove();
                beam = null;
            }

            internal override void Tick()
            {
                base.Tick();
                if (!beamAllowed || Time.time < nextBeam) return;
                nextBeam = Time.time + .025f;
                if (beam == null)
                {
                    if (Time.time < beamOn) return;
                    beam = new MapBeam(Map, "effects/blueblacklargebeam", Color.white, 3f, 0f);
                    beam.Bright(1f, 0f);
                }
                Vector3 from = Barrel, to = from + Forward * (1900f * SourceBsp.Units);
                if (Map.MapTrace(from, to, out var hit, Ignored)) to = hit.point;
                beam.Points(from, to);
                if (!AimAtPosition) TargetPosition = to;
            }

            protected override void PostThink()
            {
                FireRate = 1.5f;
                if (Target) { AimAtPosition = false; return; }
                if (Time.time <= nextSweep) return;
                AimAtPosition = true;
                float unit = SourceBsp.Units;
                bool bully = harass && Map.Player &&
                    Vector3.Dot(trueForward, (BodyTarget(Map.Player.transform) - GunOrigin).normalized) >= .9f;
                Vector3 want = bully ? Map.EyesOf(Map.Player.transform) : GunOrigin + trueForward * (1900f * unit);
                // HL2: rerolls spots that bullets reach but eyes don't. both use the same colliders over here, so the first one wins.
                TargetPosition = want + new Vector3(Random.Range(-48f, 48f), bully ? Random.Range(16f, 48f) : Random.Range(-48f, 48f),
                    Random.Range(-48f, 48f)) * unit;
                nextSweep = Time.time + (bully ? Random.Range(.25f, .75f) : Random.Range(1f, 3f));
            }

            protected override void Shoot(int bullets, Vector3 from, Vector3 forward, Transform shooter, bool exact)
            {
                if (AimAtPosition) return;
                if (Target)
                {
                    Vector3 straight = (BodyTarget(Target) - from).normalized;
                    if (Vector3.Dot(straight, forward) >= .97f) forward = straight;
                    if (Map.IsLocalPlayer(Target.gameObject)) Fire("OnShotAtPlayer");
                }
                base.Shoot(bullets, from, forward, shooter, exact);
                Tracer(from, forward);
                DropBeam();
                beamOn = Time.time + .2f;
                nextSweep = Time.time + Random.Range(1, 3);
            }

            private void Tracer(Vector3 from, Vector3 forward)
            {
                Vector3 to = from + forward * (8192f * SourceBsp.Units);
                if (Map.MapTrace(from, to, out var hit, Ignored)) to = hit.point;
                // HL2: Weapon_Combine_Ion_Cannon is a pcf effect. this is the same flash with a beam and no particles.
                var streak = new MapBeam(Map, "effects/blueblacklargebeam", new Color(.6f, .8f, 1f), 12f, 12f);
                streak.Points(from, to);
                float end = Time.time + .15f;
                Map.Chore(() =>
                {
                    float left = (end - Time.time) / .15f;
                    if (left <= 0f) { streak.Remove(); return false; }
                    streak.Bright(left);
                    return true;
                });
                if (!Map.PlayerEye) return;
                Vector3 eye = Map.PlayerEye.position, line = to - from;
                Vector3 near = from + line * Mathf.Clamp01(Vector3.Dot(eye - from, line) / Mathf.Max(1e-6f, line.sqrMagnitude));
                float miss = Vector3.Distance(eye, near) / SourceBsp.Units;
                if (miss is >= 10f and <= 120f) SourceGameHooks.Shake(near, 10f, 60f, .3f, 120f * SourceBsp.Units);
            }

            internal override void Removed()
            {
                DropBeam();
                base.Removed();
            }
        }

        // weapon_rpg.cpp CMissile with no laser. target makes it steer, null makes it dumb.
        internal void FireMissile(Vector3 from, Vector3 velocity, float damage, float radius, GameObject owner, Func<Vector3, Vector3, Vector3> steer,
            params Transform[] ignored) => FireMissile(from, velocity, damage, radius, owner, steer, null, ignored);

        // done says when it's had enough of flying and wants to go off right there.
        internal void FireMissile(Vector3 from, Vector3 velocity, float damage, float radius, GameObject owner, Func<Vector3, Vector3, Vector3> steer,
            Func<bool> done, params Transform[] ignored)
        {
            var body = visualGeometry?.SpawnModel("models/weapons/w_missile.mdl", 0, from, Quaternion.identity) ?? new GameObject();
            body.name = "map missile";
            body.transform.SetParent(transform, true);
            body.transform.position = from;
            Vector3 position = from;
            float grace = Time.time + 60f;
            var trail = HL2FXLibrary.Ready ? HL2FXLibrary.Instance.CreateRocketTrail(body.transform) : null;
            if (trail != null)
            {
                trail.opacity = .2f;
                trail.spawnRate = 100f;
                trail.particleLifetime = .5f;
                trail.startSize = 8f;
                trail.endSize = 32f;
                trail.spawnRadius = 4f;
                trail.minSpeed = 2f;
                trail.maxSpeed = 16f;
                trail.SetLifetime(60f);
            }
            var roar = LoopSound("Missile.Ignite", body.transform);
            if (roar) roar.loop = false;
            LoopSound("Missile.Accelerate", body.transform);
            Point();
            Chore(() =>
            {
                if (!body) { trail?.Remove(); return false; }
                if (steer != null)
                {
                    velocity = steer(position, velocity);
                    Point();
                }
                Vector3 next = position + velocity * Time.fixedDeltaTime;
                bool hit = MapTrace(position, next, out var wall, ignored);
                if (!hit && Time.time < grace && done?.Invoke() != true)
                {
                    position = next;
                    body.transform.position = position;
                    return true;
                }
                Vector3 at = hit ? wall.point + wall.normal * (8f * SourceBsp.Units) : next;
                trail?.Remove();
                Destroy(body);
                if (hit) HurtMapActor(wall.collider, damage, owner);
                Boom(at, damage);
                MapBlast(at, radius, damage, owner);
                return false;
            });

            void Point()
            {
                if (velocity.sqrMagnitude > 1e-6f)
                    body.transform.rotation = Quaternion.LookRotation(velocity) * Quaternion.AngleAxis(-90f, Vector3.up);
            }
        }

        // the bang everybody recognises. damage is somebody else's department.
        internal void Boom(Vector3 at, float magnitude)
        {
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Explosion(at, magnitude);
            MapSound("BaseExplosionEffect.Sound", at, gameObject);
            if (visualGeometry != null && WorldTrace(at, at + Vector3.down * (64f * SourceBsp.Units), out var floor))
                visualGeometry.ProjectDecal("decals/scorch" + Random.Range(1, 4), floor.point, new SourceGeometry.DecalBatch());
        }

        private static float Bias(float x, float amount) => x <= 0f ? 0f : Mathf.Pow(x, Mathf.Log(amount) * -1.4427f);

        // func_tank.cpp:3254 CMortarShell. two columns of light and then you're dead.
        internal void MortarShell(Vector3 from, Vector3 target, Vector3 direction, float delay, float warning, string warnSound, GameObject owner)
        {
            float unit = SourceBsp.Units;
            Vector3 normal = Vector3.up;
            if (WorldTrace(target - direction * (8f * unit), target + direction * (128f * unit), out var surface)) { target = surface.point; normal = surface.normal; }
            if (WorldTrace(target + normal * unit, target + normal * unit + Vector3.down * (256f * unit), out var floor))
            {
                target = floor.point + normal * (16f * unit);
                normal = floor.normal;
            }
            Vector3 skew = Flat(target - from), up = Vector3.up * (7500f * unit);
            var outer = new MapBeam(this, "sprites/laserbeam", new Color(16 / 255f, 16 / 255f, 8 / 255f), 64f, 64f);
            var inner = new MapBeam(this, "sprites/laserbeam", Color.white, 8f, 8f);
            outer.Points(from, from + skew * .1f + up);
            inner.Points(from, from + skew * .1f + up);
            MapBeam fallOuter = null, fallInner = null;
            Vector3 sky = target - skew * .25f + up;
            // only when it can actually come out of the sky.
            if (!WorldTrace(target, sky, out _))
            {
                fallOuter = new MapBeam(this, "sprites/laserbeam", new Color(16 / 255f, 16 / 255f, 8 / 255f), 32f, 32f);
                fallInner = new MapBeam(this, "sprites/laserbeam", Color.white, 4f, 4f);
                fallOuter.Points(target, sky);
                fallInner.Points(target, sky);
            }
            float start = Time.time, impact = start + delay, warn = impact - warning, faded = 0f;
            bool warned = false, told = false;
            Beams(0f, 0f);
            Chore(() =>
            {
                float now = Time.time;
                if (faded > 0f)
                {
                    float left = 1f - (now - faded);
                    if (left <= 0f)
                    {
                        outer.Remove(); inner.Remove(); fallOuter?.Remove(); fallInner?.Remove();
                        return false;
                    }
                    Beams(Bias(left, .1f), Bias(left, .25f));
                    return true;
                }
                if (!told && now > warn - .5f)
                {
                    told = true;
                    InsertAiSound(target, DangerSound, 437.5f, impact - now + .15f);
                }
                float life = Mathf.Clamp01(1f - (impact - now) / Mathf.Max(.001f, delay));
                Beams(Bias(life, .75f), Bias(life, .1f));
                if (!warned && now > warn)
                {
                    warned = true;
                    MapSound(warnSound, target, owner, 1f, true);
                }
                if (now <= impact) return true;
                if (WorldTrace(target, target + Vector3.down * (128f * unit), out var ground))
                {
                    visualGeometry?.ProjectDecal("decals/scorch" + Random.Range(1, 4), ground.point, new SourceGeometry.DecalBatch());
                    if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.AR2Explosion(ground.point, ground.normal, 175f);
                }
                MapSound("Weapon_Mortar.Impact", target, owner);
                SourceGameHooks.Shake(target, 10f, 60f, 1f, 550f * unit);
                MapBlast(target, 350f, 50f, owner);
                faded = now;
                return true;
            });

            void Beams(float a, float b)
            {
                outer.Bright(a); outer.Width(64f * a, 64f * a);
                inner.Bright(a); inner.Width(8f * a, 8f * a);
                fallOuter?.Bright(b); fallOuter?.Width(32f * b, 32f * b);
                fallInner?.Bright(b); fallInner?.Width(8f * b, 8f * b);
            }
        }
    }
}
