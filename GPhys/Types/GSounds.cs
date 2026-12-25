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

using System.Collections.Generic;
using UnityEngine;

namespace GPhys
{
    public static class GSounds
    {
        private static readonly Dictionary<string, AudioClip> clips = new(512);

        public static AudioClip Get(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            var bundle = Plugin.Instance ? Plugin.Instance.AssetBundle : null;
            if (!bundle) return null;
            clip = bundle.LoadAsset<AudioClip>(name);
            if (!clip) Log.Warn($"sound '{name}' isnt in the bundle, someone forgot to pack it");
            clips[name] = clip;
            return clip;
        }

        public static void Forget() => clips.Clear();
    }
}
