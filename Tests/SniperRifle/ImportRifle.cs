// Turns what model_rifle.py wrote into the meshes, material and SniperRifle_P prefab. Editor only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ImportRifle
{
    const string Root = "Assets/BundledAssets/GPhys/";
    const string Models = Root + "Models/SniperRifle", Materials = Root + "Materials/SniperRifle", Prefab = Root + "Prefabs/SniperRifle_P.prefab";

    [Serializable] class Piece { public string name; public float[] v; public int[] i; }
    [Serializable] class Points { public float[] muzzle, foregrip, reloadpoint, eject, breech, laser, eye; }
    [Serializable] class Rifle { public Piece[] parts; public Points points; }

    public static void BuildThenRun()
    {
        Build(Environment.GetEnvironmentVariable("GPHYS_RIFLE"));
        HLVRWeaponsLiveFixture.Run();
    }

    static void Build(string folder)
    {
        var rifle = JsonUtility.FromJson<Rifle>(File.ReadAllText(Path.Combine(folder, "rifle.json")));
        Directory.CreateDirectory(Models);
        Directory.CreateDirectory(Materials);
        foreach (string map in new[] { "color", "normal", "metal", "glow" })
            File.Copy(Path.Combine(folder, map + ".png"), $"{Materials}/sniper_{map}.png", true);
        AssetDatabase.Refresh();

        Texture2D Map(string map, bool colour, TextureImporterType type = TextureImporterType.Default)
        {
            string path = $"{Materials}/sniper_{map}.png";
            var import = (TextureImporter)AssetImporter.GetAtPath(path);
            import.textureType = type;
            import.sRGBTexture = colour;
            import.maxTextureSize = 1024;
            import.textureCompression = TextureImporterCompression.CompressedHQ;
            import.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        var metal = Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")), Materials + "/sniper_rifle.mat");
        metal.SetTexture("_BaseMap", Map("color", true));
        metal.SetTexture("_BumpMap", Map("normal", false, TextureImporterType.NormalMap));
        metal.SetTexture("_MetallicGlossMap", Map("metal", false));
        metal.SetTexture("_EmissionMap", Map("glow", true));
        metal.SetColor("_EmissionColor", Color.white);
        metal.SetFloat("_Smoothness", 1f);
        metal.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        foreach (string word in new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP", "_EMISSION" }) metal.EnableKeyword(word);
        var glass = Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")), Materials + "/sniper_lens.mat");
        glass.SetColor("_BaseColor", new Color(.012f, .03f, .045f));
        EditorUtility.SetDirty(metal);
        EditorUtility.SetDirty(glass);

        var root = new GameObject("SniperRifle_P");
        Transform Child(string name, Transform parent, float[] at = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            if (at != null) t.localPosition = new Vector3(at[0], at[1], at[2]);
            return t;
        }
        var model = Child("Model", root.transform);
        Child("HoldPoint", root.transform);
        var bones = new Dictionary<string, Transform> { ["Pump"] = Child("pump", model), ["Bolt"] = Child("bolt", model) };
        var p = rifle.points;
        Child("grip", model);
        Child("muzzle", model, p.muzzle);
        Child("foregrip", bones["Pump"], p.foregrip);
        Child("reloadpoint", model, p.reloadpoint);
        Child("eject", model, p.eject);
        Child("breech", model, p.breech);
        Child("laser", model, p.laser);
        Child("eye", model, p.eye);
        foreach (var part in rifle.parts)
        {
            int n = part.v.Length / 8;
            var mesh = new Mesh { name = "sniper_" + part.name };
            float V(int row, int column) => part.v[row * 8 + column];
            mesh.vertices = Enumerable.Range(0, n).Select(r => new Vector3(V(r, 0), V(r, 1), V(r, 2))).ToArray();
            mesh.normals = Enumerable.Range(0, n).Select(r => new Vector3(V(r, 3), V(r, 4), V(r, 5)).normalized).ToArray();
            mesh.uv = Enumerable.Range(0, n).Select(r => new Vector2(V(r, 6), V(r, 7))).ToArray();
            mesh.triangles = part.i;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh = Keep(mesh, $"{Models}/sniper_{part.name}.asset");
            var view = Child(part.name, bones.TryGetValue(part.name, out var bone) ? bone : model);
            view.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = view.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = part.name == "Lens" ? glass : metal;
            // loose cartridges and the crosshair wait until the gun wants them.
            renderer.enabled = part.name is not ("Round" or "Case" or "Reticle");
        }
        PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        UnityEngine.Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("sniper rifle prefab built");
    }

    // same asset, new contents, so nothing pointing at it breaks when it's built again.
    static T Keep<T>(T made, string path) where T : UnityEngine.Object
    {
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!old)
        {
            AssetDatabase.CreateAsset(made, path);
            return made;
        }
        string name = Path.GetFileNameWithoutExtension(path);
        EditorUtility.CopySerialized(made, old);
        old.name = name;
        EditorUtility.SetDirty(old);
        return old;
    }
}
