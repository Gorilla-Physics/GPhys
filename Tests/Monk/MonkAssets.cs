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

public static class MonkAssets
{
    internal const string Monk = "Assets/BundledAssets/GPhys/NPCs/Monk/";
    internal const string Choreo = "Assets/BundledAssets/GPhys/Choreo/";
    internal const string Citizen = "Assets/BundledAssets/GPhys/NPCs/Citizen/";
    internal const string Props = Citizen + "Props/";
    private const string Bundle = "gphys";

    [MenuItem("GPhys/Author Monk Assets")]
    public static void Configure()
    {
        var report = new List<string>();
        Verify(report);
        int tagged = AssignBundle();
        string bank = Choreo + "SourceScenes.bytes";
        var voices = MonkVoiceIds(File.ReadAllBytes(bank));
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
        Debug.Log("Monk assets: " + string.Join("; ", report) + "; tagged " + tagged + " assets for " + Bundle +
            ", " + voices.Count + " monk voice lines.");
    }

    public static void Apply() => Configure();

    private static void Verify(List<string> report)
    {
        Require(File.Exists(Monk + "Faces/MonkFace.bytes"), "MonkFace.bytes is missing.");
        Require(File.Exists(Monk + "MonkAnims.bytes"), "MonkAnims.bytes is missing.");
        int textures = Directory.GetFiles(Monk + "Textures", "*.png").Length;
        Require(textures == 7, "Expected 7 monk textures, found " + textures + ".");
        foreach (string key in new[]
                 {
                     "monk_humans_male_mouth", "monk_monk_eyeball_l", "monk_monk_eyeball_r", "monk_monk_grigori_head",
                     "monk_monk_monk_sheet", "monk_monk_pupil_l", "monk_monk_pupil_r"
                 })
            Require(File.Exists(Monk + "Textures/" + key + ".png"), "Missing monk texture " + key + ".");
        int audio = Directory.GetFiles(Monk + "Audio", "*.wav").Length;
        Require(audio == 8, "Expected 8 monk audio clips, found " + audio + ".");
        foreach (string key in new[]
                 {
                     "monk_tile1", "monk_tile2", "monk_tile3", "monk_tile4", "monk_shotgun_fire",
                     "monk_shotgun_reload1", "monk_shotgun_reload2", "monk_shotgun_reload3"
                 })
            Require(File.Exists(Monk + "Audio/" + key + ".wav"), "Missing monk audio " + key + ".");
        Require(File.Exists(Props + "cit_prop_w_annabelle.bytes"), "Missing Annabelle prop.");
        Require(File.Exists(Props + "cit_prop_w_annabelle_gun.png"), "Missing Annabelle prop texture.");
        Require(File.Exists(Choreo + "SourceScenes.bytes"), "The choreo scene bank is missing.");
        Require(File.Exists(Citizen + "ResponseRules.bytes"), "ResponseRules.bytes is missing.");
        foreach (string shader in new[] { "ministrider_shader.mat", "ministrider_shader.shadergraph", "MinistriderRealtimeLighting.hlsl" })
            Require(File.Exists("Assets/BundledAssets/GPhys/Models/hunter/" + shader), "Missing NPC body shader asset " + shader + ".");
        report.Add("1 face, 1 animation library, " + textures + " textures, " + audio + " audio clips, 1 prop");
    }

    private static int AssignBundle()
    {
        int tagged = 0;
        foreach (string dir in new[] { Monk + "Faces", Monk + "Textures", Monk + "Audio" })
            foreach (string file in Directory.GetFiles(dir))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                if (Assign(file)) tagged++;
            }
        foreach (string file in new[]
                 {
                     Monk + "MonkAnims.bytes",
                     Props + "cit_prop_w_annabelle.bytes",
                     Props + "cit_prop_w_annabelle_gun.png",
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

    internal static List<string> MonkVoiceIds(byte[] data)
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
            bool monk = false;
            for (int j = r.ReadInt32(); j > 0; j--)
            {
                string name = r.ReadString();
                r.ReadString();
                string low = name.ToLowerInvariant();
                if (low.Contains("ravenholm.monk") || low.Contains("ravenholm.madlaugh") || low.Contains("ravenholm.engage")) monk = true;
            }
            int sentence = r.ReadInt32();
            r.BaseStream.Position += sentence;
            if (monk) ids.Add(id);
        }
        return new List<string>(ids);
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}
