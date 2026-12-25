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

public static class ZombieAssets
{
    internal const string Zombie = "Assets/BundledAssets/GPhys/NPCs/Zombie/";
    internal const string Shader = "Assets/BundledAssets/GPhys/Models/hunter/";
    private const string Bundle = "gphys";

    internal static readonly string[] Keys =
    {
        "ZombieClassic", "ZombieClassicTorso", "ZombieClassicLegs", "ZombiePoison",
        "ZombieFast", "ZombieFastTorso", "ZombieFastGibTorso", "ZombieFastGibLegs",
        "Zombine", "ZombineTorso", "ZombineLegs",
    };

    [MenuItem("GPhys/Author HL2 Zombie Assets")]
    public static void Configure()
    {
        var report = new List<string>();
        Verify(report);
        int tagged = AssignBundle();
        AssetDatabase.SaveAssets();
        Debug.Log("HL2 zombie assets: " + string.Join("; ", report) + "; tagged " + tagged + " assets for " + Bundle + ".");
    }

    public static void Apply() => Configure();

    private static void Verify(List<string> report)
    {
        foreach (string key in Keys)
        {
            Require(File.Exists(Zombie + "Faces/" + key + "Face.bytes"), key + "Face.bytes is missing.");
            Require(File.Exists(Zombie + key + "Anims.bytes"), key + "Anims.bytes is missing.");
        }
        Require(File.Exists(Zombie + "ZombieSounds.bytes"), "ZombieSounds.bytes is missing.");
        int textures = Directory.GetFiles(Zombie + "Textures", "*.png").Length;
        Require(textures > 0, "No zombie textures were baked.");
        int audio = 0;
        foreach (string line in File.ReadAllLines(Zombie + "ZombieSounds.bytes"))
        {
            string[] f = line.Split('|');
            Require(f.Length == 9, "Bad ZombieSounds line: " + line);
            foreach (string wave in f[8].Split(','))
            {
                Require(File.Exists(Zombie + "Audio/" + wave), "Missing zombie audio " + wave + ".");
                audio++;
            }
        }
        foreach (string shader in new[] { "ministrider_shader.mat", "ministrider_shader.shadergraph", "MinistriderRealtimeLighting.hlsl" })
            Require(File.Exists(Shader + shader), "Missing NPC body shader asset " + shader + ".");
        report.Add(Keys.Length + " faces, " + Keys.Length + " animation libraries, " + textures + " textures, " + audio + " sound references");
    }

    private static int AssignBundle()
    {
        int tagged = 0;
        foreach (string file in Directory.GetFiles(Zombie, "*", SearchOption.AllDirectories))
        {
            if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
            if (Assign(file)) tagged++;
        }
        foreach (string shader in new[] { "ministrider_shader.mat", "ministrider_shader.shadergraph", "MinistriderRealtimeLighting.hlsl" })
            if (Assign(Shader + shader)) tagged++;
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

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}
