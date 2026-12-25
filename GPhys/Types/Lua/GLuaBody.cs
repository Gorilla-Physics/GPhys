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

using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Objects;
using MoonSharp.Interpreter;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GPhys.Types.Lua
{
    internal sealed class GLuaBody
    {
        static readonly List<GLuaBody> all = new List<GLuaBody>();

        internal readonly GameObject Object;
        internal readonly string Class;
        internal GLuaAddon Addon;
        internal Table Self;
        Table methods;
        readonly Dictionary<string, int> failures = new Dictionary<string, int>();

        internal static bool Exists(GLuaAddon addon, string name) => all.Any(b => b.Addon == addon && b.Class == name && b.Object);

        internal GLuaBody(GLuaAddon addon, string name, GameObject body)
        {
            Object = body;
            Class = name;
            all.Add(this);
            Bind(addon);
        }

        void Bind(GLuaAddon addon)
        {
            Addon = addon;
            methods = addon.Entities[Class];
            failures.Clear();
            Self = new Table(addon.Script);
            Self["Entity"] = addon.ToLua(Object);
            Self["Transform"] = addon.ToLua(Object.transform);
            Self["Body"] = addon.ToLua(Object.GetComponent<Rigidbody>());
            Self["ClassName"] = Class.StartsWith(GLuaWeapon.PREFIX) ? Class.Substring(GLuaWeapon.PREFIX.Length) : Class;
            var npc = Object.GetComponent<GLuaNPC>();
            Self["NPC"] = addon.ToLua(npc);
            DynValue Method(System.Action<CallbackArguments> run) => DynValue.NewCallback((_, args) =>
            {
                if (Object) run(args);
                return DynValue.Nil;
            });
            Vector3 Point(CallbackArguments args) => args[1].UserData?.Object is Vector3 at ? at : throw new ScriptRuntimeException("expected a position, and call it with a colon like self:MoveTo(pos)");
            Self["GetPos"] = DynValue.NewCallback((_, _) => addon.ToLua(Object ? Object.transform.position : Vector3.zero));
            Self["SetPos"] = Method(args => Object.transform.position = Point(args));
            Self["Remove"] = Method(_ => UnityEngine.Object.Destroy(Object));
            Self["SetColor"] = Method(args => Paint(Object, args[1].UserData?.Object is Color color ? color : Color.white));
            Self["SetTexture"] = Method(args =>
            {
                var picture = args[1].UserData?.Object as Texture ?? (Texture)addon.Assets.Need(args[1].CastToString(), typeof(Texture2D), out _);
                foreach (var renderer in Object.GetComponentsInChildren<Renderer>()) Wear(renderer.material, null, picture);
            });
            Self["EmitSound"] = Method(args =>
            {
                float volume = (float)(args[2].CastToNumber() ?? 1);
                AudioSource.PlayClipAtPoint(addon.Assets.Clip(args[1].ToObject()), Object.transform.position, volume);
                if (args[3].CastToBool()) GLuaNPC.ShareSound(npc, args[1].Type == DataType.String ? args[1].String : null, volume);
            });
            if (npc)
            {
                Self["MoveTo"] = Method(args => npc.MoveTo(Point(args), (float)(args[2].CastToNumber() ?? 3)));
                Self["Stop"] = Method(_ => npc.Stop());
                Self["LookAt"] = Method(args => npc.FaceTowards(Point(args)));
                Self["Health"] = DynValue.NewCallback((_, _) => DynValue.NewNumber(npc ? npc.CurrentHealth : 0));
                Self["CanSee"] = DynValue.NewCallback((_, args) => DynValue.NewBoolean(npc && npc.Sees(GLuaLibrary.ObjectOf(args[1].ToObject()))));
                npc.AddHelpers(this);
            }
            var gun = Object.GetComponent<GLuaWeapon>();
            if (gun)
            {
                Self["ShootBullet"] = DynValue.NewCallback((_, args) => gun
                    ? gun.Fire(addon.Script, (float)(args[1].CastToNumber() ?? gun.damage), (float)(args[2].CastToNumber() ?? 0), (int)(args[3].CastToNumber() ?? 1)) : DynValue.Nil);
                Self["GetShootPos"] = DynValue.NewCallback((_, _) => addon.ToLua(gun ? gun.shootPoint.position : Vector3.zero));
                Self["GetAimVector"] = DynValue.NewCallback((_, _) => addon.ToLua(gun ? gun.Aim : Vector3.forward));
                Self["Clip1"] = DynValue.NewCallback((_, _) => DynValue.NewNumber(gun ? gun.GetCurrentAmmo() : 0));
                Self["SetClip1"] = Method(args => gun.SetAmmo(args[1].CastToNumber() ?? 0));
                Self["TakeAmmo"] = Method(args => gun.SetAmmo(gun.GetCurrentAmmo() - (args[1].CastToNumber() ?? 1)));
            }
            var meta = new Table(addon.Script);
            meta["__index"] = methods;
            Self.MetaTable = meta;
        }

        internal void Start() => Call("Initialize");

        internal bool Has(string name) => Addon.Alive && methods.Get(name).Type == DataType.Function;

        internal void Offer(string name, System.Func<CallbackArguments, object> run)
        {
            if (!methods.Get(name).IsNil()) return;
            var addon = Addon;
            Self[name] = DynValue.NewCallback((_, args) => Object ? addon.ToLua(run(args)) : DynValue.Nil, name);
        }

        internal DynValue Field(string name)
        {
            var own = Self.Get(name);
            return own.IsNil() ? methods.Get(name) : own;
        }

        internal float Number(string name, float otherwise, float least, float most) =>
            Field(name).CastToNumber() is { } number && !double.IsNaN(number) ? Mathf.Clamp((float)number, least, most) : otherwise;

        internal DynValue Call(string name, params object[] args)
        {
            TryCall(name, out var result, args);
            return result;
        }

        internal bool TryCall(string name, out DynValue answer, params object[] args)
        {
            answer = DynValue.Nil;
            if (!Has(name) || !GLua.Allowed) return false;
            failures.TryGetValue(name, out int failed);
            if (failed >= 10) return false;
            var values = new DynValue[args.Length + 1];
            values[0] = DynValue.NewTable(Self);
            for (int i = 0; i < args.Length; i++) values[i + 1] = Addon.ToLua(args[i]);
            var result = Addon.Invoke(methods.Get(name), $"{Class}:{name}", values);
            failures[name] = result == null ? failed + 1 : 0;
            if (failed == 9 && result == null) GLua.Print($"[Lua] {Class}:{name} keeps breaking, so its off until you fix it.", GConsole.LogLevel.Error);
            if (result == null) return false;
            answer = result;
            return true;
        }

        internal void Forget() => all.Remove(this);

        internal static void Rebind(GLuaAddon addon)
        {
            foreach (var body in all.Where(b => b.Addon == addon).ToArray())
            {
                if (!body.Object) continue;
                var gun = body.Object.GetComponent<GLuaWeapon>();
                if (!addon.Entities.TryGetValue(body.Class, out var about))
                {
                    if (gun && addon.Alive && !addon.Failed) UnityEngine.Object.Destroy(body.Object);
                    continue;
                }
                if (gun) gun.Configure(about);
                body.Bind(addon);
                body.Start();
                if (body.Object.TryGetComponent<GLuaNPC>(out var npc)) npc.ScriptReloaded();
            }
        }

        internal static void RemoveAll(GLuaAddon addon)
        {
            foreach (var body in all.Where(b => b.Addon == addon).ToArray())
                if (body.Object) UnityEngine.Object.Destroy(body.Object);
        }

        static void Paint(GameObject body, Color color)
        {
            foreach (var renderer in body.GetComponentsInChildren<Renderer>())
                foreach (string name in new[] { "_BaseColor", "_Color" })
                    if (renderer.material.HasProperty(name)) renderer.material.SetColor(name, color);
        }

        internal static void Wear(Material material, Color? color, Texture picture)
        {
            foreach (string name in new[] { "_BaseColor", "_Color" }) if (color is { } paint && material.HasProperty(name)) material.SetColor(name, paint);
            foreach (string name in new[] { "_BaseMap", "_MainTex" }) if (picture && material.HasProperty(name)) material.SetTexture(name, picture);
        }

        internal static void Dress(GameObject body, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader) body.GetComponent<Renderer>().material = new Material(shader);
            Paint(body, color);
        }

        internal static GameObject Spawn(GLuaAddon addon, string name, Vector3 at, Quaternion turn)
        {
            if (!addon.Alive || !addon.Entities.TryGetValue(name, out var about)) return null;
            string Text(string key) => about.Get(key).CastToString();
            float Number(string key, float otherwise) => (float)(about.Get(key).CastToNumber() ?? otherwise);
            bool isNpc = string.Equals(Text("Type"), "npc", System.StringComparison.OrdinalIgnoreCase);

            if (isNpc)
            {
                Vector3 ahead = Vector3.ProjectOnPlane(turn * Vector3.forward, Vector3.up);
                turn = Quaternion.LookRotation(ahead.sqrMagnitude > .01f ? ahead : Vector3.forward);
            }
            GameObject body;
            if (Text("Prefab") is { } prefab && !isNpc)
            {
                body = Plugin.Instance.SpawnObjectWithName(prefab, at, turn, allowApproximateName: false);
                if (!body)
                {
                    GLua.Print($"[Lua] {name} wants to be a '{prefab}', but there is no such thing.", GConsole.LogLevel.Error);
                    return null;
                }
            }
            else
            {
                string shape = Text("Shape") ?? "Cube";
                if (!System.Enum.TryParse<PrimitiveType>(shape, true, out var kind)) kind = PrimitiveType.Cube;
                var size = about.Get("Size");
                string model = Text("Model");
                Vector3 scale = size.UserData?.Object is Vector3 given ? given : Vector3.one * (float)(size.CastToNumber() ?? (model == null ? .5 : 1));
                if (model != null)
                {
                    try { body = addon.Assets.Shell(model, scale); }
                    catch (ScriptRuntimeException e)
                    {
                        GLua.Print($"[Lua] {name}: {e.Message}", GConsole.LogLevel.Error);
                        return null;
                    }
                }
                else
                {
                    body = GameObject.CreatePrimitive(kind);
                    body.transform.localScale = scale;
                }
                body.name = name;
                float half = GLuaAssets.BoundsOf(body).extents.y;
                body.transform.SetPositionAndRotation(PhysNetworking.IsSpawningReplica ? at : at + Vector3.up * half, turn);
                bool painted = about.Get("Color").UserData?.Object is Color;
                Color color = painted ? (Color)about.Get("Color").UserData.Object : Color.white;
                if (model == null) Dress(body, color);
                else if (painted) Paint(body, color);
                if (Text("Texture") is { } picture)
                {
                    try { foreach (var renderer in body.GetComponentsInChildren<Renderer>()) Wear(renderer.material, null, (Texture)addon.Assets.Need(picture, typeof(Texture2D), out _)); }
                    catch (ScriptRuntimeException e) { GLua.Print($"[Lua] {name}: {e.Message}", GConsole.LogLevel.Error); }
                }
                var rb = body.AddComponent<Rigidbody>();
                rb.mass = Mathf.Max(.01f, Number("Mass", 10f));
                if (!isNpc)
                {
                    PhysNetworking.RegisterSpawnedProp(body, name);
                    var prop = body.AddComponent<PhysicObject>();
                    prop.rb = rb;
                    prop.source = body.AddComponent<AudioSource>();
                    prop.source.spatialBlend = 1f;
                    prop.source.playOnAwake = false;
                }
            }
            if (isNpc)
            {
                var npc = body.AddComponent<GLuaNPC>();
                npc.maxHealth = Mathf.Max(1f, Number("Health", 100f));
                npc.Setup(Text("Team") ?? "Friendly", about.Get("Bleeds").CastToBool(), Number("ThinkRate", .1f));
                npc.Lua = new GLuaBody(addon, name, body);
            }
            else body.AddComponent<GLuaEntity>().Lua = new GLuaBody(addon, name, body);
            return body;
        }

        internal static Table Impact(GLuaAddon addon, Collision hit)
        {
            var data = new Table(addon.Script);
            data["HitEntity"] = addon.ToLua(hit.gameObject);
            data["HitPos"] = addon.ToLua(hit.contactCount > 0 ? hit.GetContact(0).point : hit.transform.position);
            data["HitNormal"] = addon.ToLua(hit.contactCount > 0 ? hit.GetContact(0).normal : Vector3.up);
            data["Speed"] = hit.relativeVelocity.magnitude;
            return data;
        }
    }

    internal sealed class GLuaEntity : MonoBehaviour
    {
        internal GLuaBody Lua;
        void Start() => Lua.Start();
        void Update() => Lua.Call("Think");
        void FixedUpdate() => Lua.Call("PhysicsUpdate");
        void OnCollisionEnter(Collision hit)
        {
            if (Lua != null && Lua.Has("PhysicsCollide")) Lua.Call("PhysicsCollide", DynValue.NewTable(GLuaBody.Impact(Lua.Addon, hit)));
        }
        void OnTriggerEnter(Collider other) => Lua?.Call("Touch", other.gameObject);
        void OnDestroy()
        {
            Lua?.Call("OnRemove");
            Lua?.Forget();
        }
    }

    public sealed partial class GLuaNPC : GNPC
    {
        const float GRAVITY_HOP = 1.1f;

        internal GLuaBody Lua;
        string team = "Friendly";
        bool bleeds;
        float nextHop;
        Vector3? goal;
        float goalSpeed;
        Vector3 facing;
        Rigidbody rb;
        Collider hull;

        public override string NpcClass => team;
        public override bool CanBleed => bleeds;

        internal void Setup(string side, bool blood, float rate)
        {
            team = side;
            bleeds = blood;
            thinkInterval = Mathf.Max(0f, rate);
            isDangerous = side != "Friendly";
            isMachineryOrPowerful = !blood;
            deathCreatesRagdoll = false;
            rb = GetComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            hull = GetComponent<Collider>();
            hull.material = new PhysicsMaterial("lua npc") { dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum };
            facing = transform.forward;
        }

        protected override void InitializeGNPC()
        {
            base.InitializeGNPC();
            if (!IsNetworkReplica) Lua.Start();
        }

        protected override void Think() => Lua.Call("Think");

        internal void MoveTo(Vector3 at, float speed)
        {
            goal = at;
            goalSpeed = Mathf.Max(0f, speed);
        }

        internal void Stop() => goal = null;

        internal void FaceTowards(Vector3 at)
        {
            at -= transform.position;
            at.y = 0f;
            if (at.sqrMagnitude > .0001f) facing = at.normalized;
        }

        internal bool Sees(GameObject other)
        {
            var at = other.GetComponentInChildren<Collider>() is { } c && c ? c.bounds.center : other.transform.position;
            foreach (var hit in Physics.RaycastAll(transform.position, at - transform.position, Vector3.Distance(at, transform.position), groundLayer, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(other.transform)) return false;
            return true;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isDead || IsNetworkReplica || !canThink || !GLua.Allowed) return;
            Lua.Call("PhysicsUpdate");
            Vector3 want = Vector3.zero;
            if (goal is { } at && !MovementLocked)
            {
                Vector3 way = at - transform.position;
                way.y = 0f;
                want = Vector3.ClampMagnitude(way * 4f, goalSpeed);
                if (way.sqrMagnitude > .0001f) facing = way.normalized;
            }
            Walk(want, 0f);
        }

        bool Grounded
        {
            get
            {
                Vector3 size = hull.bounds.extents;
                return Hits(transform.position, new Vector3(size.x * .97f, size.y * .5f, size.z * .97f), Vector3.down, size.y * .5f + .06f, false);
            }
        }

        static float SpeedFor(float height) => Mathf.Sqrt(2f * -Physics.gravity.y * height);

        void Walk(Vector3 want, float jump)
        {
            Vector3 size = hull.bounds.extents, now = rb.linearVelocity;
            bool grounded = Grounded;
            Vector3 flat = Vector3.MoveTowards(new Vector3(now.x, 0f, now.z), want, (grounded ? 25f : 10f) * Time.fixedDeltaTime);
            float up = now.y;
            if (jump > 0f)
            {
                up = SpeedFor(jump);
                nextHop = Time.time + .8f;
            }
            else if (grounded && Time.time > nextHop && want.magnitude > .5f && Blocked(want.normalized, size))
            {
                up = SpeedFor(GRAVITY_HOP);
                nextHop = Time.time + .8f;
            }
            rb.linearVelocity = new Vector3(flat.x, up, flat.z);
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(facing), 360f * Time.fixedDeltaTime));
        }

        bool Blocked(Vector3 way, Vector3 size) =>
            Hits(transform.position + Vector3.up * .05f, size * .8f, way, Mathf.Max(size.x, size.z) * .4f + .15f, true);

        bool Hits(Vector3 from, Vector3 half, Vector3 way, float far, bool skipPlayers)
        {
            foreach (var hit in Physics.BoxCastAll(from, half, way, Quaternion.identity, far, groundLayer, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && !(skipPlayers && PhysGun.IsPlayerCollider(hit.collider))) return true;
            return false;
        }

        protected override void OnTakeDamage(float damage)
        {
            base.OnTakeDamage(damage);
            Lua.Call("OnTakeDamage", damage, lastAttacker);
        }

        public override void OnBleedEffect(Vector3 hit, float size = 1f)
        {
            if (bleeds) base.OnBleedEffect(hit, size);
            else if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Sparks(hit, 1, 1, Vector3.up);
        }

        protected override void OnDie()
        {
            Unpossess();
            if (!IsNetworkReplica) Lua.Call("OnKilled", lastAttacker);
            if (bleeds) Gib();
            else
            {
                if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Sparks(transform.position, 3, 2, Vector3.up);
                Destroy(gameObject);
            }
        }

        public override void Gib()
        {
            if (bleeds) base.Gib();
            else Destroy(gameObject);
        }

        void OnCollisionEnter(Collision hit)
        {
            if (Lua != null && !isDead && !IsNetworkReplica && Lua.Has("PhysicsCollide")) Lua.Call("PhysicsCollide", DynValue.NewTable(GLuaBody.Impact(Lua.Addon, hit)));
        }

        protected override void OnDestroy()
        {
            Lua?.Call("OnRemove");
            Lua?.Forget();
            base.OnDestroy();
        }

        protected override void HandleStateChange() { }
        public override void HandleForceChangeState(string newState) => Lua?.Call("SetState", newState);
        public override string GetCurrentState() => isDead ? "Dead" : goal.HasValue ? "Moving" : "Idle";
    }
}
