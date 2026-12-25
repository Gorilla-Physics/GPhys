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
using System.Text;
using UnityEngine;

namespace GPhys.Types.Studio
{
    // virtualmodel.cpp for people who already have half the animations. whatever the bundle never baked comes out of the game's own .mdl.
    public sealed class StudioModelAnims
    {
        private const int BoneSize = 216, PoseSize = 20, AnimSize = 100, SequenceSize = 212, MovementSize = 44, EventSize = 80, LayerSize = 24, RuleSize = 152;

        private static readonly Dictionary<string, string> Models = new(StringComparer.OrdinalIgnoreCase)
        {
            ["AlyxAnims"] = "models/alyx.mdl", ["BarneyAnims"] = "models/barney.mdl", ["EliAnims"] = "models/eli.mdl",
            ["KleinerAnims"] = "models/kleiner.mdl", ["MossmanAnims"] = "models/mossman.mdl", ["BreenAnims"] = "models/breen.mdl",
            ["GManAnims"] = "models/gman.mdl", ["MagnussonAnims"] = "models/magnusson.mdl", ["MonkAnims"] = "models/monk.mdl",
            ["OdessaAnims"] = "models/odessa.mdl", ["VortigauntAnims"] = "models/vortigaunt.mdl",
            ["CitizenAnims_male"] = "models/humans/group01/male_01.mdl", ["CitizenAnims_female"] = "models/humans/group01/female_01.mdl",
            ["CombineSoldierAnims"] = "models/combine_soldier.mdl", ["MetropoliceAnims"] = "models/police.mdl",
            ["ZombieClassicAnims"] = "models/zombie/classic.mdl", ["ZombieFastAnims"] = "models/zombie/fast.mdl",
            ["ZombiePoisonAnims"] = "models/zombie/poison.mdl", ["ZombineAnims"] = "models/zombie/zombie_soldier.mdl",
        };

        private readonly Func<string, byte[]> read;
        private readonly Dictionary<string, StudioAnimLibrary> done = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Model> models = new(StringComparer.OrdinalIgnoreCase);

        public StudioModelAnims(Func<string, byte[]> read) => this.read = read;

