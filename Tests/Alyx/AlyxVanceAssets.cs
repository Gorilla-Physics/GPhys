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

public static class AlyxVanceAssets
{
    internal const string Alyx = "Assets/BundledAssets/GPhys/NPCs/AlyxVance/";
    internal const string Choreo = "Assets/BundledAssets/GPhys/Choreo/";
    internal const string Citizen = "Assets/BundledAssets/GPhys/NPCs/Citizen/";
    private const string Bundle = "gphys";

    [MenuItem("GPhys/Author Alyx Vance Assets")]
    public static void Configure()
    {
        var report = new List<string>();
        Verify(report);
        int tagged = AssignBundle();
        string bank = Choreo + "SourceScenes.bytes";
        var voices = AlyxVoiceIds(File.ReadAllBytes(bank));
        foreach (string id in voices)
        {
            string path = Choreo + "Voice/" + id + ".wav";
            if (!File.Exists(path)) continue;
            if (Assign(path)) tagged++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Alyx Vance assets: " + string.Join("; ", report) + "; tagged " + tagged + " assets for " + Bundle +
            ", " + voices.Count + " alyx voice lines.");
    }

    public static void Apply() => Configure();

    private static void Verify(List<string> report)
    {
        Require(File.Exists(Alyx + "Faces/AlyxFace.bytes"), "AlyxFace.bytes is missing.");
        Require(File.Exists(Alyx + "AlyxAnims.bytes"), "AlyxAnims.bytes is missing.");
        Require(File.Exists(Alyx + "alyx_prop_emptool.bytes"), "alyx_prop_emptool.bytes is missing.");
        Require(File.Exists(Alyx + "alyx_prop_emptool_anims.bytes"), "alyx_prop_emptool_anims.bytes is missing.");
        int textures = Directory.GetFiles(Alyx + "Textures", "*.png").Length;
        Require(textures == 10, "Expected 10 alyx textures, found " + textures + ".");
        foreach (string key in new[]
                 {
                     "alyx_alyx_alyx_faceandhair", "alyx_alyx_alyx_sheet", "alyx_alyx_eyeball_l", "alyx_alyx_eyeball_r",
                     "alyx_alyx_fmouth", "alyx_alyx_hairbits", "alyx_alyx_pupil_l", "alyx_alyx_pupil_r",
                     "alyx_prop_emptool_emptool_sheet", "alyx_prop_emptool_emptool_glow",
                 })
            Require(File.Exists(Alyx + "Textures/" + key + ".png"), "Missing alyx texture " + key + ".");
        int audio = Directory.GetFiles(Alyx + "Audio", "*.wav").Length;
        Require(audio == 36, "Expected 36 alyx audio clips, found " + audio + ".");
        foreach (string clip in new[] { "alyx_gun_fire5", "alyx_gun_fire6" })
            Require(File.Exists(Alyx + "Audio/" + clip + ".wav"), "Missing alyx gun sound " + clip + ".");
        Require(File.Exists(Citizen + "Props/cit_prop_w_alyx_gun.bytes"), "cit_prop_w_alyx_gun.bytes is missing.");
        Require(File.Exists(Citizen + "Props/cit_prop_w_alyx_gun_alexgun.png"), "cit_prop_w_alyx_gun_alexgun.png is missing.");
        Require(File.Exists(Choreo + "SourceScenes.bytes"), "The choreo scene bank is missing.");
        Require(File.Exists(Citizen + "ResponseRules.bytes"), "ResponseRules.bytes is missing.");
        foreach (string shader in new[] { "ministrider_shader.mat", "ministrider_shader.shadergraph", "MinistriderRealtimeLighting.hlsl" })
            Require(File.Exists("Assets/BundledAssets/GPhys/Models/hunter/" + shader), "Missing NPC body shader asset " + shader + ".");
        report.Add("1 face, 2 animation libraries, 1 EMP prop, 1 Alyx gun prop, " + textures + " textures, " + audio + " audio clips");
    }

    private static int AssignBundle()
    {
        int tagged = 0;
        foreach (string dir in new[] { Alyx + "Faces", Alyx + "Textures", Alyx + "Audio" })
            foreach (string file in Directory.GetFiles(dir))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                if (Assign(file)) tagged++;
            }
        foreach (string file in new[]
                 {
                     Alyx + "AlyxAnims.bytes",
                     Alyx + "alyx_prop_emptool.bytes",
                     Alyx + "alyx_prop_emptool_anims.bytes",
                     Choreo + "SourceScenes.bytes",
                     Citizen + "ResponseRules.bytes",
                     Citizen + "Props/cit_prop_w_alyx_gun.bytes",
                     Citizen + "Props/cit_prop_w_alyx_gun_alexgun.png",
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

    internal static List<string> AlyxVoiceIds(byte[] data)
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
            bool alyx = false;
            for (int j = r.ReadInt32(); j > 0; j--)
            {
                string name = r.ReadString();
                r.ReadString();
                if (name.StartsWith("npc_alyx.", StringComparison.OrdinalIgnoreCase)) alyx = true;
            }
            int sentence = r.ReadInt32();
            r.BaseStream.Position += sentence;
            if (alyx) ids.Add(id);
        }
        return new List<string>(ids);
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}
