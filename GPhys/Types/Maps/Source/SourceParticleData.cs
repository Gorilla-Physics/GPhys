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
using System.IO;
using System.Text;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.Source
{
    // the .pcf half of particles. it's a binary dmx: a string table, a pile of elements, then everybody's attributes.
    internal sealed class SourceParticleLibrary
    {
        internal sealed class Node
        {
            internal string Type = "", Name = "";
            internal readonly Dictionary<string, object> Values = new();

            // valve never settled on spaces or underscores, so both count.
            internal static string Key(string name) => name.Replace('_', ' ').Trim().ToLowerInvariant();
            internal string Text(string key) => Values.TryGetValue(Key(key), out var value) ? value as string ?? "" : "";
            // valve renamed most of these once and still reads the old names. black mesa's files are full of them.
            internal string Function => Text("functionName").ToLowerInvariant() switch
            {
                "alpha_fade" => "alpha fade and decay",
                "alpha_fade_in_random" => "alpha fade in random",
                "alpha_fade_out_random" => "alpha fade out random",
                "alpha_random" => "alpha random",
                "basic_movement" => "movement basic",
                "color_fade" => "color fade",
                "color_random" => "color random",
                "lifespan_decay" => "lifespan decay",
                "lifetime_random" => "lifetime random",
                "position_within_sphere" => "position within sphere random",
                "position_offset_random" => "position modify offset random",
                "postion_lock_to_controlpoint" => "movement lock to control point",
                "radius_random" => "radius random",
                "radius_scale" => "radius scale",
                "randomforce" => "random force",
                "rotation_random" => "rotation random",
                "rotation_spin" => "rotation spin roll",
                "sequence_random" => "sequence random",
                "trail_length_random" => "trail length random",
                "initial velocity noise" => "velocity noise",
                var name => name
            };
            internal bool Has(string key) => Values.ContainsKey(Key(key));
            internal float Number(string key, float fallback = 0f) => Values.TryGetValue(Key(key), out var value) && value is float number && float.IsFinite(number) ? number : fallback;
            internal int Whole(string key, int fallback = 0) => Mathf.RoundToInt(Mathf.Clamp(Number(key, fallback), -1e9f, 1e9f));
            internal bool Flag(string key, bool fallback = false) => Number(key, fallback ? 1f : 0f) != 0f;
            internal Vector3 Vector(string key, Vector3 fallback = default) => Values.TryGetValue(Key(key), out var value) && value is Vector3 vector ? vector : fallback;
            internal Vector4 Tint(string key, Vector4 fallback) => Values.TryGetValue(Key(key), out var value) && value is Vector4 color ? color : fallback;
            internal List<Node> List(string key) => Values.TryGetValue(Key(key), out var value) && value is List<Node> list ? list : None;
            private static readonly List<Node> None = new();
        }

        private readonly SourceContent content;
        private readonly Dictionary<string, Node> systems = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> missing = new(StringComparer.OrdinalIgnoreCase);
        private bool loaded;

        internal SourceParticleLibrary(SourceContent content) => this.content = content;

        internal int Count
        {
            get
            {
                Load();
                return systems.Count;
            }
        }

        internal IEnumerable<Node> All
        {
            get
            {
                Load();
                return systems.Values;
            }
        }

        internal bool Has(string name)
        {
            Load();
            return !string.IsNullOrWhiteSpace(name) && systems.ContainsKey(name);
        }

        internal Node Find(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            Load();
            if (systems.TryGetValue(name, out var found)) return found;
            if (missing.Add(name)) Log.Warn($"[Source] no particle effect called {name}. it exists only in our hearts.");
            return null;
        }

        private void Load()
        {
            if (loaded) return;
            loaded = true;
            if (content.Read("particles/particles_manifest.txt") is not byte[] manifest) return;
            var tokens = MapKeyValues.Tokenize(Encoding.UTF8.GetString(manifest).TrimStart('\uFEFF'));
            for (int i = 0; i + 1 < tokens.Count; i++)
            {
                if (!tokens[i].Equals("file", StringComparison.OrdinalIgnoreCase)) continue;
                string file = tokens[++i].TrimStart('!');
                if (content.Read(file) is not byte[] bytes) continue;
                try
                {
                    // the later file wins a name fight, same as over there.
                    foreach (var node in Parse(bytes)) if (node.Type == "DmeParticleSystemDefinition") systems[node.Name] = node;
                }
                catch (Exception error) when (error is IOException or ArgumentException or IndexOutOfRangeException or OverflowException)
                {
                    Log.Warn($"[Source] {file} is not a particle file i can read: {error.Message}");
                }
            }
        }

        internal static Node[] Parse(byte[] data)
        {
            int at = Array.IndexOf(data, (byte)'\n') + 1;
            string head = Encoding.ASCII.GetString(data, 0, Math.Max(0, at));
            // HL2: tools could write binary 3 to 5 too, but every pcf in the hl2, ep1 and ep2 vpks is binary 2.
            if (!head.Contains("encoding binary 2 ")) throw new InvalidDataException("not binary dmx 2");
            at++;
            var strings = new string[UShort()];
            for (int i = 0; i < strings.Length; i++) strings[i] = Text();
            int count = Int();
            if (count < 0 || count > data.Length / 19) throw new InvalidDataException("silly element count");
            var nodes = new Node[count];
            for (int i = 0; i < count; i++)
            {
                nodes[i] = new Node { Type = strings[UShort()], Name = Text() };
                at += 16;
            }
            foreach (var node in nodes)
            {
                int attributes = Int();
                for (int i = 0; i < attributes; i++)
                {
                    string name = Node.Key(strings[UShort()]);
                    int type = data[at++];
                    if (type <= 14)
                    {
                        node.Values[name] = Value(type);
                        continue;
                    }
                    int length = Int();
                    if (length < 0 || length > data.Length - at) throw new InvalidDataException("silly array length");
                    var list = new List<Node>();
                    for (int j = 0; j < length; j++) if (Value(type - 14) is Node item) list.Add(item);
                    if (type == 15) node.Values[name] = list;
                }
            }
            return nodes;

            int UShort()
            {
                at += 2;
                return BitConverter.ToUInt16(data, at - 2);
            }

            int Int()
            {
                at += 4;
                return BitConverter.ToInt32(data, at - 4);
            }

            float Float()
            {
                at += 4;
                return BitConverter.ToSingle(data, at - 4);
            }

            string Text()
            {
                int end = Array.IndexOf(data, (byte)0, at);
                if (end < 0) throw new InvalidDataException("text without an end");
                string text = Encoding.UTF8.GetString(data, at, end - at);
                at = end + 1;
                return text;
            }

            object Value(int type)
            {
                switch (type)
                {
                    case 1:
                        int index = Int();
                        return (uint)index < nodes.Length ? nodes[index] : null;
                    case 2: return (float)Int();
                    case 3: return Float();
                    case 4: return data[at++] != 0 ? 1f : 0f;
                    case 5: return Text();
                    case 6:
                        int skip = Int();
                        if (skip < 0) throw new InvalidDataException("negative blob");
                        at += skip;
                        return null;
                    case 7: return Int() / 10000f;
                    case 8:
                        at += 4;
                        return new Vector4(data[at - 4], data[at - 3], data[at - 2], data[at - 1]) / 255f;
                    case 9: return new Vector2(Float(), Float());
                    case 10 or 12: return new Vector3(Float(), Float(), Float());
                    case 11 or 13: return new Vector4(Float(), Float(), Float(), Float());
                    case 14:
                        at += 64;
                        return null;
                    default: throw new InvalidDataException("unknown attribute type " + type);
                }
            }
        }
    }

    // CSheet. a vtf with a contact sheet stapled to it.
    internal sealed class SourceSheet
    {
        internal struct Frame
        {
            internal float Start;
            internal Vector4 Uv; // left, top, right, bottom
        }

        internal sealed class Sequence
        {
            internal bool Clamp;
            internal float Span;
            internal Frame[] Frames = Array.Empty<Frame>();
        }

        internal static readonly Vector4 Whole = new(0, 0, 1, 1);
        internal readonly Sequence[] Sequences;

        internal SourceSheet(byte[] data)
        {
            using var input = new BinaryReader(new MemoryStream(data, false));
            int images = input.ReadInt32() != 0 ? 4 : 1, count = input.ReadInt32();
            if (count is < 0 or > 1024) throw new InvalidDataException("silly sheet");
            Sequences = new Sequence[Math.Max(64, count)];
            Sequence first = null;
            for (int i = 0; i < count; i++)
            {
                int index = input.ReadInt32();
                var sequence = new Sequence { Clamp = (input.ReadInt32() & 1) != 0 };
                int frames = input.ReadInt32();
                if (frames < 0 || frames > data.Length / 20) throw new InvalidDataException("silly sheet frames");
                input.ReadSingle();
                sequence.Frames = new Frame[frames];
                for (int j = 0; j < frames; j++)
                {
                    float time = input.ReadSingle();
                    sequence.Frames[j].Start = sequence.Span;
                    sequence.Frames[j].Uv = new Vector4(input.ReadSingle(), input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                    input.BaseStream.Seek(16 * (images - 1), SeekOrigin.Current);
                    sequence.Span += time;
                }
                if ((uint)index >= Sequences.Length) continue;
                Sequences[index] = sequence;
                first ??= sequence;
            }
            for (int i = 0; i < Sequences.Length; i++) Sequences[i] ??= first ?? new Sequence();
        }

        internal Sequence At(float index) => Sequences[Mathf.Clamp((int)index, 0, Sequences.Length - 1)];

        // cycle is how many times the whole sequence went by.
        internal static void Sample(Sequence sequence, float cycle, out Vector4 now, out Vector4 next, out float blend)
        {
            now = next = Whole;
            blend = 0f;
            int count = sequence.Frames.Length;
            if (count == 0) return;
            now = next = sequence.Frames[0].Uv;
            if (count == 1 || sequence.Span <= 0f) return;
            float time = (sequence.Clamp ? Mathf.Clamp01(cycle) : Mathf.Repeat(cycle, 1f)) * sequence.Span;
            int frame = count - 1;
            while (frame > 0 && sequence.Frames[frame].Start > time) frame--;
            now = sequence.Frames[frame].Uv;
            bool last = frame == count - 1;
            next = last ? sequence.Clamp ? now : sequence.Frames[0].Uv : sequence.Frames[frame + 1].Uv;
            float end = last ? sequence.Span : sequence.Frames[frame + 1].Start, start = sequence.Frames[frame].Start;
            blend = last && sequence.Clamp || end <= start ? 0f : Mathf.Clamp01((time - start) / (end - start));
        }
    }

    // everything the renderers want to know about a vmt.
    internal sealed class SourceParticleLook
    {
        internal Material Material;
        internal SourceSheet Sheet;
        internal bool Additive, Card, Blend, Packed, Plain;
        internal float Bright = 1f, MinSize, MaxSize = 20f, StartFade = 10f, EndFade = 20f, Height = 64f;
        internal Color Tint = Color.white;
        internal int Orientation;
        // what part of the texture is ours. only a Subrect has less than all of it.
        internal Vector4 Rect = SourceSheet.Whole;
        internal Texture2D[] Frames;
        internal float FrameRate;
        private int shown;

        // the AnimatedTexture proxy. it lives on the material, so every particle is on the same frame.
        internal void Animate(float now)
        {
            if (Frames == null) return;
            int frame = (int)(now * FrameRate) % Frames.Length;
            if (frame == shown || !Frames[frame]) return;
            Material.SetTexture("_BaseMap", Frames[shown = frame]);
        }
    }

    internal sealed partial class SourceGeometry
    {
        private SourceParticleStore effects;

        internal SourceParticleStore Effects => effects ??= new SourceParticleStore(content, Own);
        internal SourceParticleLibrary Particles => Effects.Library;
    }

    // definitions and the materials they wear. a map has one, and the bundle has one for everybody else.
    internal sealed class SourceParticleStore
    {
        private readonly Dictionary<string, SourceParticleLook> looks = new(StringComparer.OrdinalIgnoreCase);
        private readonly SourceContent content;
        private readonly Func<Material, Material> own;
        internal readonly SourceParticleLibrary Library;

        internal SourceParticleStore(SourceContent content, Func<Material, Material> own)
        {
            this.content = content;
            this.own = own;
            Library = new SourceParticleLibrary(content);
        }

        internal SourceParticleLook Look(string name)
        {
            name = SourceContent.Normalize(name);
            if (name.EndsWith(".vmt")) name = name.Substring(0, name.Length - 4);
            if (looks.TryGetValue(name, out var look)) return look;
            looks[name] = null;
            var proxies = new List<SourceMaterialProxies.Proxy>();
            var keys = content.RawMaterial(name, out string shader, proxies);
            // HL2: refract materials bend the picture behind them. nobody hands us that picture, so they use the
            // $fallbackmaterial valve wrote for dx8 cards. the ones without one stay invisible.
            if (shader.Equals("refract", StringComparison.OrdinalIgnoreCase))
                return looks[name] = keys.TryGetValue("$fallbackmaterial", out var other) ? Look(other) : null;
            if (shader.Equals("subrect", StringComparison.OrdinalIgnoreCase))
            {
                var whole = keys.TryGetValue("$material", out var sheet) ? Look(sheet) : null;
                if (whole == null || !Pair("$pos", out Vector2 corner) || !Pair("$size", out Vector2 size)) return null;
                var picture = whole.Material.GetTexture("_BaseMap");
                return looks[name] = new SourceParticleLook
                {
                    Material = whole.Material, Additive = whole.Additive, Plain = whole.Plain, Tint = whole.Tint, Height = size.y,
                    Rect = new Vector4(corner.x / picture.width, corner.y / picture.height, (corner.x + size.x) / picture.width, (corner.y + size.y) / picture.height)
                };
            }
            string path = keys.TryGetValue("$basetexture", out var image) ? image : name;
            bool card = shader.Equals("spritecard", StringComparison.OrdinalIgnoreCase), packed = card && Value("$extractgreenalpha") != 0f;
            // HL2: $dualsequence takes its colour from a second sequence. one texture sample per quad here, so vista smoke
            // keeps the first sequence for both. $depthblend and $ignorez need a shader of our own too.
            Texture2D texture = packed ? content.PackedParticle(path, keys.TryGetValue("$ramptexture", out var ramp) ? ramp : null) : content.Texture(path);
            var unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!texture || !unlit) return null;
            look = new SourceParticleLook
            {
                Card = card,
                Packed = packed,
                Sheet = content.Sheet(path),
                Additive = Value("$additive") != 0f || shader.Equals("sprite", StringComparison.OrdinalIgnoreCase),
                Height = packed ? texture.height / 2 : texture.height
            };
            // unlitgeneric without $vertexcolor and $vertexalpha never looks at what the particle wants.
            look.Plain = !look.Additive && shader.Equals("unlitgeneric", StringComparison.OrdinalIgnoreCase) && Value("$vertexcolor") == 0f && Value("$vertexalpha") == 0f;
            if (!card && proxies.Find(proxy => proxy.Name == "animatedtexture") is { } moving && content.Frames(path) is { } frames)
            {
                look.Frames = frames;
                look.FrameRate = SourceEntityIO.TryNumber(moving.Get("animatedtextureframerate") ?? "", out float fps) ? fps : 15f;
            }
            if (keys.TryGetValue("$color2", out var tint) && SourceEntityIO.TryVector(tint, out var rgb)) look.Tint = new Color(rgb.x, rgb.y, rgb.z);
            if (card)
            {
                look.Blend = Value("$blendframes", 1f) != 0f;
                // ONE, INVSRCALPHA with the colour multiplied twice comes out the same as a louder plain blend.
                look.Bright = Value("$overbrightfactor", 1f) * (1f + Value("$addself") + Value("$addbasetexture2"));
                look.MinSize = Value("$minsize");
                look.MaxSize = Value("$maxsize", 20f);
                look.StartFade = Value("$startfadesize", 10f);
                look.EndFade = Mathf.Max(look.StartFade + 1e-4f, Value("$endfadesize", 20f));
                look.Orientation = (int)Value("$orientation");
            }
            var material = own(new Material(unlit) { name = name });
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", look.Additive ? 2f : 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(look.Additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            look.Material = material;
            return looks[name] = look;

            bool Pair(string key, out Vector2 value)
            {
                value = default;
                var parts = keys.TryGetValue(key, out var text) ? text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();
                if (parts.Length < 2 || !SourceEntityIO.TryNumber(parts[0], out float x) || !SourceEntityIO.TryNumber(parts[1], out float y)) return false;
                value = new Vector2(x, y);
                return true;
            }

            float Value(string key, float fallback = 0f) => keys.TryGetValue(key, out var text) && SourceEntityIO.TryNumber(text, out float number) ? number : fallback;
        }
    }
}