        public StudioAnimLibrary Extend(string name, StudioAnimLibrary baked)
        {
            if (baked == null || !Models.TryGetValue(name, out string root)) return baked;
            if (done.TryGetValue(name, out var library)) return library;
            library = baked;
            try
            {
                var add = new List<Model>();
                Collect(root, add, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                add.RemoveAll(model => !model.SameBones(baked));
                int before = baked.Sequences.Length, poses = baked.PoseParams.Length;
                if (add.Count > 0) library = new StudioAnimLibrary(baked, add);
                if (library.Sequences.Length != before)
                    Log.Chatty($"[Source] {root} knew {library.Sequences.Length - before} moves and {library.PoseParams.Length - poses} joints our bundle didn't.");
            }
            catch (Exception error) when (error is ArgumentException or IndexOutOfRangeException or OverflowException or InvalidOperationException)
            {
                Log.Warn($"[Source] {root} has cursed animations, using our own: {error.Message}");
            }
            return done[name] = library;
        }

        // the root goes first, then everything it includes, same as valve's group list.
        private void Collect(string path, List<Model> into, HashSet<string> seen)
        {
            if (!seen.Add(path) || Load(path) is not { } model) return;
            into.Add(model);
            foreach (string include in model.Includes) Collect(include, into, seen);
        }

        private Model Load(string path)
        {
            if (models.TryGetValue(path, out var model)) return model;
            var data = read(path);
            if (data != null && data.Length > 408 && Encoding.ASCII.GetString(data, 0, 4) == "IDST")
            {
                model = new Model(data);
                if (model.Int(352) > 0) model.Blocks = read(path[..^4] + ".ani");
            }
            return models[path] = model;
        }

        internal sealed class Model
        {
            internal readonly byte[] Data;
            internal byte[] Blocks;
            internal readonly string[] Includes;

            internal Model(byte[] data)
            {
                Data = data;
                Includes = new string[Mathf.Clamp(Int(336), 0, 64)];
                for (int i = 0, at = Int(340); i < Includes.Length; i++, at += 8) Includes[i] = Text(at + Int(at + 4)).Replace('\\', '/').ToLowerInvariant();
            }

            internal int Bones => Int(156);
            internal int Int(int at) => BitConverter.ToInt32(Data, at);
            internal float Float(int at) => BitConverter.ToSingle(Data, at);
            internal Vector3 Vector(int at) => new(Float(at), Float(at + 4), Float(at + 8));

            internal string Text(int at)
            {
                int end = at;
                while (Data[end] != 0) end++;
                return Encoding.UTF8.GetString(Data, at, end - at);
            }

            internal string Name(int at, int from)
            {
                int offset = Int(at);
                return offset == 0 ? "" : Text(from + offset);
            }

            internal bool SameBones(StudioAnimLibrary baked)
            {
                if (Bones > baked.Bones.Length) return false;
                for (int i = 0, at = Int(160); i < Bones; i++, at += BoneSize)
                    if (!Name(at, at).Equals(baked.Bones[i].name, StringComparison.OrdinalIgnoreCase)) return false;
                return true;
            }

            internal IEnumerable<(string name, int at)> Sequences()
            {
                for (int i = 0, at = Int(192); i < Int(188); i++, at += SequenceSize) yield return (Name(at + 4, at), at);
            }

            internal StudioAnimLibrary.PoseParam Pose(int index)
            {
                int at = Int(304) + PoseSize * index;
                return new StudioAnimLibrary.PoseParam { name = Name(at, at), start = Float(at + 8), end = Float(at + 12), loop = Float(at + 16) };
            }

            internal int PoseCount => Int(300);

            internal StudioAnimLibrary.ScaleSet Scales(StudioAnimLibrary baked)
            {
                int total = baked.Bones.Length;
                var set = new StudioAnimLibrary.ScaleSet { posScale = new Vector3[total], rotScale = new Vector3[total] };
                for (int i = 0; i < total; i++)
                {
                    int at = Int(160) + BoneSize * i;
                    set.posScale[i] = i < Bones ? Vector(at + 72) : baked.Bones[i].posScale;
                    set.rotScale[i] = i < Bones ? Vector(at + 84) : baked.Bones[i].rotScale;
                }
                return set;
            }

            // -1 is "there's nothing here", 0 is this file, and the rest live in the .ani.
            private int Where(int block, int index, int anim, int mdl, int ani) =>
                block == 0 ? mdl + anim + index : block < 0 || Blocks == null ? -1 : ani + Int(Int(356) + 8 * block) + index;

            internal StudioAnimLibrary.Anim Anim(int index, int mdl, int ani, int scales)
            {
                int at = Int(184) + AnimSize * index;
                var anim = new StudioAnimLibrary.Anim
                {
                    name = Name(at + 4, at), fps = Float(at + 8), flags = Int(at + 12), numFrames = Int(at + 16), sectionFrames = Int(at + 84), scaleSet = scales,
                };
                if (anim.sectionFrames > 0)
                {
                    anim.sections = new int[anim.numFrames / anim.sectionFrames + (anim.numFrames > anim.sectionFrames ? 2 : 1)];
                    for (int i = 0, from = at + Int(at + 80); i < anim.sections.Length; i++, from += 8)
                        anim.sections[i] = Where(Int(from), Int(from + 4), at, mdl, ani);
                }
                else anim.sections = new[] { Where(Int(at + 52), Int(at + 56), at, mdl, ani) };

                anim.movements = new StudioAnimLibrary.Movement[Int(at + 20)];
                for (int i = 0, from = at + Int(at + 24); i < anim.movements.Length; i++, from += MovementSize)
                    anim.movements[i] = new StudioAnimLibrary.Movement
                    {
                        endFrame = Int(from), flags = Int(from + 4), v0 = Float(from + 8), v1 = Float(from + 12), angle = Float(from + 16),
                        vector = Vector(from + 20), position = Vector(from + 32),
                    };
                anim.ikRules = Rules(at);
                return anim;
            }

            private StudioAnimLibrary.IKRule[] Rules(int at)
            {
                int count = Int(at + 60), block = Int(at + 52);
                byte[] data = Data;
                int from = at + Int(at + 64);
                if (count > 0 && Int(at + 64) == 0)
                {
                    from = Int(at + 68) == 0 ? -1 : Where(block, Int(at + 68), at, 0, 0);
                    if (block != 0) data = Blocks;
                }
                if (count <= 0 || from < 0) return Array.Empty<StudioAnimLibrary.IKRule>();
                int I(int o) => BitConverter.ToInt32(data, o);
                float F(int o) => BitConverter.ToSingle(data, o);
                var rules = new StudioAnimLibrary.IKRule[count];
                for (int i = 0; i < count; i++, from += RuleSize)
                    rules[i] = new StudioAnimLibrary.IKRule
                    {
                        type = I(from + 4), chain = I(from + 8), bone = I(from + 12), slot = I(from + 16), height = F(from + 20), radius = F(from + 24),
                        floor = F(from + 28), start = F(from + 76), peak = F(from + 80), tail = F(from + 84), end = F(from + 88),
                        contact = F(from + 96), drop = F(from + 100), top = F(from + 104),
                    };
                return rules;
            }

            internal StudioAnimLibrary.Sequence Sequence(int at, int index, int bones, Func<int, int> pose, Func<int, int> anim, Func<int, int> sequence)
            {
                var s = new StudioAnimLibrary.Sequence
                {
                    index = index, name = Name(at + 4, at), activity = Name(at + 8, at), flags = Int(at + 12), actWeight = Int(at + 20),
                    groupX = Int(at + 68), groupY = Int(at + 72), param0 = pose(Int(at + 76)), param1 = pose(Int(at + 80)),
                    paramStart0 = Float(at + 84), paramStart1 = Float(at + 88), paramEnd0 = Float(at + 92), paramEnd1 = Float(at + 96),
                    fadeIn = Float(at + 104), fadeOut = Float(at + 108), nextSeq = Int(at + 136) > 0 ? sequence(Int(at + 136)) : -1,
                    cyclePose = pose(Int(at + 180)), weights = new float[bones],
                };
                s.anims = new int[s.groupX * s.groupY];
                for (int i = 0; i < s.anims.Length; i++) s.anims[i] = anim(BitConverter.ToInt16(Data, at + Int(at + 60) + 2 * i));
                for (int i = 0; i < Bones; i++) s.weights[i] = Float(at + Int(at + 156) + 4 * i);
                if (Int(at + 160) != 0)
                {
                    s.poseKeys = new float[Math.Max(2 * s.groupX, s.groupX + s.groupY)];
                    for (int i = 0; i < s.poseKeys.Length; i++) s.poseKeys[i] = Float(at + Int(at + 160) + 4 * i);
                }
                s.events = new StudioAnimLibrary.Event[Int(at + 24)];
                for (int i = 0, from = at + Int(at + 28); i < s.events.Length; i++, from += EventSize)
                    s.events[i] = new StudioAnimLibrary.Event
                    {
                        cycle = Float(from), id = Int(from + 4), type = Int(from + 8), options = Text(from + 12), name = Name(from + 76, from),
                    };
                s.autoLayers = new StudioAnimLibrary.AutoLayer[Int(at + 148)];
                for (int i = 0, from = at + Int(at + 152); i < s.autoLayers.Length; i++, from += LayerSize)
                    s.autoLayers[i] = new StudioAnimLibrary.AutoLayer
                    {
                        sequence = sequence(BitConverter.ToInt16(Data, from)), pose = pose(BitConverter.ToInt16(Data, from + 2)), flags = Int(from + 4),
                        start = Float(from + 8), peak = Float(from + 12), tail = Float(from + 16), end = Float(from + 20),
                    };
                s.keyValues = Int(at + 176) > 0 ? Encoding.UTF8.GetString(Data, at + Int(at + 172), Int(at + 176)).TrimEnd('\0') : "";
                Vector3 min = StudioAnimLibrary.PosToUnity(Vector(at + 32)), max = StudioAnimLibrary.PosToUnity(Vector(at + 44));
                s.bounds = new Bounds((min + max) * .5f, new Vector3(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y), Mathf.Abs(max.z - min.z)));
                return s;
            }
        }
    }

