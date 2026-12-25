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
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types.Objects;
using MoonSharp.Interpreter;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace GPhys.Types.Lua
{
    internal sealed class GLuaOptions
    {
        readonly Table table;
        readonly string what;

        internal GLuaOptions(Table table, string what, params string[] known)
        {
            this.table = table;
            this.what = what;
            if (table == null) return;
            foreach (var key in table.Keys)
                if (key.Type != DataType.String || !known.Contains(key.String))
                    throw new ScriptRuntimeException($"{what} doesnt know '{key.ToPrintString()}', it takes {string.Join(", ", known)}");
        }

        DynValue Get(string key) => table?.Get(key) ?? DynValue.Nil;
        internal bool Has(string key) => !Get(key).IsNil();
        internal float Number(string key, float otherwise, float least = float.MinValue, float most = float.MaxValue)
        {
            var value = Get(key);
            if (value.IsNil()) return otherwise;
            if (value.CastToNumber() is not { } number || double.IsNaN(number)) throw new ScriptRuntimeException($"{what}: {key} has to be a number");
            return Mathf.Clamp((float)number, least, most);
        }
        internal bool Flag(string key, bool otherwise) => Has(key) ? Get(key).CastToBool() : otherwise;
        internal string Text(string key) => Get(key).CastToString();
        internal object Thing(string key) => Has(key) ? Get(key).ToObject() : null;
        internal Color Color(string key, Color otherwise) => !Has(key) ? otherwise : Get(key).UserData?.Object is Color color ? color : throw new ScriptRuntimeException($"{what}: {key} has to be a Color");
        internal GameObject[] Things(string key)
        {
            var value = Get(key);
            if (value.IsNil()) return Array.Empty<GameObject>();
            return value.Type == DataType.Table && value.Table.Get("Entity").IsNil()
                ? value.Table.Values.Select(v => GLuaLibrary.ObjectOf(v.ToObject())).ToArray() : new[] { GLuaLibrary.ObjectOf(value.ToObject()) };
        }
    }

    internal sealed class GLuaLoose : MonoBehaviour
    {
        Transform target;
        bool follows;
        float dies;

        internal static GLuaLoose Make(GLuaAddon addon, string name, object where, float seconds)
        {
            var made = new GameObject("lua " + name).AddComponent<GLuaLoose>();
            made.transform.SetParent(addon.Loose, false);
            made.dies = seconds > 0f ? Time.time + seconds : 0f;
            if (where is Vector3 at) made.transform.position = at;
            else
            {
                made.target = GLuaLibrary.ObjectOf(where).transform;
                made.follows = true;
                made.LateUpdate();
            }
            return made;
        }

        void LateUpdate()
        {
            if (follows && target) transform.SetPositionAndRotation(target.position, target.rotation);
            if (follows && !target || dies > 0f && Time.time >= dies) Destroy(gameObject);
        }
    }

    internal sealed class GLuaEffect
    {
        readonly Action stop;
        readonly Func<bool> playing;
        internal GLuaEffect(Action stop, Func<bool> playing)
        {
            this.stop = stop;
            this.playing = playing;
        }
        public void Stop() { if (playing()) stop(); }
        public bool IsPlaying() => playing();
        public override string ToString() => "Effect";
    }

    internal sealed class GLuaAssets
    {
        const string ROOT = "assets/bundledassets/gphys/";

        static AssetBundle indexed;
        static GLuaNames names = new GLuaNames(Array.Empty<string>());

        readonly GLuaAddon addon;
        internal GLuaAssets(GLuaAddon addon) => this.addon = addon;

        static AssetBundle Bundle
        {
            get
            {
                var bundle = Plugin.Instance ? Plugin.Instance.AssetBundle : null;
                if (!bundle || bundle == indexed) return bundle;
                indexed = bundle;
                names = new GLuaNames(bundle.GetAllAssetNames(), ROOT);
                return bundle;
            }
        }

        internal UnityEngine.Object Find(string name, Type type, out string path)
        {
            if (addon.Files.Find(name, type, out path) is { } own && own) return own;
            if (Bundle is { } bundle && bundle)
                foreach (string match in names.Matches(name))
                    if (bundle.LoadAsset(match, type ?? typeof(UnityEngine.Object)) is { } asset && asset)
                    {
                        path = match;
                        return asset;
                    }
            path = null;
            return null;
        }

        internal UnityEngine.Object Need(string name, Type type, out string path)
        {
            if (type != null && !typeof(UnityEngine.Object).IsAssignableFrom(type)) throw new ScriptRuntimeException($"{type.Name} isnt a kind of asset");
            bool part = type != null && typeof(Component).IsAssignableFrom(type);
            var asset = Find(name, part ? typeof(GameObject) : type, out path);
            if (part && asset is GameObject whole) asset = whole.GetComponentInChildren(type, true);
            return asset ? asset : throw new ScriptRuntimeException($"no {(type == null ? "asset" : type.Name)} called '{name}' in the addon or the bundle, assets.Find(\"part of the name\") lists them");
        }

        internal AudioClip Clip(object sound)
        {
            if (sound is AudioClip given && given) return given;
            var clip = sound is string name && name.Length > 0 ? Find(name, typeof(AudioClip), out _) as AudioClip ?? GSounds.Get(name) : null;
            return clip ? clip : throw new ScriptRuntimeException($"no sound called '{sound}'");
        }

        internal GameObject Build(string name, Vector3 at, Quaternion turn)
        {
            var asset = Find(name, typeof(GameObject), out string path) ?? Need(name, typeof(Mesh), out path);
            GameObject made;
            if (asset is GameObject prefab)
            {
                made = UnityEngine.Object.Instantiate(prefab, at, turn);
                HL2Props.DressBaked(path, made);
            }
            else
            {
                made = new GameObject(asset.name, typeof(MeshFilter), typeof(MeshRenderer));
                made.transform.SetPositionAndRotation(at, turn);
                made.GetComponent<MeshFilter>().sharedMesh = (Mesh)asset;
                GLuaBody.Dress(made, Color.white);
            }
            made.name = asset.name;
            if (addon.Files.Has(name)) addon.Files.Spawned(made);
            return made;
        }

        internal static Bounds BoundsOf(GameObject thing)
        {
            var renderers = thing.GetComponentsInChildren<Renderer>().Where(r => r is not ParticleSystemRenderer).ToArray();
            if (renderers.Length == 0) return new Bounds(thing.transform.position, Vector3.one * .25f);
            var all = renderers[0].bounds;
            foreach (var renderer in renderers) all.Encapsulate(renderer.bounds);
            return all;
        }

        internal GameObject Shell(string name, Vector3 scale)
        {
            var body = new GameObject(name);
            var model = Build(name, Vector3.zero, Quaternion.identity);
            foreach (var joint in model.GetComponentsInChildren<Joint>(true)) UnityEngine.Object.DestroyImmediate(joint);
            foreach (var rb in model.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
            model.transform.localScale = Vector3.Scale(model.transform.localScale, scale);
            var size = BoundsOf(model);
            model.transform.SetParent(body.transform, false);
            model.transform.localPosition -= size.center;
            var box = body.AddComponent<BoxCollider>();
            box.size = Vector3.Max(size.size, Vector3.one * .01f);
            return body;
        }

        public UnityEngine.Object Load(string name, Type type = null) => Need(name, type, out _);
        public bool Exists(string name, Type type = null) => type == null ? addon.Files.Has(name) || Bundle && names.Matches(name).Any() : Find(name, type, out _);
        public string Read(string name) => addon.Files.Text(name) ?? throw new ScriptRuntimeException($"no .txt or .json called '{name}' in this addon");

        public string[] Find(string pattern = "")
        {
            pattern = (pattern ?? "").Replace('\\', '/').ToLowerInvariant();
            var wild = pattern.Contains('*') ? new Regex("^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$") : null;
            return addon.Files.All.Concat(Bundle ? names.All.Select(names.Short) : Enumerable.Empty<string>())
                .Where(n => wild == null ? n.Contains(pattern) : wild.IsMatch(n) || wild.IsMatch(n.Substring(n.LastIndexOf('/') + 1))).Take(500).ToArray();
        }

        public GameObject Spawn(string name, Vector3 at, Table options = null) => Spawn(name, at, Quaternion.identity, options);
        public GameObject Spawn(string name, Vector3 at, Quaternion turn, Table options = null)
        {
            var read = new GLuaOptions(options, "assets.Spawn", "Mass", "Size", "Frozen");
            float mass = read.Number("Mass", 0f, 0f, 1e5f), size = read.Number("Size", 1f, .001f, 1000f);
            var made = Build(name, at, turn);
            made.transform.localScale *= size;
            if (mass > 0f)
            {
                var solid = made.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToArray();
                foreach (var mesh in solid.OfType<MeshCollider>()) mesh.convex = true;
                if (solid.Length == 0)
                {
                    made.transform.rotation = Quaternion.identity;
                    var bounds = BoundsOf(made);
                    var box = made.AddComponent<BoxCollider>();
                    var scale = made.transform.lossyScale;
                    box.center = made.transform.InverseTransformPoint(bounds.center);
                    box.size = new Vector3(bounds.size.x / Mathf.Max(1e-5f, Mathf.Abs(scale.x)), bounds.size.y / Mathf.Max(1e-5f, Mathf.Abs(scale.y)), bounds.size.z / Mathf.Max(1e-5f, Mathf.Abs(scale.z)));
                    made.transform.rotation = turn;
                }
                var rb = made.GetComponent<Rigidbody>();
                if (!rb) rb = made.AddComponent<Rigidbody>();
                rb.mass = mass;
                rb.isKinematic = read.Flag("Frozen", false);
                if (!made.GetComponent<PhysicObject>())
                {
                    var prop = made.AddComponent<PhysicObject>();
                    prop.rb = rb;
                    prop.source = made.AddComponent<AudioSource>();
                    prop.source.spatialBlend = 1f;
                    prop.source.playOnAwake = false;
                }
            }
            if (!Plugin.Instance.createdObjects.Contains(made)) Plugin.Instance.createdObjects.Add(made);
            return made;
        }
    }

    internal sealed class GLuaEffects
    {
        static readonly string[] Classics = { "sparks", "smoke", "steam", "dust", "blood", "explosion", "ar2explosion", "gaussexplosion", "energysplash", "ricochet" };

        readonly GLuaAddon addon;
        readonly List<GLuaEffect> going = new List<GLuaEffect>();
        internal GLuaEffects(GLuaAddon addon) => this.addon = addon;

        internal void StopEverything()
        {
            foreach (var effect in going) effect.Stop();
            going.Clear();
        }

        GLuaEffect Keep(Action stop, Func<bool> playing)
        {
            going.RemoveAll(e => !e.IsPlaying());
            var effect = new GLuaEffect(stop, playing);
            going.Add(effect);
            return effect;
        }

        static Vector3 Place(object where) => where is Vector3 at ? at : GLuaLibrary.ObjectOf(where).transform.position;

        public string[] GetAll() => Classics.Concat(SourceEffects.Store?.Library.All.Select(n => n.Name).OrderBy(n => n) ?? Enumerable.Empty<string>()).ToArray();
        public bool Exists(string name) => Array.IndexOf(Classics, name?.ToLowerInvariant()) >= 0 || SourceEffects.Has(name);

        public GLuaEffect Play(string name, object where) => Play(name, where, Quaternion.identity);
        public GLuaEffect Play(string name, object where, Quaternion turn)
        {
            Vector3 at = Place(where);
            string classic = (name ?? "").ToLowerInvariant();
            if (Array.IndexOf(Classics, classic) >= 0)
            {
                Vector3 up = turn * Vector3.up;
                if (classic == "blood") BloodSystem.SplashBlood(at);
                else if (HL2FXLibrary.Ready)
                {
                    var fx = HL2FXLibrary.Instance;
                    switch (classic)
                    {
                        case "sparks": fx.Sparks(at, 2, 2, up); break;
                        case "smoke": fx.Smoke(at); break;
                        case "steam": fx.Steam(at, up, 2f, .3f, .1f, .5f, 1f, 30f, Color.white, .5f); break;
                        case "dust": fx.Dust(at, up, 64f, 64f); break;
                        case "explosion": fx.Explosion(at, 100f); break;
                        case "ar2explosion": fx.AR2Explosion(at, up, 256f); break;
                        case "gaussexplosion": fx.GaussExplosion(at, up); break;
                        case "energysplash": fx.EnergySplash(at, up); break;
                        case "ricochet": fx.Ricochet(at, up); break;
                    }
                }
                return new GLuaEffect(() => { }, () => false);
            }
            if (!SourceEffects.Ready) return new GLuaEffect(() => { }, () => false);
            if (!SourceEffects.Has(name)) throw new ScriptRuntimeException($"no effect called '{name}', effects.GetAll() has them all");
            var effect = where is Vector3 ? SourceEffects.Play(name, at, turn) : SourceEffects.Attach(name, GLuaLibrary.ObjectOf(where).transform);
            return Keep(() => effect.Stop(), () => effect != null && !effect.Stopped && !effect.Finished);
        }

        public GLuaEffect Trail(string kind, object thing, float seconds = 0f)
        {
            var on = GLuaLibrary.ObjectOf(thing).transform;
            string wanted = (kind ?? "").ToLowerInvariant();
            if (wanted != "smoke" && wanted != "fire" && wanted != "rocket") throw new ScriptRuntimeException($"no trail called '{kind}', its smoke, fire or rocket");
            if (!HL2FXLibrary.Ready) return new GLuaEffect(() => { }, () => false);
            var fx = HL2FXLibrary.Instance;
            float time = seconds > 0f ? seconds : -1f, ends = seconds > 0f ? Time.time + seconds : float.MaxValue;
            if (wanted == "smoke")
            {
                var smoke = fx.CreateSmokeTrail(on);
                smoke.SetLifetime(time);
                return Keep(smoke.Remove, () => !smoke.Removed && Time.time < ends);
            }
            if (wanted == "fire")
            {
                var fire = fx.CreateFireTrail(on);
                fire.SetLifetime(time);
                return Keep(fire.Remove, () => !fire.Removed && Time.time < ends);
            }
            var rocket = fx.CreateRocketTrail(on);
            rocket.SetLifetime(time);
            return Keep(rocket.Remove, () => !rocket.Removed && Time.time < ends);
        }

        public GLuaEffect Beam(object from, object to, Table options = null)
        {
            var read = new GLuaOptions(options, "effects.Beam", "Color", "Width", "Seconds", "Wobble", "Texture");
            float seconds = read.Number("Seconds", .2f, 0f, 3600f), width = read.Number("Width", .02f, .0001f, 20f), wobble = read.Number("Wobble", 0f, 0f, 20f);
            Transform a = from is Vector3 ? null : GLuaLibrary.ObjectOf(from).transform, b = to is Vector3 ? null : GLuaLibrary.ObjectOf(to).transform;
            Vector3 start = Place(from), end = Place(to);
            var color = read.Color("Color", Color.white);
            var texture = !read.Has("Texture") ? null : read.Thing("Texture") as Texture ?? (Texture)addon.Assets.Need(read.Text("Texture"), typeof(Texture2D), out _);

            var material = CombineTurrets.SpriteMaterial("Icons/effects/laser1");
            bool mine = texture || !material;
            if (!material && Shader.Find("Sprites/Default") is { } plain && plain) material = new Material(plain);
            else if (texture && material) material = new Material(material);
            if (texture && material) material.SetTexture("_MainTex", texture);

            var loose = GLuaLoose.Make(addon, "beam", start, seconds);
            var beam = loose.gameObject.AddComponent<Beam>();
            if (mine && material) loose.gameObject.AddComponent<GLuaOwned>().Thing = material;
            beam.Activate(new Beam.BeamInfo_t
            {
                m_nType = wobble > 0f ? Objects.Beam.BeamInfo_t.BeamType.TE_BEAMTESLA : Objects.Beam.BeamInfo_t.BeamType.TE_BEAMPOINTS,
                m_pStartEnt = a,
                m_pEndEnt = b,
                m_vecStart = start,
                m_vecEnd = end,
                m_nModel = material,
                m_flLife = seconds,
                m_flWidth = width,
                m_flEndWidth = width,
                m_flAmplitude = wobble,
                m_flSpeed = 32f,
                m_flDamping = 1f,
                m_Color = color
            });
            return Keep(() => { if (loose) UnityEngine.Object.Destroy(loose.gameObject); }, () => loose && (from is Vector3 || a) && (to is Vector3 || b));
        }

        public Light Light(object where, Color color, float range = 5f, float seconds = 0f)
        {
            var light = GLuaLoose.Make(addon, "light", where, seconds).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = Mathf.Clamp(range, 0f, 200f);
            light.intensity = 2f;
            return light;
        }

        public GameObject Decal(Table trace, object texture, float size = .3f, float seconds = 100f)
        {
            var picture = texture as Texture ?? (Texture)addon.Assets.Need(texture as string, typeof(Texture2D), out _);
            return Surface(trace, out var hit) ? DecalSystem.Project(hit, picture, false, Mathf.Clamp(size, .001f, 50f), Mathf.Clamp(seconds, .01f, 3600f)) : null;
        }

        public void BulletHole(Table trace) { if (Surface(trace, out var hit)) DecalSystem.CreateBulletHole(hit, -hit.normal); }

        static bool Surface(Table trace, out RaycastHit hit)
        {
            hit = default;
            if (trace == null || !trace.Get("Hit").CastToBool()) return false;
            if (trace.Get("Collider").UserData?.Object is not Collider on || !on || trace.Get("HitPos").UserData?.Object is not Vector3 at || trace.Get("HitNormal").UserData?.Object is not Vector3 normal)
                throw new ScriptRuntimeException("thats not a trace, use what util.TraceLine gave you");
            return on.Raycast(new Ray(at + normal * .05f, -normal), out hit, .2f);
        }

        public void Blood(Vector3 at, float size = 1f) => BloodSystem.SplashBlood(at, Mathf.Clamp(size, .01f, 20f));
        public void Blood(Vector3 at, float size, Color color) => BloodSystem.SplashBlood(at, Mathf.Clamp(size, .01f, 20f), new[] { color.r, color.g, color.b });
        public GameObject Fire(Vector3 at, float seconds = 10f) => FlameManager.SpawnFlame("Default", at, Quaternion.identity, Mathf.Clamp(seconds, .1f, 600f));

        public void Shake(Vector3 at, float strength = 5f, float seconds = 1f, float radius = 10f) =>
            GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(at, Mathf.Clamp(strength, 0f, 16f), 40f, Mathf.Clamp(seconds, 0f, 10f), Mathf.Max(0f, radius), false);
        public void Flash(Color color, float seconds = .5f) => GlobalEffects.ScreenEffects.Instance?.FlashScreen(Mathf.Clamp(seconds, .01f, 10f), color);
        public void StopAll() => StopEverything();
    }

    internal sealed class GLuaOwned : MonoBehaviour
    {
        internal UnityEngine.Object Thing;
        void OnDestroy() { if (Thing) Destroy(Thing); }
    }

    internal sealed class GLuaSounds
    {
        readonly GLuaAddon addon;
        internal GLuaSounds(GLuaAddon addon) => this.addon = addon;

        public bool Exists(string name) => addon.Assets.Find(name, typeof(AudioClip), out _);

        public AudioSource Play(object sound, object where = null, Table options = null)
        {
            var read = new GLuaOptions(options, "sound.Play", "Volume", "Pitch", "Loop", "Distance");
            var clip = addon.Assets.Clip(sound);
            bool loop = read.Flag("Loop", false);
            float pitch = read.Number("Pitch", 1f, .05f, 3f);
            var source = GLuaLoose.Make(addon, "sound", where ?? Vector3.zero, loop ? 0f : clip.length / pitch + .1f).gameObject.AddComponent<AudioSource>();
            var mixer = Plugin.Instance.mainMixer;
            if (mixer && mixer.FindMatchingGroups("Sounds") is { Length: > 0 } groups) source.outputAudioMixerGroup = groups[0];
            source.clip = clip;
            source.volume = read.Number("Volume", 1f, 0f, 1f);
            source.pitch = pitch;
            source.loop = loop;
            source.spatialBlend = where == null ? 0f : 1f;
            source.minDistance = 1f;
            source.maxDistance = read.Number("Distance", 50f, 1f, 2000f);
            source.Play();
            return source;
        }
    }

    internal sealed class GLuaGorilla
    {
        internal readonly VRRig Rig;
        internal GLuaGorilla(VRRig rig) => Rig = rig;
        VRRig Here => Rig && Rig.isActiveAndEnabled ? Rig : throw new ScriptRuntimeException("that player left");

        public bool IsValid() => Rig && Rig.isActiveAndEnabled;
        public bool IsLocal() => GorillaTagger.Instance && Rig == GorillaTagger.Instance.offlineVRRig;
        public string Nick() => Here.Creator?.NickName ?? (IsLocal() ? GLuaPlayer.Local.Nick() : "");
        public Vector3 GetPos() => Here.transform.position;
        public Vector3 EyePos() => Here.headMesh ? Here.headMesh.transform.position : Here.transform.position;
        public Vector3 GetAimVector() => (Here.headMesh ? Here.headMesh.transform : Here.transform).forward;
        public Transform GetHand(bool left) => left ? Here.leftHandTransform : Here.rightHandTransform;
        public VRRig GetRig() => Here;
        public override string ToString() => "Player";
        public override bool Equals(object other) => other is GLuaGorilla gorilla && gorilla.Rig == Rig;
        public override int GetHashCode() => Rig ? Rig.GetHashCode() : 0;

        internal static IEnumerable<GLuaGorilla> All()
        {
            var local = GorillaTagger.Instance ? GorillaTagger.Instance.offlineVRRig : null;
            if (local) yield return new GLuaGorilla(local);
            if (!VRRigCache.isInitialized) yield break;
            foreach (var rig in VRRigCache.ActiveRigs)
                if (rig && rig != local && rig.isActiveAndEnabled) yield return new GLuaGorilla(rig);
        }
    }
}
