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
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CitizenAssets
{
    internal const string Citizen = "Assets/BundledAssets/GPhys/NPCs/Citizen/";
    internal const string Choreo = "Assets/BundledAssets/GPhys/Choreo/";
    internal const string Icons = "Assets/BundledAssets/GPhys/Icons/";
    private const string Bundle = "gphys";

    private static readonly string[] IconNames = { "Citizen", "Rebel", "Medic", "Refugee" };

    [MenuItem("GPhys/Author Citizen Assets")]
    public static void Configure()
    {
        var report = new List<string>();
        Verify(report);
        int tagged = AssignBundle();

        string bank = Choreo + "SourceScenes.bytes";
        var voices = CitizenVoiceIds(File.ReadAllBytes(bank));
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
        Debug.Log("Citizen assets: " + string.Join("; ", report) + "; tagged " + tagged + " assets for " + Bundle +
            ", " + voices.Count + " citizen voice lines.");
    }

    public static void Apply() => Configure();

    private static void Verify(List<string> report)
    {
        string faces = Citizen + "Faces";
        var faceFiles = Directory.GetFiles(faces, "*.bytes");
        Require(faceFiles.Length == 75, "Expected 75 baked citizen faces, found " + faceFiles.Length + ".");
        var keys = new HashSet<string>(File.ReadAllLines(Citizen + "CitizenFaces.txt")
            .Select(line => line.Trim()).Where(line => line.Length > 0));
        Require(keys.Count == 75, "CitizenFaces.txt lists " + keys.Count + " faces, expected 75.");
        foreach (string file in faceFiles)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            Require(name.StartsWith("cit_", StringComparison.Ordinal), "Unexpected face file " + name + ".");
            string key = name.Substring(4).Replace('_', '/');
            string raw = name.Substring(4);
            int split = raw.IndexOf('_');
            key = raw.Substring(0, split) + "/" + raw.Substring(split + 1);
            Require(keys.Contains(key), "Face file " + name + " has no entry in CitizenFaces.txt (" + key + ").");
        }
        Require(File.Exists(Citizen + "CitizenAnims_male.bytes") && File.Exists(Citizen + "CitizenAnims_female.bytes"),
            "Both citizen animation libraries are required.");
        Require(File.Exists(Citizen + "ResponseRules.bytes"), "ResponseRules.bytes is missing.");
        foreach (string key in new[] { "w_smg1", "w_irifle", "w_pistol", "w_rocket_launcher" })
            Require(File.Exists(Citizen + "Props/cit_prop_" + key + ".bytes"), "Missing citizen prop " + key);
        int textures = Directory.GetFiles(Citizen + "Textures", "*.png").Length;
        Require(textures >= 81, "Expected at least 81 citizen textures, found " + textures + ".");
        foreach (string icon in IconNames)
        {
            string path = Icons + "CitizenIcon_" + icon + ".png";
            Require(File.Exists(path), "Missing spawn icon " + path + ".");
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Require(texture != null, "Spawn icon " + path + " did not import.");
        }
        Require(File.Exists(Choreo + "SourceScenes.bytes"), "The choreo scene bank is missing.");
        Require(File.Exists("Assets/BundledAssets/GPhys/Shaders/Eyes.shadergraph"), "The eye shader is missing.");
        foreach (string eye in new[] { "Citizen/dark_eyeball_l.mat", "Citizen/dark_eyeball_l_basetexture.asset", "Citizen/dark_eyeball_l_iris.asset" })
            Require(File.Exists(Choreo + eye), "The eye material asset " + eye + " is missing.");
        foreach (string shader in new[] { "ministrider_shader.mat", "ministrider_shader.shadergraph", "MinistriderRealtimeLighting.hlsl" })
            Require(File.Exists("Assets/BundledAssets/GPhys/Models/hunter/" + shader), "Missing NPC body shader asset " + shader + ".");
        report.Add("75 faces, 2 animation libraries, " + textures + " textures, 4 icons");
    }

    private static int AssignBundle()
    {
        int tagged = 0;
        foreach (string dir in new[] { Citizen + "Faces", Citizen + "Textures", Citizen + "Props" })
            foreach (string file in Directory.GetFiles(dir))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                if (Assign(file)) tagged++;
            }
        foreach (string file in new[]
                 {
                     Citizen + "CitizenAnims_male.bytes", Citizen + "CitizenAnims_female.bytes",
                     Citizen + "ResponseRules.bytes", Citizen + "CitizenFaces.txt",
                     Choreo + "SourceScenes.bytes",
                     Choreo + "Citizen/dark_eyeball_l.mat", Choreo + "Citizen/dark_eyeball_l_basetexture.asset",
                     Choreo + "Citizen/dark_eyeball_l_iris.asset",
                     "Assets/BundledAssets/GPhys/Shaders/Eyes.shadergraph",
                     "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.mat",
                     "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.shadergraph",
                     "Assets/BundledAssets/GPhys/Models/hunter/MinistriderRealtimeLighting.hlsl"
                 })
            if (File.Exists(file) && Assign(file)) tagged++;
        foreach (string icon in IconNames)
            if (Assign(Icons + "CitizenIcon_" + icon + ".png")) tagged++;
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

    internal static List<string> CitizenVoiceIds(byte[] data)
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
            bool citizen = false;
            for (int j = r.ReadInt32(); j > 0; j--)
            {
                string name = r.ReadString();
                r.ReadString();
                int dot = name.IndexOf('.');
                string prefix = dot > 0 ? name.Substring(0, dot) : name;
                if (string.Equals(prefix, "npc_citizen", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(prefix, "ep1_citizen", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(prefix, "citizen", StringComparison.OrdinalIgnoreCase))
                    citizen = true;
            }
            int sentence = r.ReadInt32();
            r.BaseStream.Position += sentence;
            if (citizen) ids.Add(id);
        }
        return ids.ToList();
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}
