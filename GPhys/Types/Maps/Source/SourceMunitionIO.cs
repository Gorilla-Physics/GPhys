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
using GPhys.Abstracts;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        internal enum HandUse { Grab, Drop, Launch, Punt }

        private static Logic MunitionLogic(string kind) => kind switch
        {
            "npc_grenade_frag" => new FragGrenade(),
            "grenade_helicopter" => new HelicopterBomb(),
            "env_flare" => new Flare(),
            "env_alyxemp" => new AlyxEmp(),
            "npc_launcher" => new Launcher(),
            _ => null
        };

        internal static bool IsMineKind(string kind) => kind is "combine_mine" or "bounce_bomb" or "combine_bouncemine";

        // the gravity gun and the physgun telling the map what they just did to its stuff.
        private static event Action<Rigidbody, HandUse> MapHands;
        internal static void WeaponHands(Rigidbody body, HandUse use)
        {
            if (body) MapHands?.Invoke(body, use);
        }

        // props.cpp CPhysicsProp::OnPhysGunPickup and OnPhysGunDrop.
        private void OnWeaponHands(Rigidbody body, HandUse use)
        {
            if (ActorOf(body.gameObject) is not { Removed: false } actor || actor.Logic is not Buster && !body.transform.IsChildOf(transform)) return;
            actor.Logic?.Handled(use, currentPlayer);
            if (!actor.Entity.Kind.StartsWith("prop_", StringComparison.Ordinal) && actor.Entity.Kind is not ("func_physbox" or "func_physbox_multiplayer" or "weapon_striderbuster")) return;
            switch (use)
            {
                case HandUse.Drop: Fire(actor, "OnPhysGunDrop", currentPlayer); break;
                case HandUse.Grab:
                    Fire(actor, "OnPhysGunPickup", currentPlayer);
                    Fire(actor, "OnPhysGunOnlyPickup", currentPlayer);
                    break;
                case HandUse.Punt:
                    Fire(actor, "OnPhysGunPickup", currentPlayer);
                    Fire(actor, "OnPhysGunPunt", currentPlayer);
                    break;
            }
        }

        private sealed class HitRelay : MonoBehaviour
        {
            internal Action<Collision> Hit;
            private void OnCollisionEnter(Collision contact) => Hit?.Invoke(contact);
        }

        // something with a body that sits there until it goes bang.
        internal abstract class Munition : Logic
        {
            protected Rigidbody Body;
            protected GameObject Model;
            protected float Health = 1f;
            protected bool Gone;
            internal override bool TakesHits => !Gone && Alive;

            protected void Build(string model, float mass, float size)
            {
                float u = SourceBsp.Units;
                Model = Map.visualGeometry?.SpawnModel(model, 0, Pose.position, FacingOf(Actor) * Quaternion.Euler(0, -90f, 0), true);
                if (Model) Model.transform.SetParent(Pose, true);
                if (!Model || !Model.GetComponentInChildren<Collider>())
                    Pose.gameObject.AddComponent<BoxCollider>().size = Vector3.one * (size * 2f * u);
                Body = Pose.gameObject.AddComponent<Rigidbody>();
                Body.mass = mass;
                Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                Map.WaterPhysics?.Configure(Body, Actor.Entity);
                Map.RegisterPhysicsObject?.Invoke(Body);
                Pose.gameObject.AddComponent<HitRelay>().Hit = Bump;
            }

            protected virtual void Bump(Collision contact) { }

            // ExplosionCreate and UTIL_Remove.
            protected void Blow(float damage, float radius, GameObject attacker, float shake = 0f, float shakeRadius = 0f)
            {
                if (Gone) return;
                Gone = true;
                Vector3 at = Pose.position;
                foreach (var part in Pose.GetComponentsInChildren<Collider>()) part.enabled = false;
                Map.Boom(at, damage);
                Map.MapBlast(at, radius, damage, attacker, Actor);
                if (shake > 0f) SourceGameHooks.Shake(at, shake, 150f, 1f, shakeRadius * SourceBsp.Units);
                Map.RemoveActor(Actor, attacker);
            }
        }

        // hl2/grenade_frag.cpp
        internal sealed class FragGrenade : Munition
        {
            private const float Blip = 1f, FastBlip = .3f, Warning = 1.5f;
            private float detonate = -1f, warn, nextBlip;
            private bool warned;
            private Puff glow, trailTip;
            private GameObject thrower;
            internal bool Armed => detonate > 0f;

            internal override void Spawn()
            {
                Build("models/weapons/w_grenade.mdl", 5f, 4f);
                Sound();
                nextBlip = Time.time + Blip;
            }

            private void Sound() => Map.MapSound("Grenade.Blip", Pose.position, Pose.gameObject);

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input == "sethealth")
                {
                    if (TryNumber(parameter, out float health) && health <= 0f) Detonate();
                    return true;
                }
                if (input != "settimer") return false;
                TryNumber(parameter, out float delay);
                detonate = Time.time + delay;
                warn = Time.time + delay - Warning;
                if (glow != null) return true;
                glow = Map.AddPuff("sprites/redglow1", new Vector3(0, 4f * SourceBsp.Units, 0));
                glow.Space = Pose;
                glow.Die = float.PositiveInfinity;
                glow.StartSize = 6.4f;
                glow.StartAlpha = 200f / 255f;
                return true;
            }

            internal override void Tick()
            {
                if (detonate <= 0f) return;
                if (Time.time > detonate)
                {
                    Detonate();
                    return;
                }
                if (!warned && Time.time >= warn)
                {
                    warned = true;
                    Map.InsertAiSound(Pose.position, DangerSound, 400f, 1.5f, Pose);
                }
                if (Time.time > nextBlip)
                {
                    Sound();
                    nextBlip = Time.time + (warned ? FastBlip : Blip);
                }
                // sprites/bluelaser1 trail, 8 wide down to 1 over half a second.
                if (trailTip != null && Vector3.Distance(trailTip.Position, Pose.position) < 2f * SourceBsp.Units) return;
                trailTip = Map.AddPuff("sprites/bluelaser1", Pose.position);
                trailTip.Color = Color.red;
                trailTip.Die = .5f;
                trailTip.StartSize = 4f;
                trailTip.EndSize = .5f;
            }

            internal override void Handled(HandUse use, GameObject player)
            {
                if (use is HandUse.Grab or HandUse.Punt) thrower = player;
            }

            internal override bool Hurt(float damage, Hit kind, Vector3 from, GameObject attacker)
            {
                if (kind is not (Hit.Blast or Hit.Burn) || (Health -= damage) > 0f) return false;
                Detonate();
                return true;
            }

            private void Detonate() => Blow(75f, 250f, thrower ? thrower : Pose.gameObject);

            internal override void Removed() { if (glow != null) glow.Die = 0f; }
        }

        // npc_attackchopper.cpp CGrenadeHelicopter, the episodic one.
        internal sealed class HelicopterBomb : Munition
        {
            private const uint Mega = 1, Dud = 1 << 16;
            private const string Skinned = "models/combine_helicopter/helicopter_bomb01.mdl";
            private bool dud, active, touchy, picked, lit;
            private float lifetime = 5f, detonate, blink, nextBlink;
            private AudioSource ping;
            private GameObject owner;
            internal bool Active => active;

            internal override void Spawn()
            {
                dud = HasFlag(Dud);
                Build(Skinned, 100f, 12.5f);
                if (dud) Skin(1);
            }

            private void Skin(int skin)
            {
                if (Model) Map.visualGeometry?.SetModelSkin(Model, Skinned, skin);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                if (input != "explodein") return false;
                TryNumber(parameter, out lifetime);
                if (dud) Skin(0);
                dud = active = false;
                Arm("NPC_AttackHelicopterGrenade.Ping");
                return true;
            }

            private void Arm(string sound)
            {
                if (active || dud) return;
                active = true;
                detonate = Time.time + lifetime;
                blink = nextBlink = detonate - 2f;
                if (ping) Destroy(ping.gameObject);
                if (!HasFlag(Mega)) ping = Map.LoopSound(sound, Pose);
            }

            internal override void Tick()
            {
                if (!active) return;
                if (Time.time >= detonate) { Explode(); return; }
                if (ping) ping.pitch = Mathf.Lerp(1f, 1.4f, 1f - (detonate - Time.time));
                if (Time.time < blink || Time.time < nextBlink) return;
                nextBlink = Time.time + (Time.time >= detonate - 1f ? .1f : .2f);
                Skin((lit = !lit) ? 1 : 0);
                Map.InsertAiSound(Pose.position, DangerSound, 120f, .2f, Pose);
            }

            protected override void Bump(Collision contact)
            {
                if (Gone) return;
                Arm("NPC_AttackHelicopterGrenade.Ping");
                bool world = !contact.rigidbody && !contact.collider.GetComponentInParent<GNPC>();
                if (world && contact.relativeVelocity.magnitude > 400f * SourceBsp.Units)
                    Map.MapSound("NPC_AttackHelicopterGrenade.HardImpact", Pose.position, Pose.gameObject);
                if (touchy || SourceGameHooks.IsVehicle(contact.collider)) Map.Chore(() => { if (!Gone && Alive) Explode(); return false; });
            }

            internal override void Handled(HandUse use, GameObject player)
            {
                if (use == HandUse.Launch) touchy = true;
                if (use != HandUse.Grab || picked) return;
                picked = true;
                dud = active = false;
                Skin(0);
                owner = player;
                Arm("NPC_AttackHelicopterGrenade.PingCaptured");
                Fire("OnPhysGunOnlyPickup", player);
            }

            // episodic bombs shrug off everything.
            internal override bool TakesHits => false;

            private void Explode() => Blow(30f, 275f, owner ? owner : Pose.gameObject, HasFlag(Mega) ? 25f : 15f, HasFlag(Mega) ? 3000f : 1000f);
        }

        // hl2/weapon_flaregun.cpp CFlare and client/hl2/c_te_flare.cpp.
        internal sealed class Flare : Logic
        {
            private const uint NoLight = 1, NoSmoke = 2, Infinite = 4, StartOff = 8;
            private const float LaunchSpeed = 1500f, Decay = 10f, Gravity = 600f;
            private float burnOut, scale, started, fadeFrom = -1f, nextSpark;
            private bool lit, smoke, flying;
            private Vector3 velocity;
            private AudioSource burn;
            private Light glow;
            private GameObject model;
            private Puff red, yellow;
            private Pulse smokes;
            internal bool Lit => lit;
            internal bool Flying => flying;
            internal Vector3 Velocity => velocity;

            internal override void Spawn()
            {
                scale = Number("scale", 1f);
                smoke = !HasFlag(NoSmoke);
                burnOut = HasFlag(Infinite) ? -1f : Time.time + 30f;
                model = Map.visualGeometry?.SpawnModel("models/weapons/flare.mdl", 0, Pose.position, FacingOf(Actor) * Quaternion.Euler(0, -90f, 0));
                if (model) model.transform.SetParent(Pose, true);
                if (!HasFlag(NoLight))
                {
                    glow = new GameObject("flare light").AddComponent<Light>();
                    glow.transform.SetParent(Pose, false);
                    glow.type = LightType.Point;
                    glow.enabled = false;
                }
                lit = !HasFlag(StartOff);
                if (model) model.SetActive(lit);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                TryNumber(parameter, out float number);
                switch (input)
                {
                    case "start": Start(number); return true;
                    case "die":
                        burnOut = Time.time + number;
                        return true;
                    case "launch":
                        Start(HasFlag(Infinite) ? -1f : 8f);
                        velocity = FacingOf(Actor) * Vector3.forward * (number == 0f ? LaunchSpeed : number);
                        flying = true;
                        return true;
                    default: return false;
                }
            }

            private void Start(float seconds)
            {
                burnOut = seconds > 0f ? Time.time + seconds : -1f;
                lit = true;
                started = Time.time;
                fadeFrom = -1f;
                if (model) model.SetActive(true);
                if (!burn) burn = Map.LoopSound("Weapon_FlareGun.Burn", Pose, 0f);
            }

            internal override void Tick()
            {
                float left = burnOut < 0f ? float.PositiveInfinity : burnOut - Time.time;
                if (left < 0f)
                {
                    Map.RemoveActor(Actor, null);
                    return;
                }
                if (burn)
                {
                    float up = Mathf.Clamp01((Time.time - started) / 2f);
                    burn.volume = .8f * up;
                    burn.pitch = Mathf.Lerp(.6f, 1f, up);
                    if (left <= Decay)
                    {
                        if (fadeFrom < 0f) fadeFrom = left;
                        float down = Mathf.Clamp01(left / Mathf.Max(.01f, fadeFrom));
                        burn.volume *= down;
                        burn.pitch = Mathf.Lerp(.6f, burn.pitch, down);
                    }
                }
                if (!lit) return;
                bool wet = Map.WaterPhysics != null && Map.WaterPhysics.Contains(Pose.position);
                if (wet) smoke = false;
                else if (Time.time >= nextSpark)
                {
                    nextSpark = Time.time + .1f;
                    if (Random.Range(0, 9) == 1 && HL2FXLibrary.Ready) HL2FXLibrary.Instance.Sparks(Pose.position, 1, 1, Vector3.up);
                }
                Burn(scale * Mathf.Min(1f, left / 10f));
            }

            private void Burn(float size)
            {
                if (size < .01f)
                {
                    Douse();
                    return;
                }
                float u = SourceBsp.Units;
                if (glow)
                {
                    float tint = Random.Range(32, 65) / 255f;
                    glow.enabled = true;
                    glow.color = new Color(1f, tint, tint);
                    glow.range = size * Random.Range(110f, 128f) * u * 2f;
                    glow.intensity = 2f;
                }
                float dt = Time.deltaTime;
                while (smoke && smokes.Next(ref dt, 8f))
                {
                    var puff = Map.AddPuff("particle/particle_smokegrenade", Pose.position + Vector3.up * (size * 4f * u), false);
                    puff.Velocity = new Vector3(Random.Range(-16f, 16f), Random.Range(8f, 16f) + 32f, Random.Range(-16f, 16f));
                    puff.Color = new Color(1f, 48f / 255f, 48f / 255f);
                    puff.StartAlpha = Random.Range(64, 91) / 255f;
                    puff.StartSize = Random.Range(2, 5);
                    puff.EndSize = puff.StartSize * 8f;
                    puff.Roll = Random.Range(0f, 360f);
                    puff.Spin = Random.Range(-30f, 30f);
                }
                red ??= Endless("effects/redflare");
                yellow ??= Endless("effects/yellowflare_noz");
                Vector3 jitter = new(Random.Range(-.5f, .5f), Random.Range(-.5f, .5f), Random.Range(-.5f, .5f));
                red.Position = Pose.position + jitter * (size * u);
                float bright = Random.Range(100, 129) / 255f;
                red.Color = new Color(bright, bright, bright);
                red.StartAlpha = red.EndAlpha = bright;
                red.StartSize = red.EndSize = size * Random.Range(32, 49);
                if (Random.Range(0, 5) == 3) red.Roll += Random.Range(2, 9);
                yellow.Position = Pose.position + jitter * (2f * size * u);
                yellow.StartSize = yellow.EndSize = size * Random.Range(2, 5);
                yellow.Roll = Random.Range(0, 360);
            }

            private Puff Endless(string texture)
            {
                var puff = Map.AddPuff(texture, Pose.position);
                puff.Die = float.PositiveInfinity;
                puff.Life = 0f;
                puff.EndAlpha = 1f;
                return puff;
            }

            private void Douse()
            {
                if (glow) glow.enabled = false;
                if (red != null) red.Die = 0f;
                if (yellow != null) yellow.Die = 0f;
                red = yellow = null;
            }

            // MOVETYPE_FLYGRAVITY with MOVECOLLIDE_FLY_BOUNCE. it never gets a touch function out of the Launch input, so no burning people.
            internal override void FixedTick()
            {
                if (!flying) return;
                float dt = Time.fixedDeltaTime, u = SourceBsp.Units;
                velocity.y -= Gravity * dt;
                Vector3 from = Pose.position, move = velocity * (dt * u);
                if (!Map.MapTrace(from, from + move, out var hit, Pose))
                {
                    Pose.position = from + move;
                    return;
                }
                Pose.position = hit.point + hit.normal * (.5f * u);
                velocity = Vector3.Reflect(velocity, hit.normal) * .9f;
                if (hit.normal.y > .7f && velocity.sqrMagnitude < 30f * 30f)
                {
                    velocity = Vector3.zero;
                    flying = false;
                }
            }

            internal override void Removed() => Douse();
        }

        // hl2/env_alyxemp.cpp plus its client half. alyx' little zapper.
        internal sealed class AlyxEmp : Logic
        {
            private enum State { Off, Charging, Discharging }
            private const string Spark = "effects/ar2_altfire1b";
            private State state;
            private float duration, start;
            private Actor target;
            private MapBeam beam;
            private Pulse sparks;
            internal bool Zapping => beam != null;
            internal Actor Target => target;
            internal string Current => state.ToString();

            internal override void Activate() => Aim(Keys.Get("target"), null, null);

            private void Aim(string name, GameObject activator, GameObject caller)
            {
                target = name.Length == 0 ? null : Map.FindTarget(name, activator, caller);
                if (name.Length > 0 && target == null) Log.Chatty($"[Source] emp {Keys.Get("targetname")} can't find '{name}'.");
            }

            private void Go(State next, float seconds, string sound)
            {
                state = next;
                if (seconds >= 0f) duration = seconds;
                start = Time.time;
                Map.MapSound(sound, Pose.position, Pose.gameObject);
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                TryNumber(parameter, out float seconds);
                switch (input)
                {
                    case "startcharge": Go(State.Charging, seconds, "AlyxEmp.Charge"); return true;
                    case "startdischarge":
                        Go(State.Discharging, -1f, "AlyxEmp.Discharge");
                        if (beam != null || target is not { Removed: false }) return true;
                        beam = new MapBeam(Map, "effects/laser1", Color.white, 4f, 8f);
                        beam.Noise(16f);
                        Vector3 at = CenterOf(target);
                        if (HL2FXLibrary.Ready)
                            HL2FXLibrary.Instance.GaussExplosion(at - (Pose.position - at).normalized * (4f * SourceBsp.Units), Random.onUnitSphere);
                        return true;
                    case "stop":
                        Go(State.Off, seconds, "AlyxEmp.Stop");
                        Cut();
                        return true;
                    case "settargetent": Aim(parameter, activator, caller); return true;
                    default: return false;
                }
            }

            private void Cut()
            {
                beam?.Remove();
                beam = null;
            }

            internal override void Tick()
            {
                if (beam != null)
                {
                    if (target is { Removed: false } && target.Object) beam.Points(BodyObject(target).transform.position, Pose.position);
                    else Cut();
                }
                if (state == State.Off) return;
                float full = duration == 0f ? 0f : Mathf.Clamp01((Time.time - start) / duration), dt = Time.deltaTime;
                if (state == State.Charging && full <= 0f) return;
                while (sparks.Next(ref dt, 32f))
                {
                    if (state == State.Charging)
                    {
                        Glow(.1f, full, 2f * full, 4f * full);
                        continue;
                    }
                    Glow(.25f, 64f / 255f, 16f, 0f);
                    Glow(.1f, 128f / 255f, 0f, 8f);
                    Glow(.2f, 1f, 4f, 0f).Velocity = new Vector3(Random.Range(-32f, 32f), Random.Range(-32f, 32f), Random.Range(-32f, 32f));
                }
            }

            private Puff Glow(float die, float alpha, float from, float to)
            {
                var puff = Map.AddPuff(Spark, Pose.position);
                puff.Die = die;
                puff.Color = new Color(alpha, alpha, alpha);
                puff.StartAlpha = alpha;
                puff.StartSize = from;
                puff.EndSize = to;
                puff.Roll = Random.Range(0, 360);
                return puff;
            }

            internal override void Removed() => Cut();
        }

        // hl2/npc_launcher.cpp, grenade_homer.cpp and grenade_pathfollower.cpp.
        internal sealed class Launcher : Mob
        {
            private const uint CheckSight = 1 << 16;
            private const float Rest = 3f;
            private bool on, forced;
            private float nextAttack, nextThink;
            private Transform authored;
            internal override AiClass Class => AiClass.None;
            internal override bool TakesHits => false;

            internal override void Spawn()
            {
                Health = 1f;
                LookDistance = Number("maxrange") * SourceBsp.Units;
                on = Number("starton") != 0f;
                if (Number("homingstrength") > 100f) Log.Warn("[Source] npc_launcher homing strength only goes to 100.");
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input)
                {
                    case "turnon":
                        on = true;
                        nextAttack = nextThink = 0f;
                        return true;
                    case "turnoff": on = false; return true;
                    case "loscheckon": Actor.Entity.Keys["spawnflags"] = (Actor.Entity.SpawnFlags | CheckSight).ToString(); return true;
                    case "loscheckoff": Actor.Entity.Keys["spawnflags"] = (Actor.Entity.SpawnFlags & ~CheckSight).ToString(); return true;
                    case "setenemyentity":
                        authored = IsPlayerName(parameter) ? Map.Player ? Map.Player.transform : null :
                            BodyObject(Map.FindTarget(parameter, activator, caller)) is { } body && body ? body.transform : null;
                        return true;
                    case "clearenemyentity": authored = null; return true;
                    case "fireonce":
                        nextAttack = 0f;
                        if (Keys.Get("pathcornername").Length > 0) Launch(null);
                        else Think();
                        return true;
                    default: return base.Input(input, parameter, activator, caller);
                }
            }

            // no view cone, but the range and the optional sight check are real.
            protected override bool InView(Transform target)
            {
                float distance = Vector3.Distance(Pose.position, target.position) / SourceBsp.Units;
                return distance >= Number("minrange") && distance <= Number("maxrange");
            }

            protected override bool Sees(Transform target) => !HasFlag(CheckSight) ||
                !Map.MapTrace(Pose.position + Vector3.up * (.2f * Number("launchspeed") * SourceBsp.Units), target.position, out var hit, Pose) ||
                Map.TraceReaches(hit, target);

            // CLASS_NONE has no enemies of its own, only what a relationship or the map hands it.
            internal override void Tick()
            {
                if (!on || Time.time < nextThink) return;
                nextThink = Time.time + .1f;
                Think();
            }

            private void Think()
            {
                if (Time.time <= nextAttack) return;
                var target = authored;
                if (!target)
                {
                    CheckEnemy();
                    Look();
                    target = Enemy;
                }
                if (!target) return;
                Launch(target);
                Fire("OnLaunch", target.gameObject);
                nextAttack = Time.time + Number("launchdelay");
            }

            private void Launch(Transform target)
            {
                nextAttack = Time.time + Rest;
                string path = Keys.Get("pathcornername");
                if (path.Length > 0) new PathRocket(this, path);
                else new HomingRocket(this, target);
                Map.MapSound(Keys.Get("launchsound"), Pose.position, Pose.gameObject);
                if (Number("launchsmoke") != 0f && HL2FXLibrary.Ready) HL2FXLibrary.Instance.Smoke(Pose.position, 2.5f, 6);
            }

            private abstract class Rocket
            {
                protected readonly Launcher Owner;
                protected readonly SourceEntityIO Map;
                protected Vector3 Position, Velocity; // source units a second
                protected HL2FXLibrary.RocketTrail Trail;
                protected readonly GameObject Body;
                private readonly float damage, radius;
                private float nextSound;
                private AudioSource whine;

                protected Rocket(Launcher owner)
                {
                    Owner = owner;
                    Map = owner.Map;
                    Position = owner.Pose.position;
                    damage = owner.Number("damage");
                    radius = owner.Number("damageradius");
                    Body = Map.visualGeometry?.SpawnModel(owner.Keys.Get("missilemodel"), 0, Position, Quaternion.identity) ?? new GameObject();
                    Body.name = "map missile";
                    Body.transform.SetParent(Map.transform, true);
                    Body.transform.position = Position;
                }

                protected void Point()
                {
                    if (Velocity.sqrMagnitude > 1e-4f)
                        Body.transform.rotation = Quaternion.LookRotation(Velocity) * Quaternion.AngleAxis(-90f, Vector3.up);
                }

                protected abstract void Steer();

                protected bool Fly()
                {
                    if (!Body) { Trail?.Remove(); return false; }
                    if (Time.time > nextSound)
                    {
                        nextSound = Time.time + 1f;
                        if (whine) Destroy(whine.gameObject);
                        whine = Map.MapSound(Owner.Keys.Get("flysound"), Position, Body);
                        if (whine) whine.transform.SetParent(Body.transform, true);
                    }
                    Steer();
                    Point();
                    Vector3 next = Position + Velocity * (Time.fixedDeltaTime * SourceBsp.Units);
                    bool hit = Map.MapTrace(Position, next, out var wall, Owner.Pose);
                    if (!hit)
                    {
                        Position = next;
                        Body.transform.position = next;
                        if (Vector3.Distance(Position, Owner.Pose.position) < 32768f * SourceBsp.Units) return true;
                        Trail?.Remove();
                        Destroy(Body);
                        return false;
                    }
                    Trail?.Remove();
                    Destroy(Body);
                    var shooter = Owner.Alive ? Owner.Pose.gameObject : Map.gameObject;
                    Vector3 at = wall.point + wall.normal * (2f * SourceBsp.Units);
                    Map.HurtMapActor(wall.collider, damage, shooter);
                    Map.Boom(at, damage);
                    SourceGameHooks.Shake(at, 25f, 150f, 1f, 750f * SourceBsp.Units);
                    Map.InsertAiSound(at, DangerSound, 400f, .2f, Map.transform);
                    Map.MapBlast(at, radius, damage, shooter);
                    return false;
                }

                protected void Smoke(Color start, Color end, float opacity, float rate, float life, float spread, float slow, float fast)
                {
                    Trail = HL2FXLibrary.Ready ? HL2FXLibrary.Instance.CreateRocketTrail(Body.transform) : null;
                    if (Trail == null) return;
                    Trail.startColor = start;
                    Trail.endColor = end;
                    Trail.opacity = opacity;
                    Trail.spawnRate = rate;
                    Trail.particleLifetime = life;
                    Trail.startSize = 8f;
                    Trail.endSize = 16f;
                    Trail.spawnRadius = spread;
                    Trail.minSpeed = slow;
                    Trail.maxSpeed = fast;
                    Trail.SetLifetime(120f);
                }
            }

            private sealed class PathRocket : Rocket
            {
                private readonly float speed;
                private Actor corner;
                private float next;
                private bool falling;

                internal PathRocket(Launcher owner, string path) : base(owner)
                {
                    corner = Map.Find(path);
                    speed = owner.Number("launchspeed");
                    if (corner == null)
                    {
                        Log.Warn($"[Source] npc_launcher {owner.Keys.Get("targetname")} has no path corner '{path}'.");
                        Destroy(Body);
                        return;
                    }
                    Velocity = (corner.Object.transform.position - Position).normalized * speed;
                    Point();
                    next = Time.time + .1f;
                    Smoke(new Color(.65f, .65f, .65f), Color.black, .2f, 100f, .5f, 4f, 2f, 16f);
                    Map.Chore(Fly);
                }

                protected override void Steer()
                {
                    if (falling) Velocity.y -= 600f * Time.fixedDeltaTime;
                    if (Time.time < next) return;
                    next = Time.time + .1f;
                    if (corner is { Removed: false } && corner.Object && Vector3.Distance(Position, corner.Object.transform.position) < 300f * SourceBsp.Units)
                    {
                        corner = Map.Find(corner.Entity.Keys.Get("target"));
                        falling = corner == null;
                    }
                    if (corner is not { Removed: false } || !corner.Object) return;
                    // yes, unnormalized. it speeds up whenever it's already pointing the right way.
                    Velocity = (Velocity.normalized + (corner.Object.transform.position - Position).normalized) * speed;
                }
            }

            private sealed class HomingRocket : Rocket
            {
                private readonly Transform target;
                private readonly float strength, speed, gravity, spin, spinSpeed, spinOffset, ramp, sustain, fall, end, fallTime, rampTime;
                private readonly int smoke;
                private float next;

                internal HomingRocket(Launcher owner, Transform target) : base(owner)
                {
                    this.target = target;
                    strength = Mathf.Min(100f, owner.Number("homingstrength")) * .01f;
                    speed = owner.Number("homingspeed");
                    gravity = owner.Number("gravity");
                    spin = owner.Number("spinmagnitude");
                    spinSpeed = owner.Number("spinspeed");
                    spinOffset = Random.Range(-(int)spinSpeed, (int)spinSpeed + 1);
                    rampTime = owner.Number("homingrampup");
                    fallTime = owner.Number("homingrampdown");
                    ramp = Time.time + owner.Number("homingdelay");
                    sustain = ramp + rampTime;
                    fall = sustain + owner.Number("homingduration");
                    end = fall + fallTime;
                    smoke = (int)owner.Number("smoketrail");
                    Velocity = owner.Pose.up * owner.Number("launchspeed");
                    if (smoke is 1 or 3) Trails();
                    Point();
                    if (target)
                    {
                        float distance = Vector3.Distance(BodyTarget(target), Position) / SourceBsp.Units;
                        Map.InsertAiSound(target.position, DangerSound, 300f, Mathf.Max(.5f, distance / Mathf.Max(1f, Velocity.magnitude)), owner.Pose);
                    }
                    Map.Chore(Fly);
                }

                private void Trails() => Smoke(smoke == 3 ? new Color(.5f, 0f, .5f) : new Color(.75f, .75f, .75f),
                    new Color(.4f, .4f, .4f), .35f, 80f, 2f, 3f, 2f, 10f);

                // AimThink, ten times a second.
                protected override void Steer()
                {
                    if (Time.time < next) return;
                    next = Time.time + .1f;
                    if (target)
                    {
                        float now = Time.time, pull = 0f, wanted = Velocity.magnitude;
                        if (now < ramp) wanted = 0f;
                        else if (now < sustain)
                        {
                            pull = strength * ((now - ramp) / rampTime);
                            wanted = pull * speed;
                        }
                        else if (now < fall) (pull, wanted) = (strength, speed);
                        else if (now < end) (pull, wanted) = (strength * (1f - (now - fall) / fallTime), speed);
                        if (pull > 0f)
                        {
                            Vector3 eye = Map.EyesOf(target), aim = (eye - Position).normalized;
                            if (Vector3.Distance(eye, Position) > 200f * SourceBsp.Units &&
                                Map.MapTrace(Position, Position + Velocity.normalized * (50f * SourceBsp.Units), out var wall, target, Owner.Pose))
                            {
                                Vector3 dodge = -Vector3.Dot(Velocity.normalized, wall.normal) * wall.normal;
                                dodge.y = 0f;
                                aim = (aim + dodge.normalized).normalized;
                            }
                            if (smoke == 2)
                            {
                                if (Trail == null) Trails();
                                if (Trail != null) Trail.particleLifetime = pull * .5f;
                            }
                            wanted = Mathf.Max(wanted, Velocity.magnitude);
                            Velocity = (pull * aim + (1f - pull) * Velocity.normalized).normalized * wanted;
                        }
                    }
                    if (spin > 0f)
                    {
                        float turn = spinSpeed * Time.time + spinOffset;
                        Velocity += new Vector3(spin * Mathf.Sin(turn), -spin * Mathf.Cos(turn), spin * Mathf.Cos(turn));
                    }
                    Velocity.y -= gravity * 600f * Time.deltaTime;
                }
            }
        }
    }
}
