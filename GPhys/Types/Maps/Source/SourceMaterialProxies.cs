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
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    // functionproxy.cpp, mathproxy.cpp and friends. half of episode one is a flat picture without these.
    internal sealed class SourceMaterialProxies : MonoBehaviour
    {
        internal sealed class Proxy
        {
            internal readonly string Name;
            internal readonly Dictionary<string, string> Args = new(StringComparer.OrdinalIgnoreCase);
            internal Proxy(string name) => Name = name.ToLowerInvariant();
            internal string Get(string key) => Args.TryGetValue(key, out var value) ? value : null;
        }

        internal const string IdProperty = "_SourceProxyId";
        private static readonly int ProxyId = Shader.PropertyToID(IdProperty), Alpha = Shader.PropertyToID("_SourceProxyAlpha"),
            ColorId = Shader.PropertyToID("_SourceColor"), Screen = Shader.PropertyToID("_SourceScreen"), EnvTint = Shader.PropertyToID("_EnvTint"),
            EnvResponse = Shader.PropertyToID("_EnvResponse"), RefractTint = Shader.PropertyToID("_RefractTint"),
            Base = GoldSrcGeometry.BaseMap, Layer = Shader.PropertyToID("_LayerMap"), Normal = Shader.PropertyToID("_NormalMap");
        private static readonly string[] Effects =
        {
            "$alpha", "$color", "$color2", "$frame", "$frame2", "$bumpframe", "$basetexturetransform", "$texture2transform", "$bumptransform", "$envmaptint",
            "$envmapcontrast", "$envmapsaturation", "$refractamount", "$refracttint", "$contrast", "$saturation", "$tint", "$flowmaptexcoordoffset"
        };

        private readonly List<Program> programs = new();
        private readonly List<Instance> instances = new();
        private readonly Dictionary<string, int> known = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<Material> shared = new();
        private readonly List<Renderer> renderers = new();
        private SourceContent content;
        private Func<Material, Material> own;
        private float nextLook;
        private bool nearby;
        internal int Count => instances.Count;

        internal void Initialize(SourceContent source, Func<Material, Material> keep)
        {
            content = source;
            own = keep;
        }

        // zero means it just sits there.
        internal int Register(string name, SourceContent.SurfaceMaterial surface)
        {
            if (known.TryGetValue(name, out int id)) return id;
            var program = surface.Proxies.Count > 0 ? new Program(surface) : null;
            if (program is { Moves: true } or { Remote: true }) programs.Add(program);
            else program = null;
            nearby |= program?.Nearby == true;
            return known[name] = program == null ? 0 : programs.Count;
        }

        internal void Track(Material material)
        {
            if (!material.HasProperty(ProxyId)) return;
            int id = (int)material.GetFloat(ProxyId);
            if (id > 0 && id <= programs.Count) instances.Add(new Instance(programs[id - 1], material));
        }

        // material_modify_control. only the one entity gets it, so it needs a copy of its own.
        internal bool SetVar(GameObject target, string materialName, string variable, float value)
        {
            bool found = false;
            target.GetComponentsInChildren(true, renderers);
            foreach (var renderer in renderers)
            {
                renderer.GetSharedMaterials(shared);
                for (int i = 0; i < shared.Count; i++)
                {
                    if (!shared[i] || !shared[i].name.Equals(materialName, StringComparison.OrdinalIgnoreCase)) continue;
                    var instance = Private(renderer, i);
                    if (instance?.Program.Remote != true) continue;
                    instance.Set(variable, value);
                    found = true;
                }
            }
            return found;
        }

        private Instance Private(Renderer renderer, int slot)
        {
            foreach (var item in instances)
                if (item.Material == shared[slot] && item.Owner == renderer) return item;
            int id = shared[slot].HasProperty(ProxyId) ? (int)shared[slot].GetFloat(ProxyId) : 0;
            if (id <= 0 || id > programs.Count) return null;
            var material = own(new Material(shared[slot]));
            shared[slot] = material;
            renderer.SetSharedMaterials(shared);
            for (int i = instances.Count - 1; i >= 0; i--)
                if (instances[i].Material == material)
                {
                    instances[i].Owner = renderer;
                    return instances[i];
                }
            return null;
        }

        private void Update()
        {
            if (nearby && Time.time >= nextLook)
            {
                nextLook = Time.time + 5f;
                GetComponentsInChildren(true, renderers);
                foreach (var renderer in renderers)
                {
                    renderer.GetSharedMaterials(shared);
                    for (int i = 0; i < shared.Count; i++)
                        if (shared[i] && shared[i].HasProperty(ProxyId) && (int)shared[i].GetFloat(ProxyId) is > 0 and var id && id <= programs.Count &&
                            programs[id - 1].Nearby) Private(renderer, i);
                }
            }
            var camera = Camera.main;
            Vector3 eye = camera ? camera.transform.position : Vector3.zero;
            for (int i = instances.Count - 1; i >= 0; i--)
            {
                var item = instances[i];
                if (item.Material) item.Run(Time.time, eye, content);
                else instances.RemoveAt(i);
            }
        }

        private struct Operand
        {
            internal float Value;
            internal int Variable, Part;
            internal bool Given;

            internal float Read(Vector4[] values, int part) => Variable < 0 ? Value : values[Variable][Part >= 0 ? Part : part];
        }

        private struct Step
        {
            internal string Name;
            internal Operand A, B, C, D;
            internal int Result, Part;
            internal bool Wide;
        }

        private sealed class Program
        {
            private readonly Dictionary<string, int> names = new(StringComparer.OrdinalIgnoreCase);
            private readonly List<Vector4> start = new();
            private readonly List<bool> wide = new();
            private readonly SourceContent.SurfaceMaterial surface;
            internal readonly List<Step> Steps = new();
            internal readonly int[] Outputs = new int[Effects.Length];
            internal readonly bool Nearby, Remote;
            internal bool Moves => Steps.Count > 0;
            internal Vector4[] Fresh() => start.ToArray();

            internal Program(SourceContent.SurfaceMaterial surface)
            {
                this.surface = surface;
                foreach (var proxy in surface.Proxies)
                {
                    if (proxy.Name.StartsWith("materialmodify", StringComparison.Ordinal))
                    {
                        Remote = true;
                        continue;
                    }
                    var step = new Step { Name = proxy.Name, Part = -1 };
                    string result = proxy.Get("resultvar");
                    switch (proxy.Name)
                    {
                        case "sine":
                            step.A = Read(proxy.Get("sinemin"), 0f);
                            step.B = Read(proxy.Get("sinemax"), 1f);
                            step.C = Read(proxy.Get("sineperiod"), 1f);
                            step.D = Read(proxy.Get("timeoffset"), 0f);
                            break;
                        case "add": case "subtract": case "multiply": case "divide": case "equals": case "abs": case "frac": case "int":
                            step.A = Read(proxy.Get("srcvar1"), 0f);
                            step.B = Read(proxy.Get("srcvar2"), 0f);
                            break;
                        case "clamp":
                            step.A = Read(proxy.Get("srcvar1"), 0f);
                            step.B = Read(proxy.Get("min"), 0f);
                            step.C = Read(proxy.Get("max"), 1f);
                            break;
                        case "linearramp":
                            step.A = Read(proxy.Get("rate"), 1f);
                            step.B = Read(proxy.Get("initialvalue"), 0f);
                            break;
                        case "uniformnoise": case "gaussiannoise":
                            step.A = Read(proxy.Get("minval"), proxy.Name == "uniformnoise" ? 0f : -float.MaxValue);
                            step.B = Read(proxy.Get("maxval"), proxy.Name == "uniformnoise" ? 1f : float.MaxValue);
                            step.C = Read(proxy.Get("mean"), 0f);
                            step.D = Read(proxy.Get("halfwidth"), 1f);
                            break;
                        case "exponential":
                            step.A = Read(proxy.Get("srcvar1"), 0f);
                            step.B = Read(proxy.Get("scale"), 1f);
                            step.C = Read(proxy.Get("offset"), 0f);
                            step.D = Read(proxy.Get("maxval"), float.MaxValue);
                            break;
                        case "lessorequal":
                            step.A = Read(proxy.Get("srcvar1"), 0f);
                            step.B = Read(proxy.Get("srcvar2"), 0f);
                            step.C = Read(proxy.Get("lessequalvar"), 0f);
                            step.D = Read(proxy.Get("greatervar"), 0f);
                            break;
                        case "playerproximity":
                            step.A = Read(proxy.Get("scale"), 1f);
                            Nearby = true;
                            break;
                        case "currenttime": break;
                        case "texturetransform":
                            step.A = Read(proxy.Get("translatevar"), 0f);
                            step.B = Read(proxy.Get("scalevar"), 1f);
                            break;
                        case "animatedtexture":
                            result = proxy.Get("animatedtextureframenumvar") ?? "$frame";
                            step.A = Read(proxy.Get("animatedtextureframerate"), 15f);
                            break;
                        case "texturescroll":
                            result = proxy.Get("texturescrollvar");
                            // the shader does these two by itself.
                            if (SourceGeometry.ScrollsInShader(surface, result)) continue;
                            step.A = Read(proxy.Get("texturescrollrate"), 1f);
                            step.B = Read(proxy.Get("texturescrollangle"), 0f);
                            step.C = Read(proxy.Get("texturescrollscale"), 1f);
                            break;
                        default: continue;
                    }
                    if (string.IsNullOrEmpty(result)) continue;
                    (step.Result, step.Part) = Name(result);
                    step.Wide = step.Part < 0 && (wide[step.Result] || step.A.Variable >= 0 && step.A.Part < 0 && wide[step.A.Variable]);
                    if (step.Wide) wide[step.Result] = true;
                    Steps.Add(step);
                }
                for (int i = 0; i < Effects.Length; i++)
                {
                    Outputs[i] = -1;
                    foreach (var step in Steps) if (names.TryGetValue(Effects[i], out int at) && at == step.Result) Outputs[i] = at;
                }
            }

            internal int Find(string name) => names.TryGetValue(name, out int index) ? index : -1;

            internal Vector4 Default(string name)
            {
                string text = surface.Parameter(name);
                if (name.EndsWith("transform", StringComparison.OrdinalIgnoreCase))
                {
                    var (first, second) = SourceContent.SurfaceMaterial.ParseTransform(text);
                    return new Vector4(first.z, second.z, first.x, second.y);
                }
                if (text != null && text.TrimStart().StartsWith("[") || text != null && text.TrimStart().StartsWith("{")) return surface.Vector(name, Vector3.zero);
                float fallback = name.ToLowerInvariant() is "$alpha" or "$color" or "$color2" or "$envmaptint" or "$refracttint" or "$tint" or "$saturation" or "$envmapsaturation" ? 1f : 0f;
                return Vector4.one * surface.Number(name, fallback);
            }

            private (int Index, int Part) Name(string text)
            {
                int part = -1, bracket = text.IndexOf('[');
                if (bracket > 0)
                {
                    if (bracket + 1 < text.Length && text[bracket + 1] is >= '0' and <= '3') part = text[bracket + 1] - '0';
                    text = text.Substring(0, bracket);
                }
                if (!names.TryGetValue(text, out int index))
                {
                    names[text] = index = start.Count;
                    start.Add(Default(text));
                    string given = surface.Parameter(text)?.TrimStart() ?? "";
                    wide.Add(given.StartsWith("[") || given.StartsWith("{") || text.EndsWith("transform", StringComparison.OrdinalIgnoreCase));
                }
                return (index, part);
            }

            private Operand Read(string text, float fallback)
            {
                if (string.IsNullOrWhiteSpace(text)) return new Operand { Value = fallback, Variable = -1, Part = -1 };
                if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
                    return new Operand { Value = value, Variable = -1, Part = -1, Given = true };
                var (index, part) = Name(text);
                return new Operand { Variable = index, Part = part, Given = true };
            }
        }

        private sealed class Instance
        {
            internal readonly Program Program;
            internal readonly Material Material;
            internal Renderer Owner;
            private readonly Vector4[] values;
            private readonly Dictionary<string, float> remote = new(StringComparer.OrdinalIgnoreCase);
            private readonly string picture, layer, bump;
            private int shownPicture, shownLayer, shownBump;

            internal Instance(Program program, Material material)
            {
                Program = program;
                Material = material;
                values = program.Fresh();
                picture = Name(Base);
                layer = Name(Layer);
                bump = Name(Normal);

                string Name(int slot) => material.HasProperty(slot) && material.GetTexture(slot) is { } texture ? texture.name : null;
            }

            internal void Set(string variable, float value)
            {
                int at = Program.Find(variable);
                if (at >= 0) values[at] = Vector4.one * value;
                remote[variable] = value;
            }

            internal void Run(float time, Vector3 eye, SourceContent content)
            {
                foreach (var step in Program.Steps)
                {
                    var before = values[step.Result];
                    if (step.Name is "texturescroll" or "texturetransform")
                    {
                        if (step.Name == "texturetransform")
                        {
                            float across = step.B.Given ? step.B.Read(values, 0) : before.z, up = step.B.Given ? step.B.Read(values, 1) : before.w;
                            values[step.Result] = new Vector4(step.A.Read(values, 0), step.A.Read(values, 1), across, up);
                        }
                        else
                        {
                            float turn = step.B.Read(values, 0) * Mathf.Deg2Rad, far = time * step.A.Read(values, 0), scale = step.C.Read(values, 0);
                            values[step.Result] = new Vector4(Mathf.Repeat(Mathf.Cos(turn) * far, 1f), Mathf.Repeat(Mathf.Sin(turn) * far, 1f), scale, scale);
                        }
                        continue;
                    }
                    if (step.Part >= 0) before[step.Part] = Work(step, step.A.Part >= 0 ? step.A.Part : 0, time, eye, content);
                    else if (step.Wide) for (int i = 0; i < 3; i++) before[i] = Work(step, i, time, eye, content);
                    else before = Vector4.one * Work(step, 0, time, eye, content);
                    values[step.Result] = before;
                }
                Show(content);
            }

            private float Work(in Step step, int part, float time, Vector3 eye, SourceContent content)
            {
                float a = step.A.Read(values, part), b = step.B.Read(values, part);
                switch (step.Name)
                {
                    case "sine":
                        float period = step.C.Read(values, part);
                        return (b - a) * (Mathf.Sin(2f * Mathf.PI * (time - step.D.Read(values, part)) / (period == 0f ? 1f : period)) * .5f + .5f) + a;
                    case "add": return a + b;
                    case "subtract": return a - b;
                    case "multiply": return a * b;
                    case "divide": return b != 0f ? a / b : a;
                    case "equals": return a;
                    case "abs": return Mathf.Abs(a);
                    case "frac": return a - (int)a;
                    case "int": return (int)a;
                    case "clamp":
                        float c = step.C.Read(values, part);
                        return Mathf.Clamp(a, Mathf.Min(b, c), Mathf.Max(b, c));
                    case "linearramp": return a * time + b;
                    case "uniformnoise": return UnityEngine.Random.Range(a, b);
                    case "gaussiannoise":
                        float bell = Mathf.Sqrt(-2f * Mathf.Log(Mathf.Max(UnityEngine.Random.value, 1e-6f))) * Mathf.Cos(2f * Mathf.PI * UnityEngine.Random.value);
                        return Mathf.Clamp(step.C.Read(values, part) + bell * step.D.Read(values, part), Mathf.Min(a, b), Mathf.Max(a, b));
                    case "exponential": return Mathf.Min(b * Mathf.Exp(a + step.C.Read(values, part)), step.D.Read(values, part));
                    case "lessorequal": return a <= b ? step.C.Read(values, part) : step.D.Read(values, part);
                    case "playerproximity": return Owner ? Vector3.Distance(eye, Owner.bounds.center) / SourceBsp.Units * a : 0f;
                    case "currenttime": return time;
                    case "animatedtexture": return Mathf.Floor(a * time);
                    default: return values[step.Result][part];
                }
            }

            private bool Changed(int effect, out Vector4 value)
            {
                if (remote.TryGetValue(Effects[effect], out float told) && Program.Outputs[effect] < 0)
                {
                    value = Vector4.one * told;
                    return true;
                }
                int at = Program.Outputs[effect];
                value = at >= 0 ? values[at] : default;
                return at >= 0;
            }

            private Vector4 Current(int effect) => Changed(effect, out var value) ? value : Program.Default(Effects[effect]);

            private void Show(SourceContent content)
            {
                if (Changed(0, out var alpha)) Material.SetFloat(Alpha, Mathf.Clamp01(alpha.x));
                bool first = Changed(1, out _), second = Changed(2, out _);
                if (first || second)
                {
                    Vector4 one = Current(1), two = Current(2);
                    var mixed = Vector4.one;
                    for (int i = 0; i < 3; i++) mixed[i] = Mathf.Pow(Mathf.Max(0f, one[i]), 2.2f) * Mathf.Pow(Mathf.Max(0f, two[i]), 2.2f);
                    Material.SetVector(ColorId, mixed);
                }
                if (Changed(3, out var frame)) Frame(content, Base, picture, ref shownPicture, frame.x);
                if (Changed(4, out frame)) Frame(content, Layer, layer, ref shownLayer, frame.x);
                if (Changed(5, out frame)) Frame(content, Normal, bump, ref shownBump, frame.x);
                Move(6, Base);
                Move(7, Layer);
                Move(8, Normal);
                if (Changed(9, out var tint)) Material.SetVector(EnvTint, tint);
                bool contrast = Changed(10, out var amount), saturation = Changed(11, out var rich);
                if (contrast || saturation)
                {
                    var response = Material.GetVector(EnvResponse);
                    if (contrast) response.x = amount.x;
                    if (saturation) response.y = rich.x;
                    Material.SetVector(EnvResponse, response);
                }
                bool bend = Changed(12, out var bending), harsh = Changed(14, out var harshness), vivid = Changed(15, out var vividness), core = Changed(17, out var offset);
                if (bend || harsh || vivid || core)
                {
                    var screen = Material.GetVector(Screen);
                    if (harsh) screen.x = harshness.x;
                    if (vivid) screen.y = vividness.x;
                    if (bend) screen.z = bending.x;
                    if (core) screen.x = offset.x;
                    Material.SetVector(Screen, screen);
                }
                if (Changed(13, out var refracted)) Material.SetVector(RefractTint, new Vector4(refracted.x, refracted.y, refracted.z, Material.GetVector(RefractTint).w));
            }

            private void Move(int effect, int slot)
            {
                if (!Changed(effect, out var moved)) return;
                Material.SetTextureOffset(slot, new Vector2(moved.x, moved.y));
                Material.SetTextureScale(slot, new Vector2(moved.z, moved.w));
            }

            private void Frame(SourceContent content, int slot, string path, ref int shown, float frame)
            {
                if (string.IsNullOrEmpty(path)) return;
                int wanted = (int)frame;
                if (wanted == shown) return;
                shown = wanted;
                var image = content.TextureFrame(path, wanted, true, slot == Normal);
                if (image) Material.SetTexture(slot, image);
            }
        }
    }
}
