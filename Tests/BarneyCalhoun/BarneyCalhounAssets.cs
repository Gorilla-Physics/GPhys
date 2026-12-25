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

public static class BarneyCalhounAssets
{
    internal const string Barney = "Assets/BundledAssets/GPhys/NPCs/BarneyCalhoun/";
    internal const string Choreo = "Assets/BundledAssets/GPhys/Choreo/";
    internal const string Citizen = "Assets/BundledAssets/GPhys/NPCs/Citizen/";
    private const string Bundle = "gphys";

    [MenuItem("GPhys/Author Barney Calhoun Assets")]
    public static void Configure()
    {
        var report = new List<string>();
        Verify(report);
        int tagged = AssignBundle();

        string bank = Choreo + "SourceScenes.bytes";
        var voices = BarneyVoiceIds(File.ReadAllBytes(bank));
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
        Debug.Log("Barney Calhoun assets: " + string.Join("; ", report) + "; tagged " + tagged + " assets for " + Bundle +
            ", " + voices.Count + " barney voice lines.");
    }

    public static void Apply() => Configure();

    private static void Verify(List<string> report)
    {
        Require(File.Exists(Barney + "Faces/BarneyFace.bytes"), "BarneyFace.bytes is missing.");
        Require(File.Exists(Barney + "BarneyAnims.bytes"), "BarneyAnims.bytes is missing.");
        int textures = Directory.GetFiles(Barney + "Textures", "*.png").Length;
        Require(textures == 7, "Expected 7 barney textures, found " + textures + ".");
        foreach (string key in new[] { "barneyface", "bmouth", "metrocop_sheet", "eyeball_l", "eyeball_r", "pupil_l", "pupil_r" })
            Require(File.Exists(Barney + "Textures/bar_police_" + key + ".png"), "Missing barney texture " + key + ".");
        int audio = Directory.GetFiles(Barney + "Audio", "*.wav").Length;
        Require(audio == 13, "Expected 13 barney audio clips, found " + audio + ".");
        foreach (string key in new[] { "barney_tile1", "barney_tile2", "barney_tile3", "barney_tile4",
                     "barney_gear1", "barney_gear2", "barney_gear3", "barney_gear4", "barney_gear5", "barney_gear6",
                     "barney_ohshit03", "barney_pain03", "barney_pain10" })
            Require(File.Exists(Barney + "Audio/" + key + ".wav"), "Missing barney audio " + key + ".");
        Require(File.Exists(Choreo + "SourceScenes.bytes"), "The choreo scene bank is missing.");
        Require(File.Exists(Citizen + "ResponseRules.bytes"), "ResponseRules.bytes is missing.");
        foreach (string shader in new[] { "ministrider_shader.mat", "ministrider_shader.shadergraph", "MinistriderRealtimeLighting.hlsl" })
            Require(File.Exists("Assets/BundledAssets/GPhys/Models/hunter/" + shader), "Missing NPC body shader asset " + shader + ".");
        report.Add("1 face, 1 animation library, " + textures + " textures, " + audio + " audio clips");
    }

    private static int AssignBundle()
    {
        int tagged = 0;
        foreach (string dir in new[] { Barney + "Faces", Barney + "Textures", Barney + "Audio" })
            foreach (string file in Directory.GetFiles(dir))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                if (Assign(file)) tagged++;
            }
        foreach (string file in new[]
                 {
                     Barney + "BarneyAnims.bytes",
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

    internal static List<string> BarneyVoiceIds(byte[] data)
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
            bool barney = false;
            for (int j = r.ReadInt32(); j > 0; j--)
            {
                string name = r.ReadString();
                r.ReadString();
                if (name.StartsWith("npc_barney.ba_", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("ep_01.ba_", StringComparison.OrdinalIgnoreCase)) barney = true;
            }
            int sentence = r.ReadInt32();
            r.BaseStream.Position += sentence;
            if (barney) ids.Add(id);
        }
        return ids.ToList();
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}
