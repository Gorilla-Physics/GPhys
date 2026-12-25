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


using GPhys.PhysNetwork;
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Objects;
using GPhys.Abstracts;
using MoonSharp.Interpreter;
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace GPhys.Types.Lua
{
    public sealed partial class GLuaNPC
    {
        const string BROADCAST = "luab_", PROJECTILE = "luap_";

        internal static readonly (string Name, PossessionKeys Key)[] Keys =
        {
            ("IN_ATTACK", PossessionKeys.Attack), ("IN_ATTACK2", PossessionKeys.Attack2), ("IN_RELOAD", PossessionKeys.Reload),
            ("IN_JUMP", PossessionKeys.Jump), ("IN_DUCK", PossessionKeys.Duck), ("IN_SPEED", PossessionKeys.Speed),
            ("IN_FORWARD", PossessionKeys.Forward), ("IN_BACK", PossessionKeys.Back), ("IN_MOVELEFT", PossessionKeys.Left), ("IN_MOVERIGHT", PossessionKeys.Right)
        };

        bool possessed, broadcasting;
        PossessionKeys keysDown;
        Animator animator;
        int gait, animationBefore;
        float animationEnds, lockEnds;

        bool Mine => NpcPossession.Controls(this);
        bool MovementLocked => Time.time < lockEnds;
        float WalkSpeed => Lua.Number("WalkSpeed", 3f, 0f, 50f);
        float RunSpeed => Lua.Number("RunSpeed", WalkSpeed * 1.6f, 0f, 50f);
        Vector3? ViewOffset => Lua?.Field("ViewOffset").UserData?.Object is Vector3 offset ? transform.position + transform.rotation * offset : null;
        Vector3 ShootPos => Mine ? NpcPossession.Active.Eye : ViewOffset ?? hull.bounds.center;
        Vector3 Aim => Mine ? NpcPossession.Active.PrimaryAimDirection : transform.forward;

        protected internal override bool PossessedMovementLocked => MovementLocked;
        protected internal override float PossessedAttackInterval => Lua.Number("Delay", .4f, .02f, 60f);
        protected internal override float PossessedCameraDistance => Lua.Number("CameraDistance", 0f, 0f, 100f);
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? RunSpeed : WalkSpeed;
        protected internal override Vector3? PossessedEyePosition => ViewOffset;
        internal override bool PossessedFlies => Lua.Field("Flies").CastToBool();

        static bool Used(DynValue answer) => answer.ToScalar() is not { Type: DataType.Boolean, Boolean: false };

        protected internal override void OnPossessed()
        {
            possessed = true;
            keysDown = PossessionKeys.None;
            gait = 0;
            animationEnds = lockEnds = 0f;
            animator = GetComponentInChildren<Animator>(true);
            animationBefore = animator && animator.isInitialized && animator.layerCount > 0 ? animator.GetCurrentAnimatorStateInfo(0).fullPathHash : 0;
            Lua.Call("OnPossessed", Possessor());
        }

        protected internal override void OnPossessionEnded() => Unpossess();

        void Unpossess()
        {
            if (!possessed) return;
            possessed = false;
            keysDown = PossessionKeys.None;
            animationEnds = lockEnds = 0f;
            Vector3 ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (ahead.sqrMagnitude > .0001f) facing = ahead.normalized;
            if (!isDead && gait != 0 && animator && animator.isInitialized && animationBefore != 0 && animator.HasState(0, animationBefore))
                animator.CrossFadeInFixedTime(animationBefore, .14f);
            gait = 0;
            Lua.Call("OnPossessionEnded");
        }

        internal void ScriptReloaded()
        {
            lockEnds = 0f;
            if (possessed) Lua.Call("OnPossessed", Possessor());
        }

        internal override void PossessedInput(PossessionKeys now)
        {
            var changed = now ^ keysDown;
            keysDown = now;
            if (changed != PossessionKeys.None)
                foreach (var (_, key) in Keys)
                {
                    if ((changed & key) == 0) continue;
                    Lua.Call((now & key) != 0 ? "KeyPress" : "KeyRelease", (int)key);
                    if (!possessed) return;
                }
            Lua.Call("PossessedThink");
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            string hook = reload ? "Reload" : "PrimaryAttack";
            return Lua.Has(hook) && Used(Lua.Call(hook, aim));
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim) => Lua.TryCall("SecondaryAttack", out var answer, aim) && Used(answer);

        protected internal override void HitWithPossessedMelee(GNPC target, Vector3 point, Vector3 direction) =>
            target.TakeDamage(15f, GTHealth.DamageType.Slash, point, -direction, name);

        protected internal override bool DrivePossessedGround(Vector3 input, bool sprint, bool jump)
        {
            Drive(input, sprint, jump, false);
            return true;
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            Drive(input, sprint, false, true);
            return true;
        }

        void Drive(Vector3 way, bool sprint, bool jump, bool flying)
        {
            if (Lua.TryCall("PossessedMove", out var moved, way, sprint, jump) && Used(moved) || !possessed || rb.isKinematic) return;
            bool locked = MovementLocked;
            float speed = sprint ? RunSpeed : WalkSpeed;
            Vector3 want = locked ? Vector3.zero : way * speed, ahead = Vector3.ProjectOnPlane(PossessionViewDirection, Vector3.up);
            if (ahead.sqrMagnitude > .0001f) facing = ahead.normalized;
            if (flying) rb.linearVelocity = Vector3.MoveTowards(rb.linearVelocity, want, Mathf.Max(1f, speed) * 8f * Time.fixedDeltaTime);
            else
            {
                float hop = 0f;
                if (jump && !locked)
                {
                    bool grounded = Grounded;
                    bool handled = Lua.TryCall("Jump", out var jumped, way.sqrMagnitude > .01f ? way.normalized : facing, grounded) && Used(jumped);
                    if (!possessed) return;
                    if (!handled && grounded) hop = Lua.Number("JumpHeight", GRAVITY_HOP, 0f, 50f);
                }
                Walk(want, hop);
            }
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(facing), 450f * Time.fixedDeltaTime));
            if (locked || Time.time < animationEnds || Lua.Field("OwnAnimations").CastToBool()) return;
            Vector3 going = rb.linearVelocity;
            if (!flying) going.y = 0f;
            NpcPossession.PlayLocomotion(animator, going.sqrMagnitude > .01f && want != Vector3.zero, sprint && RunSpeed > WalkSpeed, ref gait);
        }

        internal override void AdjustPossessedView(ref Vector3 origin, ref Quaternion turn)
        {
            if (!Lua.TryCall("CalcView", out var answer, origin, turn)) return;
            DynValue at = answer.ToScalar(), look = answer.Type == DataType.Tuple && answer.Tuple.Length > 1 ? answer.Tuple[1] : DynValue.Nil;
            if (at.Type == DataType.Table)
            {
                look = at.Table.Get("angles");
                at = at.Table.Get("origin");
            }
            if (at.UserData?.Object is Vector3 place && Real(place.x + place.y + place.z)) origin = place;
            if (look.UserData?.Object is Quaternion way && Real(way.x + way.y + way.z + way.w) && Quaternion.Dot(way, way) > .01f) turn = way.normalized;
            static bool Real(float number) => !float.IsNaN(number) && !float.IsInfinity(number);
        }

        internal void AddHelpers(GLuaBody lua)
        {
            float Number(CallbackArguments args, int i, float otherwise) =>
                args[i].CastToNumber() is { } number && !double.IsNaN(number) ? Mathf.Clamp((float)number, -1e6f, 1e6f) : otherwise;
            Vector3? Place(CallbackArguments args, int i) => args[i].UserData?.Object is Vector3 at ? at : null;
            object Nothing(Action run) { run(); return null; }

            lua.Offer("IsPossessed", _ => isBeingMindControlled || Remote() != null);
            lua.Offer("GetPossessor", _ => Possessor());
            lua.Offer("EndPossession", _ => Nothing(() => { if (Mine) NpcPossession.Active.Release(); }));
            lua.Offer("KeyDown", args => (keysDown & (PossessionKeys)(int)Number(args, 1, 0f)) != 0);
            lua.Offer("GetMoveInput", _ => Mine ? NpcPossession.Active.MoveInput : Vector3.zero);
            lua.Offer("SetThirdPerson", args => Nothing(() => { if (Mine) NpcPossession.Active.ThirdPerson = args[1].IsNil() || args[1].CastToBool(); }));
            lua.Offer("GetShootPos", _ => ShootPos);
            lua.Offer("GetAimVector", _ => Aim);
            lua.Offer("GetAimPoint", args => AimAt(Number(args, 1, 200f)));
            lua.Offer("GetAimVictim", args => VictimAhead(Number(args, 1, 2f)));
            lua.Offer("IsOnGround", _ => Grounded);
            lua.Offer("LockMovement", args => Nothing(() => lockEnds = args[1].CastToNumber() is { } seconds && !double.IsNaN(seconds) ? Time.time + Mathf.Clamp((float)seconds, 0f, 3600f) : float.MaxValue));
            lua.Offer("UnlockMovement", _ => Nothing(() => lockEnds = 0f));
            lua.Offer("DealDamage", args => Hurt(args[1].ToObject(), Number(args, 2, 10f), Kind(args[3].CastToString(), GTHealth.DamageType.Normal)));
            lua.Offer("MeleeAttack", args =>
            {
                var kind = Kind(args[3].CastToString(), GTHealth.DamageType.Slash);
                var victim = VictimAhead(Number(args, 2, 1.5f));
                return victim != null && Hurt(victim, Number(args, 1, 15f), kind) ? victim : null;
            });
            lua.Offer("FireBullets", args => Nothing(() => Shoot(args[1].IsNil() ? null : args.AsType(1, "FireBullets", DataType.Table).Table)));
            lua.Offer("ShootProjectile", args =>
            {
                Vector3 from = Place(args, 2) ?? ShootPos + Aim * .1f, way = Place(args, 3) ?? AimAt(200f) - from;
                return Launch(args[1], from, way);
            });
            lua.Offer("PlayAnimation", args => PlayAnimation(args[1].CastToString(), Mathf.Clamp(Number(args, 2, .1f), 0f, 5f)));
            lua.Offer("Broadcast", args => Nothing(() => Broadcast(args[1].CastToString(), Place(args, 2) ?? transform.position, Place(args, 3) ?? Aim)));
        }

        RemotePossessionView Remote() => TryGetComponent<RemotePossessionView>(out var view) && view.Following ? view : null;

        object Possessor()
        {
            if (Mine) return GLuaPlayer.Local;
            return Remote() is { } view ? GLuaGorilla.All().FirstOrDefault(p => !p.IsLocal() && p.Rig.Creator?.UserId == view.Owner) : null;
        }

        bool Ahead(float range, float width, out RaycastHit nearest) => Sweep(this, ShootPos, Aim, range, width, out nearest);

        internal static bool Sweep(GNPC from, Vector3 start, Vector3 way, float range, float width, out RaycastHit nearest)
        {
            nearest = default;
            float best = float.PositiveInfinity;
            foreach (var hit in Physics.SphereCastAll(start, width, way, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                if (hit.distance >= best || !RetroPlayerTargets.IsAttackCollider(hit.collider) || from && hit.collider.transform.IsChildOf(from.transform)) continue;
                nearest = hit;
                best = hit.distance;
                if (hit.distance <= 0f) nearest.point = start;
            }
            return nearest.collider;
        }

        Vector3 AimAt(float range)
        {
            range = Mathf.Clamp(range, .01f, 5000f);
            if (isBeingMindControlled) return PossessionAimPoint(Aim, range);
            return Ahead(range, .035f, out var hit) ? hit.point : ShootPos + Aim * range;
        }

        object VictimAhead(float range)
        {
            range = Mathf.Clamp(range, .01f, 5000f);
            if (isBeingMindControlled) return Victim(PossessionAimVictim(Aim, range));
            return Ahead(range, .12f, out var hit) ? Victim(hit.collider.transform) : null;
        }

        internal static object Victim(Transform thing)
        {
            if (!thing) return null;
            if (thing.GetComponentInParent<GNPC>() is { } npc && npc) return npc.IsDead ? null : npc.gameObject;
            if (thing.GetComponentInParent<VRRig>() is { } rig && rig) return rig.isLocal ? GLuaPlayer.Local : new GLuaGorilla(rig);
            return GameBindings.IsPlayer(thing.gameObject) ? GLuaPlayer.Local : null;
        }

        internal static GTHealth.DamageType Kind(string name, GTHealth.DamageType otherwise)
        {
            if (name == null) return otherwise;
            return Enum.TryParse<GTHealth.DamageType>(name, true, out var kind) && Enum.IsDefined(typeof(GTHealth.DamageType), kind) ? kind
                : throw new ScriptRuntimeException($"no kind of damage called '{name}', its {string.Join(", ", Enum.GetNames(typeof(GTHealth.DamageType)))}");
        }

        internal bool Hurt(object victim, float damage, GTHealth.DamageType kind)
        {
            if (IsNetworkReplica || damage <= 0f) return false;
            bool you = victim is GLuaPlayer || victim is GLuaGorilla gorilla && gorilla.IsLocal();
            var thing = you ? null : GLuaLibrary.ObjectOf(victim).transform;
            if (!you) you = Victim(thing) is GLuaPlayer;
            if (!you) return RetroPlayerTargets.DamageTarget(thing, damage, kind, name, this);
            GTHealth.Instance.Damage(damage, kind, name);
            return true;
        }

        void Shoot(Table options)
        {
            var read = new GLuaOptions(options, "FireBullets", "Type", "Damage", "Spread", "Count", "From", "Way");
            if (!Enum.TryParse<BulletType>(read.Text("Type") ?? "Pistol", true, out var type) || !Enum.IsDefined(typeof(BulletType), type))
                throw new ScriptRuntimeException($"no bullet called '{read.Text("Type")}', its {string.Join(", ", Enum.GetNames(typeof(BulletType)))}");
            Vector3 from = read.Thing("From") as Vector3? ?? ShootPos;
            Vector3 way = read.Thing("Way") as Vector3? ?? AimAt(200f) - from;
            float damage = read.Number("Damage", -1f, 0f, 10000f), spread = read.Number("Spread", -1f, 0f, 180f);
            int count = (int)read.Number("Count", 1f, 1f, 32f);
            if (IsNetworkReplica || way.sqrMagnitude < 1e-8f || !(ShootLibrary.Instance is { } guns && guns)) return;
            float strength = damage < 0f ? 1f : damage == 0f ? 0f : guns.ShotDamageMultiplier(type, damage);
            for (int i = 0; i < count; i++)
                guns.FireShot(type, from, from + way, transform, (hit, amount, _) =>
                {
                    if (Victim(hit) is { } victim && !(victim is GameObject body && AreFriendlyAllies(this, body.GetComponent<GNPC>())))
                        Hurt(victim, amount, GTHealth.DamageType.Bullet);
                }, strength, null, false, spread);
        }

        GameObject Launch(DynValue what, Vector3 from, Vector3 way)
        {
            var look = what.Type == DataType.Table ? what.Table : null;
            if (what.Type == DataType.String)
            {
                var known = Lua.Field("Projectiles");
                look = (known.Type == DataType.Table ? known.Table.Get(what.String) : DynValue.Nil) is { Type: DataType.Table } found ? found.Table
                    : throw new ScriptRuntimeException($"there is no '{what.String}' in Projectiles");
            }
            if (look == null) throw new ScriptRuntimeException("ShootProjectile needs the name of one of your Projectiles, or a table");
            if (way.sqrMagnitude < 1e-8f) way = Aim;
            var made = GLuaProjectile.Make(this, look, from, way.normalized);
            if (what.Type == DataType.String && !IsNetworkReplica && Shareable(what.String))
                PhysNetworking.PublishNpcEffect(this, PROJECTILE + what.String, transform.position, way.normalized, from);
            return made;
        }

        float PlayAnimation(string state, float fade)
        {
            if (!animator) animator = GetComponentInChildren<Animator>(true);
            if (!animator || !animator.isActiveAndEnabled || !animator.isInitialized) return 0f;
            int hash = Animator.StringToHash(state ?? "");
            for (int layer = 0; layer < animator.layerCount; layer++)
            {
                if (!animator.HasState(layer, hash)) continue;
                animator.CrossFadeInFixedTime(hash, fade, layer, 0f);
                animator.Update(0f);
                var playing = animator.IsInTransition(layer) ? animator.GetNextAnimatorStateInfo(layer) : animator.GetCurrentAnimatorStateInfo(layer);
                float length = Mathf.Clamp(playing.length, 0f, 600f);
                if (layer > 0) return length;
                gait = 0;
                animationEnds = Time.time + length;
                return length;
            }
            throw new ScriptRuntimeException($"this model has no animation called '{state}'");
        }

        static bool Shareable(string name) => name != null && Regex.IsMatch(name, "^[A-Za-z0-9_]{1,24}$");

        void Broadcast(string what, Vector3 at, Vector3 way)
        {
            if (!Shareable(what)) throw new ScriptRuntimeException("Broadcast needs a short name, letters, numbers and _ only, 24 at most");
            if (broadcasting) throw new ScriptRuntimeException("you cant Broadcast from inside OnBroadcast");
            if (!IsNetworkReplica) PhysNetworking.PublishNpcEffect(this, BROADCAST + what, transform.position, at, way);
            Heard(what, at, way);
        }

        void Heard(string what, Vector3 at, Vector3 way)
        {
            broadcasting = true;
            try { Lua.Call("OnBroadcast", what, at, way); }
            finally { broadcasting = false; }
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            bool shot = effect.StartsWith(PROJECTILE, StringComparison.Ordinal);
            if (!shot && !effect.StartsWith(BROADCAST, StringComparison.Ordinal))
            {
                base.ReplayNpcEffect(effect, point, direction, extra);
                return;
            }
            if (Lua == null || !Lua.Addon.Alive || !GLua.Allowed) return;
            string what = effect.Substring(BROADCAST.Length);
            if (!Shareable(what)) return;
            if (!shot) Heard(what, direction, extra);
            else if ((extra - point).sqrMagnitude < 400f)
                try { Launch(DynValue.NewString(what), extra, direction); }
                catch (ScriptRuntimeException e) { GLua.Print($"[Lua] {name}: {e.Message}", GConsole.LogLevel.Error); }
        }

        internal static void ShareSound(GLuaNPC npc, string sound, float volume)
        {
            if (!npc) throw new ScriptRuntimeException("only npcs can make a sound everybody hears");
            if (sound == null) throw new ScriptRuntimeException("a sound everybody hears has to be a name, not an AudioClip");
            if (npc.IsNetworkReplica) return;
            string token = Regex.Replace(sound, "[^A-Za-z0-9_]", c => c.Value[0] < 128 ? "-" + ((int)c.Value[0]).ToString("x2") : throw new ScriptRuntimeException($"'{sound}' has letters in it that cant be sent"));
            if (token.Length > 80) throw new ScriptRuntimeException($"'{sound}' is too long to send, part of the name will do");
            PhysNetworking.PublishNpcVoice(npc, token, Mathf.Clamp01(volume));
        }

        internal override void ReplayNpcVoice(string token, float value)
        {
            if (Lua == null || !Lua.Addon.Alive || !GLua.Allowed) return;
            string sound = Regex.Replace(token, "-([0-9a-f]{2})", c => ((char)int.Parse(c.Groups[1].Value, NumberStyles.HexNumber)).ToString());
            try { AudioSource.PlayClipAtPoint(Lua.Addon.Assets.Clip(sound), transform.position, Mathf.Clamp01(value)); }
            catch (ScriptRuntimeException e) { Log.Chatty($"{name}: {e.Message}"); }
        }
    }

    internal sealed class GLuaProjectile : MonoBehaviour
    {
        GLuaNPC owner;
        GLuaBody lua;
        GLuaAddon addon;
        Vector3 velocity;
        float damage, blast, width, dies;
        bool falls, harmless;
        GTHealth.DamageType kind;
        AudioClip sound;
        DynValue onHit;

        internal static GameObject Make(GLuaNPC owner, Table look, Vector3 from, Vector3 way)
        {
            var addon = owner.Lua.Addon;
            var read = new GLuaOptions(look, "ShootProjectile", "Model", "Shape", "Size", "Color", "Texture", "Effect", "Speed", "Damage", "Kind", "Radius", "Gravity", "Life", "Sound", "OnHit");
            var made = new GameObject("lua projectile");
            try
            {
                made.transform.SetParent(addon.Loose, false);
                made.transform.SetPositionAndRotation(from, Quaternion.LookRotation(way));
                float size = read.Number("Size", read.Has("Model") ? 1f : .15f, .001f, 20f);
                GameObject body;
                if (read.Text("Model") is { } model) body = addon.Assets.Shell(model, Vector3.one * size);
                else
                {
                    if (!Enum.TryParse<PrimitiveType>(read.Text("Shape") ?? "Sphere", true, out var shape)) shape = PrimitiveType.Sphere;
                    body = GameObject.CreatePrimitive(shape);
                    body.transform.localScale = Vector3.one * size;
                    GLuaBody.Dress(body, Color.white);
                }
                body.transform.SetParent(made.transform, false);
                foreach (var solid in body.GetComponentsInChildren<Collider>()) DestroyImmediate(solid);
                var picture = read.Text("Texture") is { } texture ? (Texture)addon.Assets.Need(texture, typeof(Texture2D), out _) : null;
                Color? color = read.Has("Color") ? read.Color("Color", Color.white) : null;
                if (picture || color != null)
                    foreach (var renderer in body.GetComponentsInChildren<Renderer>()) GLuaBody.Wear(renderer.material, color, picture);

                var it = made.AddComponent<GLuaProjectile>();
                it.owner = owner;
                it.lua = owner.Lua;
                it.addon = addon;
                it.harmless = owner.IsNetworkReplica;
                it.velocity = way * read.Number("Speed", 20f, .1f, 500f);
                it.damage = read.Number("Damage", 10f, 0f, 10000f);
                it.blast = read.Number("Radius", 0f, 0f, 200f);
                it.falls = read.Flag("Gravity", false);
                it.kind = GLuaNPC.Kind(read.Text("Kind"), GTHealth.DamageType.Normal);
                it.dies = Time.time + read.Number("Life", 6f, .05f, 60f);
                it.sound = read.Has("Sound") ? addon.Assets.Clip(read.Thing("Sound")) : null;
                it.onHit = look.Get("OnHit");
                it.width = Mathf.Clamp(GLuaAssets.BoundsOf(body).extents.magnitude * .5f, .02f, .5f);
                if (read.Text("Effect") is { } effect) addon.Effects.Play(effect, made);
                return made;
            }
            catch
            {
                Destroy(made);
                throw;
            }
        }

        void FixedUpdate()
        {
            if (!owner || Time.time >= dies)
            {
                Destroy(gameObject);
                return;
            }
            if (falls) velocity += Physics.gravity * Time.fixedDeltaTime;
            float far = velocity.magnitude * Time.fixedDeltaTime;
            if (far <= 0f) return;
            Vector3 way = velocity.normalized;
            bool struck = GLuaNPC.Sweep(owner, transform.position, way, far, width, out var hit);
            var player = PhysNetworking.FindPossessionPlayer(transform.position, way, struck ? hit.distance : far, width);
            if (player) Land(player.headMesh.transform.position, -way, PhysNetworking.ResolvePossessionTarget(player) is { } inside && inside ? inside.gameObject : new GLuaGorilla(player));
            else if (struck) Land(hit.point, hit.normal, GLuaNPC.Victim(hit.collider.transform));
            else
            {
                transform.position += velocity * Time.fixedDeltaTime;
                transform.rotation = Quaternion.LookRotation(way);
            }
        }

        void Land(Vector3 at, Vector3 normal, object victim)
        {
            enabled = false;
            transform.position = at;
            Destroy(gameObject);
            if (sound) AudioSource.PlayClipAtPoint(sound, at);
            if (blast > 0f && ExplosionLibrary.Instance?.GetExplosionData("Default") is { } usual)
            {
                var data = usual.WithDamage(damage);
                data.ExplosionRadius = blast;
                data.IsLethal = false;
                data.DamagePlayer = !harmless;
                data.IgnoreColliders = owner.GetComponentsInChildren<Collider>().ToList();
                new GLuaLibrary.GPhysLibrary(addon).Blast(data, at + normal * .03f, !harmless, owner);
            }
            else if (!harmless && victim != null) owner.Hurt(victim, damage, kind);
            if (!harmless && onHit.Type == DataType.Function && addon.Alive && owner && GLua.Allowed)
                addon.Invoke(onHit, "OnHit", DynValue.NewTable(lua.Self), addon.ToLua(at), addon.ToLua(victim), addon.ToLua(normal));
        }
    }
}
