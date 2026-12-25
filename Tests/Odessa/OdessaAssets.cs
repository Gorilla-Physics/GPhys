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

public static class OdessaAssets
{
    private const string Root = "Assets/BundledAssets/GPhys/NPCs/Odessa/";
    private const string Citizen = "Assets/BundledAssets/GPhys/NPCs/Citizen/";
    private const string Choreo = "Assets/BundledAssets/GPhys/Choreo/";
    private const string Bundle = "gphys";

    [MenuItem("GPhys/Author Odessa Assets")]
    public static void Configure()
    {
        Require(File.Exists(Root + "Faces/OdessaFace.bytes"), "OdessaFace.bytes is missing.");
        Require(File.Exists(Root + "OdessaAnims.bytes"), "OdessaAnims.bytes is missing.");
        Require(Directory.GetFiles(Root + "Textures", "*.png").Length == 8, "Expected 8 Odessa textures.");
        Require(File.Exists(Citizen + "Props/cit_prop_w_rocket_launcher.bytes"), "The RPG prop is missing.");
        Require(File.Exists(Choreo + "SourceScenes.bytes"), "The choreo scene bank is missing.");
        Require(File.Exists(Citizen + "ResponseRules.bytes"), "ResponseRules.bytes is missing.");
        int tagged = AssignBundle();
        string bank = Choreo + "SourceScenes.bytes";
        var voices = VoiceIds(File.ReadAllBytes(bank));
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
        Debug.Log("Odessa assets: tagged " + tagged + " assets for " + Bundle + ", " + voices.Count + " voice lines.");
    }

    public static void Apply() => Configure();

    private static int AssignBundle()
    {
        int tagged = 0;
        foreach (string dir in new[] { Root + "Faces", Root + "Textures" })
            foreach (string file in Directory.GetFiles(dir))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                if (Assign(file)) tagged++;
            }
        foreach (string file in new[]
                 {
                     Root + "OdessaAnims.bytes",
                     Citizen + "Props/cit_prop_w_rocket_launcher.bytes",
                     Citizen + "Props/cit_prop_w_rocket_launcher_w_rpg_sheet.png",
                     Choreo + "SourceScenes.bytes",
                     Citizen + "ResponseRules.bytes",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l.mat",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l.asset",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l_basetexture.asset",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l_iris.asset",
                     "Assets/BundledAssets/GPhys/Shaders/Eyes.shadergraph",
                     "Assets/BundledAssets/GPhys/Shaders/Eyes.hlsl",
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

    private static List<string> VoiceIds(byte[] data)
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
            r.ReadString();
            r.ReadString();
            for (int j = r.ReadInt32(); j > 0; j--) { r.ReadString(); r.ReadSingle(); r.ReadSingle(); }
        }
        for (int i = r.ReadInt32(); i > 0; i--)
        {
            string id = r.ReadString();
            bool odessa = false;
            for (int j = r.ReadInt32(); j > 0; j--)
            {
                string name = r.ReadString();
                r.ReadString();
                name = name.ToLowerInvariant();
                if (name.Contains("odessa")) odessa = true;
                if (name.StartsWith("npc_citizen.") || name.StartsWith("ep1_citizen.") || name.StartsWith("citizen.")) odessa = true;
            }
            int sentence = r.ReadInt32();
            r.BaseStream.Position += sentence;
            if (odessa) ids.Add(id);
        }
        return new List<string>(ids);
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}
