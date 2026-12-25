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
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    // icons and sounds that ride in the dll instead of the bundle. baked by Tools/GModPlayer/bake_weapon_select.py.
    internal static class WeaponSelectPack
    {
        internal const string ResourceName = "GPhys.WeaponSelect";

        private static readonly Dictionary<string, Rect> icons = new();
        private static readonly Dictionary<string, AudioClip> clips = new();
        private static bool tried;

        internal struct Arm
        {
            internal Vector3 hand;
            internal Quaternion rotation;
        }

        // left arm, right arm, left arm...
        internal sealed class ArmTrack
        {
            internal float fps;
            internal Arm[] arms;
            internal float Duration => (arms.Length / 2 - 1) / fps;
        }

        private static readonly Dictionary<string, ArmTrack> tracks = new();

        internal static ArmTrack Arms(string name)
        {
            Load();
            return tracks.TryGetValue(name, out var track) ? track : null;
        }

        internal static Texture2D Atlas { get; private set; }
        // atlas pixels per 640x480 hud unit.
        internal static float Scale { get; private set; } = 1f;

        internal static bool Icon(string name, out Rect pixels)
        {
            Load();
            pixels = default;
            return name != null && Atlas && icons.TryGetValue(name, out pixels);
        }

        internal static AudioClip Clip(string name)
        {
            Load();
            return clips.TryGetValue(name, out var clip) ? clip : null;
        }

        private static void Load()
        {
            if (tried) return;
            tried = true;
            try
            {
                using var packed = typeof(WeaponSelectPack).Assembly.GetManifestResourceStream(ResourceName);
                if (packed == null) throw new InvalidDataException("the weapon icons aren't in the dll");
                Read(packed);
            }
            catch (Exception e) { Log.Exception(e); }
        }

        internal static void Read(Stream packed)
        {
            tried = true;
            using var gzip = new GZipStream(packed, CompressionMode.Decompress);
            using var r = new BinaryReader(gzip);
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "GWS2") throw new InvalidDataException("that's not a weapon select pack");
            Scale = r.ReadInt32();
            // linear so nobody converts it, the hud is drawn in gamma.
            var atlas = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { name = "WeaponSelectIcons" };
            if (!atlas.LoadImage(r.ReadBytes(r.ReadInt32()))) throw new InvalidDataException("the icon atlas is broken");
            atlas.wrapMode = TextureWrapMode.Clamp;
            atlas.filterMode = FilterMode.Trilinear;
            atlas.hideFlags = HideFlags.HideAndDontSave;
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                string name = Name(r);
                icons[name] = new Rect(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            }
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                string name = Name(r);
                int rate = r.ReadInt32();
                var samples = new float[r.ReadInt32()];
                for (int i = 0; i < samples.Length; i++) samples[i] = r.ReadInt16() / 32768f;
                var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
                clip.SetData(samples, 0);
                clip.hideFlags = HideFlags.HideAndDontSave;
                clips[name] = clip;
            }
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                string name = Name(r);
                var track = new ArmTrack { fps = r.ReadSingle(), arms = new Arm[r.ReadInt32() * 2] };
                for (int i = 0; i < track.arms.Length; i++)
                    track.arms[i] = new Arm { hand = Vector(r), rotation = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) };
                tracks[name] = track;
            }
            Atlas = atlas;
        }

        private static Vector3 Vector(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static string Name(BinaryReader r) => Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
    }
}
