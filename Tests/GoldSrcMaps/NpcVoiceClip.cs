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
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using GPhys.Types.Studio;
using GPhys.Types.Choreo;
using UnityEngine;

internal static class NpcVoiceClip
{
    public static async Task<string> Record(StudioActor actor, string label, string output)
    {
        var source = actor.Voice;
        if (!source.clip || !source.isPlaying ||
            !ChoreoAssets.Bank.Resolve(source.clip.name, actor.Female, out var sound, out var data) ||
            sound != source.clip || data == null || data.Phones.Length == 0)
            throw new Exception(label + " did not start a bundled, phoneme-timed voice.");
        var rig = actor.Rig;
        var mouth = new List<(SkinnedMeshRenderer mesh, int index)>();
        var input = new float[SourceTables.Controllers.Length];
        var descs = new float[SourceTables.Descs.Length];
        var driven = new HashSet<int>();
        foreach (int key in SourceTables.Keys)
        {
            Array.Clear(input, 0, input.Length);
            input[key] = 1;
            rig.Face.Flex.Run(input, descs);
            for (int i = 0; i < descs.Length; i++) if (descs[i] > .01f) driven.Add(i);
        }
        foreach (var mesh in rig.Renderers)
            for (int i = 0; i < mesh.sharedMesh.blendShapeCount; i++)
            {
                var parts = mesh.sharedMesh.GetBlendShapeName(i).Split(':');
                if (parts.Length > 1 && int.TryParse(parts[1], out int desc) && driven.Contains(desc))
                    mouth.Add((mesh, i));
            }
        if (mouth.Count == 0) throw new Exception(label + " lacks mouth blend shapes.");
        string name = "voice-" + label;
        using var clip = new NpcClip(output, name);
        File.Copy(Path.Combine(Application.dataPath, "BundledAssets/GPhys/Choreo/Voice", sound.name + ".wav"),
            Path.Combine(output, name, "voice.wav"), true);
        var lip = actor.Lip;
        int count = Mathf.CeilToInt(sound.length * 20), moving = 0;
        actor.StopSpeaking();
        lip.enabled = false;
        try
        {
            var neutral = new float[mouth.Count];
            for (int frame = 0; frame < count; frame++)
            {
                await Awaitable.NextFrameAsync();
                float time = frame / 20f;
                lip.Apply(null, time, sound.length, 0);
                for (int i = 0; i < mouth.Count; i++)
                    neutral[i] = mouth[i].mesh.GetBlendShapeWeight(mouth[i].index);
                lip.Apply(data, time, sound.length, .05f);
                for (int i = 0; i < mouth.Count; i++)
                    if (Mathf.Abs(neutral[i] - mouth[i].mesh.GetBlendShapeWeight(mouth[i].index)) > 1f)
                    {
                        moving++;
                        break;
                    }
                bool alien = label == "vortigaunt";
                var eye = actor.EyePosition();
                var focus = eye - Vector3.up * (alien ? .07f : .045f);
                var cam = focus + actor.transform.forward * (alien ? .35f : .33f) + Vector3.up * (alien ? .055f : .025f);
                bool still = frame == 0 || frame == count / 3 || frame == count * 2 / 3;
                clip.Capture(cam, focus, $"{label}  /  {time:F2} s", still ? $"{name}-{frame:D3}" : null);
            }
        }
        finally { lip.enabled = true; }
        if (moving < 3) throw new Exception($"{label} voice drove only {moving}/{count} frames.");
        return $"{label}: {sound.name}, {data.Phones.Length} phonemes, {moving}/{count} mouth frames";
    }
}
