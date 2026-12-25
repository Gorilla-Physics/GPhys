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

public static class CrowAssets
{
    internal const string Birds = "Assets/BundledAssets/GPhys/NPCs/";
    private const string Bundle = "gphys";
    private static readonly string[] Names = { "Crow", "Pigeon", "Seagull" };
    private static readonly string[] Suffixes =
    {
        "hop1", "hop2", "idle1", "idle2", "idle3", "idle4",
        "alert1", "alert2", "alert3", "pain1", "pain2",
        "die1", "die2", "flap2", "squawk2", "squawk3", "gib"
    };

    [MenuItem("GPhys/Author Crow Assets")]
    public static void Configure()
    {
        var report = new List<string>();
        Verify(report);
        int tagged = AssignBundle();
        AssetDatabase.SaveAssets();
        Debug.Log("Bird assets: " + string.Join("; ", report) + "; tagged " + tagged + " assets for " + Bundle + ".");
    }

    public static void Apply() => Configure();

    private static string TextureName(string bird)
    {
        if (bird == "Pigeon") return "pigeon_pigeon_sheet.png";
        if (bird == "Seagull") return "seagull_seagull.png";
        return "crow_crow01.png";
    }

    private static void Verify(List<string> report)
    {
        foreach (string bird in Names)
        {
            string root = Birds + bird + "/";
            string prefix = bird.ToLowerInvariant();
            Require(File.Exists(root + "Faces/" + bird + "Face.bytes"), bird + "Face.bytes is missing.");
            Require(File.Exists(root + bird + "Anims.bytes"), bird + "Anims.bytes is missing.");
            int textures = Directory.GetFiles(root + "Textures", "*.png").Length;
            Require(textures == 1, "Expected 1 " + prefix + " texture, found " + textures + ".");
            Require(File.Exists(root + "Textures/" + TextureName(bird)), "Missing " + prefix + " texture " + TextureName(bird) + ".");
            int audio = Directory.GetFiles(root + "Audio", "*.wav").Length;
            Require(audio == 17, "Expected 17 " + prefix + " audio clips, found " + audio + ".");
            foreach (string suffix in Suffixes)
                Require(File.Exists(root + "Audio/" + prefix + "_" + suffix + ".wav"),
                    "Missing " + prefix + " audio " + prefix + "_" + suffix + ".");
            report.Add(bird + ": 1 face, 1 animation library, " + textures + " texture, " + audio + " audio clips");
        }
        foreach (string shader in new[] { "ministrider_shader.mat", "ministrider_shader.shadergraph", "MinistriderRealtimeLighting.hlsl" })
            Require(File.Exists("Assets/BundledAssets/GPhys/Models/hunter/" + shader), "Missing NPC body shader asset " + shader + ".");
    }

    private static int AssignBundle()
    {
        int tagged = 0;
        foreach (string bird in Names)
        {
            string root = Birds + bird + "/";
            foreach (string dir in new[] { root + "Faces", root + "Textures", root + "Audio" })
                foreach (string file in Directory.GetFiles(dir))
                {
                    if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                    if (Assign(file)) tagged++;
                }
            if (Assign(root + bird + "Anims.bytes")) tagged++;
        }
        foreach (string file in new[]
                 {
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

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}
