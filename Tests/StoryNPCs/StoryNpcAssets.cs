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
using UnityEditor;
using UnityEngine;

public static class StoryNpcAssets
{
    internal const string Story = "Assets/BundledAssets/GPhys/NPCs/StoryNpcs/";
    internal const string Choreo = "Assets/BundledAssets/GPhys/Choreo/";
    internal const string Citizen = "Assets/BundledAssets/GPhys/NPCs/Citizen/";
    private const string Bundle = "gphys";

    [MenuItem("GPhys/Author Story NPC Assets")]
    public static void Configure()
    {
        var report = new List<string>();
        Verify(report);
        int tagged = AssignBundle();
        string bank = Choreo + "SourceScenes.bytes";
        var voices = StoryVoiceIds(File.ReadAllBytes(bank));
        foreach (string id in voices)
        {
            string path = Choreo + "Voice/" + id + ".wav";
            if (!File.Exists(path)) continue;
            var importer = AssetImporter.GetAtPath(path);
            if (importer != null && importer.assetBundleName != Bundle)
            {
                importer.SetAssetBundleNameAndVariant(Bundle, "");
                tagged++;
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Story NPC assets: " + string.Join("; ", report) + "; tagged " + tagged + " assets for " + Bundle +
            ", " + voices.Count + " story voice lines.");
    }

    public static void Apply() => Configure();

    private static void Verify(List<string> report)
    {
        foreach (string face in new[] { "EliFace", "KleinerFace", "MossmanFace", "BreenFace", "GManFace", "MagnussonFace", "gman_briefcase" })
            Require(File.Exists(Story + "Faces/" + face + ".bytes"), face + ".bytes is missing.");
        foreach (string anims in new[] { "EliAnims", "KleinerAnims", "MossmanAnims", "BreenAnims", "GManAnims", "MagnussonAnims" })
            Require(File.Exists(Story + anims + ".bytes"), anims + ".bytes is missing.");
        int textures = Directory.GetFiles(Story + "Textures", "*.png").Length;
        Require(textures == 50, "Expected 50 story textures, found " + textures + ".");
        int audio = Directory.GetFiles(Story + "Audio", "*.wav").Length;
        Require(audio == 4, "Expected 4 story footstep clips, found " + audio + ".");
        for (int i = 1; i <= 4; i++)
            Require(File.Exists(Story + "Audio/story_step" + i + ".wav"), "Missing story footstep " + i + ".");
        Require(File.Exists(Choreo + "SourceScenes.bytes"), "The choreo scene bank is missing.");
        Require(File.Exists(Citizen + "ResponseRules.bytes"), "ResponseRules.bytes is missing.");
        foreach (string shader in new[] { "ministrider_shader.mat", "ministrider_shader.shadergraph", "MinistriderRealtimeLighting.hlsl" })
            Require(File.Exists("Assets/BundledAssets/GPhys/Models/hunter/" + shader), "Missing NPC body shader asset " + shader + ".");
        report.Add("7 faces, 6 animation libraries, " + textures + " textures, " + audio + " audio clips");
    }

    private static int AssignBundle()
    {
        int tagged = Assign(Story + "kleiner_lenses.mat") ? 1 : 0;
        foreach (string dir in new[] { Story + "Faces", Story + "Textures", Story + "Audio" })
            foreach (string file in Directory.GetFiles(dir))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                if (Assign(file)) tagged++;
            }
        foreach (string file in new[]
                 {
                     Story + "EliAnims.bytes", Story + "KleinerAnims.bytes", Story + "MossmanAnims.bytes",
                     Story + "BreenAnims.bytes", Story + "GManAnims.bytes", Story + "MagnussonAnims.bytes",
                     Choreo + "SourceScenes.bytes",
                     Citizen + "ResponseRules.bytes",
                     "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.mat",
                     "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.shadergraph",
                     "Assets/BundledAssets/GPhys/Models/hunter/MinistriderRealtimeLighting.hlsl",
                 })
            if (File.Exists(file) && Assign(file)) tagged++;
        return tagged;
    }

    private static bool Assign(string path)
    {
        path = path.Replace('\\', '/');
        var importer = AssetImporter.GetAtPath(path);
        if (importer == null || importer.assetBundleName == Bundle) return false;
        importer.SetAssetBundleNameAndVariant(Bundle, "");
        return true;
    }

    internal static List<string> StoryVoiceIds(byte[] data)
    {
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        using var r = new BinaryReader(new MemoryStream(data, false));
        if (r.ReadInt32() != 0x01425047) throw new InvalidDataException("Unknown scene bank version");
        for (string pack = r.ReadString(); pack.Length != 0; pack = r.ReadString())
        {
            int count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                r.ReadUInt32();
                int length = r.ReadInt32();
                r.BaseStream.Position += length;
            }
        }
        for (int i = r.ReadInt32(); i > 0; i--)
        {
            r.ReadString(); r.ReadString();
            for (int j = r.ReadInt32(); j > 0; j--) { r.ReadString(); r.ReadSingle(); r.ReadSingle(); }
        }
        for (int i = r.ReadInt32(); i > 0; i--)
        {
            string id = r.ReadString();
            bool story = false;
            for (int j = r.ReadInt32(); j > 0; j--)
            {
                string name = r.ReadString();
                r.ReadString();
                if (IsStoryKey(name)) story = true;
            }
            int sentence = r.ReadInt32();
            r.BaseStream.Position += sentence;
            if (story) ids.Add(id);
        }
        return new List<string>(ids);
    }

    private static bool IsStoryKey(string name)
    {
        name = name.ToLowerInvariant();
        int dot = name.IndexOf('.');
        if (dot < 0) return false;
        string pack = name.Substring(0, dot), local = name.Substring(dot + 1);
        if (pack == "eli_lab" || pack == "k_lab" || pack == "k_lab2" || pack == "breencast") return true;
        if (local.StartsWith("kl_", StringComparison.Ordinal) || local.StartsWith("mo_", StringComparison.Ordinal) ||
            local.StartsWith("mag_", StringComparison.Ordinal) || local.StartsWith("gman", StringComparison.Ordinal) ||
            local.StartsWith("eli", StringComparison.Ordinal) || local.StartsWith("kleiner", StringComparison.Ordinal) ||
            local.StartsWith("mossman", StringComparison.Ordinal) || local.StartsWith("breen", StringComparison.Ordinal) ||
            local.StartsWith("br_", StringComparison.Ordinal)) return true;
        if ((pack.StartsWith("ep_01", StringComparison.Ordinal) || pack.StartsWith("ep_02", StringComparison.Ordinal) || pack.StartsWith("episode", StringComparison.Ordinal)) &&
            (local.Contains("eli") || local.Contains("kleiner") || local.Contains("mossman") || local.Contains("breen") || local.Contains("gman") || local.Contains("magnusson"))) return true;
        if ((pack == "citadel" || pack == "trainride" || pack == "outland_ep02" || pack == "novaprospekt" ||
             pack == "canals" || pack == "outland_11" || pack == "outland_12" || pack == "outtro") &&
            (local.Contains("eli") || local.Contains("kleiner") || local.Contains("mossman") || local.Contains("breen") || local.Contains("gman") || local.Contains("magnusson"))) return true;
        return false;
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}