    public sealed partial class StudioAnimLibrary
    {
        private bool Knows(string name) => sequenceLookup.TryGetValue(name, out int at) && (Sequences[at].flags & Override) == 0;

        // the baked half stays exactly as it was, everything new gets glued on the end.
        internal StudioAnimLibrary(StudioAnimLibrary baked, List<StudioModelAnims.Model> models)
        {
            Bones = baked.Bones;
            Attachments = baked.Attachments;
            IKChains = baked.IKChains;
            foreach (var bone in baked.boneLookup) boneLookup[bone.Key] = bone.Value;
            foreach (var sequence in baked.sequenceLookup) sequenceLookup[sequence.Key] = sequence.Value;
            foreach (var activity in baked.activityLookup) activityLookup[activity.Key] = new List<int>(activity.Value);
            var poses = new List<PoseParam>(baked.PoseParams);
            var scales = new List<ScaleSet>(baked.ScaleSets);
            var anims = new List<Anim>(baked.Anims);
            var sequences = new List<Sequence>(baked.Sequences);
            var blobs = new List<byte[]> { baked.Blob };
            int size = baked.Blob.Length;

            // names first, so layers can point at stuff from a file that hasn't been opened yet.
            var fresh = new List<(StudioModelAnims.Model model, int at)>();
            foreach (var model in models)
                foreach (var (name, at) in model.Sequences())
                {
                    if ((model.Int(at + 12) & Override) != 0 || baked.Knows(name) ||
                        sequenceLookup.TryGetValue(name, out int taken) && taken >= baked.Sequences.Length) continue;
                    sequenceLookup[name] = baked.Sequences.Length + fresh.Count;
                    fresh.Add((model, at));
                }

            foreach (var group in fresh.GroupBy(entry => entry.model))
            {
                var model = group.Key;
                int mdl = size, ani = size + model.Data.Length, set = scales.Count;
                blobs.Add(model.Data);
                size += model.Data.Length;
                if (model.Blocks != null)
                {
                    blobs.Add(model.Blocks);
                    size += model.Blocks.Length;
                }
                scales.Add(model.Scales(baked));
                var names = model.Sequences().Select(entry => entry.name).ToArray();
                var pose = new int[model.PoseCount];
                for (int i = 0; i < pose.Length; i++)
                {
                    var param = model.Pose(i);
                    pose[i] = poses.FindIndex(known => known.name.Equals(param.name, StringComparison.OrdinalIgnoreCase));
                    if (pose[i] >= 0) continue;
                    pose[i] = poses.Count;
                    poses.Add(param);
                }
                var made = new Dictionary<int, int>();
                int Take(int index)
                {
                    if (made.TryGetValue(index, out int known)) return known;
                    anims.Add(model.Anim(index, mdl, ani, set));
                    return made[index] = anims.Count - 1;
                }
                foreach (var (_, at) in group)
                    sequences.Add(model.Sequence(at, sequences.Count, Bones.Length, i => i >= 0 && i < pose.Length ? pose[i] : -1, Take,
                        i => i >= 0 && i < names.Length && sequenceLookup.TryGetValue(names[i], out int target) ? target : -1));
            }

            PoseParams = poses.ToArray();
            ScaleSets = scales.ToArray();
            Anims = anims.ToArray();
            Sequences = sequences.ToArray();
            for (int i = baked.Sequences.Length; i < Sequences.Length; i++)
            {
                string activity = Sequences[i].activity;
                if (activity.Length == 0) continue;
                if (!activityLookup.TryGetValue(activity, out var list)) activityLookup[activity] = list = new List<int>();
                list.Add(i);
            }
            Blob = new byte[size];
            int cursor = 0;
            foreach (var blob in blobs)
            {
                Buffer.BlockCopy(blob, 0, Blob, cursor, blob.Length);
                cursor += blob.Length;
            }
        }
    }
}
