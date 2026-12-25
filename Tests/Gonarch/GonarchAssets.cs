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
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// puts the addon's Gonarch into Gonarch_P in place, so the prefab keeps its guid and the lair keeps its links.
public static class GonarchAssets
{
    private const string Root = "Assets/BundledAssets/GPhys/NPCs/Gonarch/";
    private const string Prefab = "Assets/BundledAssets/GPhys/Prefabs/Gonarch_P.prefab";
    private const string Hunter = "Assets/BundledAssets/GPhys/Models/hunter/";
    private const string Bundle = "gphys";
    private const float HU = .019f;
    private const float Wide = 120f * HU, Tall = 220f * HU, Step = 50f * HU;
    private static readonly string[] Gibs = { "ball_gib_01", "ball_gib_02", "ball_gib_03", "carapace_gib_01", "leg_gib_01", "leg_gib_02", "leg_gib_05", "bomb" };

    private sealed class Face
    {
        public string[] names;
        public int[] parents;
        public Vector3[] positions;
        public Quaternion[] rotations;
        public Matrix4x4[] binds;
        public readonly List<(string material, string texture, Mesh mesh)> meshes = new List<(string, string, Mesh)>();
    }

    [MenuItem("GPhys/Author Gonarch Assets")]
    public static void Apply()
    {
        AssetDatabase.Refresh();
        var face = Read(File.ReadAllBytes(Root + "Faces/GonarchFace.bytes"));
        Require(face.names.Length == 32 && face.meshes.Count == 1, "GonarchFace has the wrong shape.");
        Require(File.Exists(Root + "GonarchAnims.bytes"), "GonarchAnims.bytes is missing.");
        foreach (string gib in Gibs) Require(File.Exists(Root + "Gibs/Gonarch_" + gib + ".bytes"), gib + " is missing.");

        Directory.CreateDirectory(Root + "Model");
        AssetDatabase.Refresh();
        var materials = new Dictionary<string, Material>();
        foreach (var (_, texture, _) in face.meshes)
            if (!materials.ContainsKey(texture)) materials[texture] = MakeMaterial(texture);
        MakeMaterial("gonarch_gonarch_dmg1_d"); // what she looks like after her second phase starts

        var contents = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            Build(contents.transform, face, materials);
            PrefabUtility.SaveAsPrefabAsset(contents, Prefab, out bool saved);
            Require(saved, "Gonarch_P did not save.");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        AssetDatabase.SaveAssets();

        var tune = (AudioImporter)AssetImporter.GetAtPath(Root + "Audio/gonarch_music.ogg");
        var how = tune.defaultSampleSettings;
        how.loadType = AudioClipLoadType.CompressedInMemory;
        tune.defaultSampleSettings = how;
        tune.SaveAndReimport();

        int tagged = 0;
        foreach (string file in Directory.GetFiles(Root, "*", SearchOption.AllDirectories))
            if (!file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) && Tag(file)) tagged++;
        Tag(Prefab);
        AssetDatabase.SaveAssets();
        Check();
        Debug.Log("Gonarch assets: 32 bones, 1 mesh, tagged " + tagged + " assets for " + Bundle + ".");
    }

    private static void Build(Transform root, Face face, Dictionary<string, Material> materials)
    {
        // the burst that covers her entrance hangs off the old skeleton's parent, everything else under there goes.
        var burst = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Escape");
        Vector3 at = burst ? root.InverseTransformPoint(burst.position) : Vector3.zero;
        Quaternion facing = burst ? Quaternion.Inverse(root.rotation) * burst.rotation : Quaternion.identity;
        Vector3 scale = burst ? burst.lossyScale : Vector3.one;
        var source = burst ? PrefabUtility.GetCorrespondingObjectFromSource(burst.gameObject) : null;
        var changes = burst ? PrefabUtility.GetPropertyModifications(burst.gameObject) : null;
        for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
        foreach (var script in root.GetComponents<MonoBehaviour>()) Object.DestroyImmediate(script);
        if (source)
        {
            var kept = (GameObject)PrefabUtility.InstantiatePrefab(source, root);
            if (changes != null) PrefabUtility.SetPropertyModifications(kept, changes);
            kept.name = "Escape";
            kept.transform.localPosition = at;
            kept.transform.localRotation = facing;
            kept.transform.localScale = scale;
        }

        var model = new GameObject("model").transform;
        model.SetParent(root, false);
        var bones = new Transform[face.names.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i] = new GameObject(face.names[i]).transform;
            bones[i].SetParent(face.parents[i] >= 0 ? bones[face.parents[i]] : model, false);
            bones[i].localPosition = face.positions[i];
            bones[i].localRotation = face.rotations[i];
        }
        foreach (var (material, texture, mesh) in face.meshes)
        {
            string path = Root + "Model/" + mesh.name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var renderer = new GameObject(material).AddComponent<SkinnedMeshRenderer>();
            renderer.transform.SetParent(model, false);
            renderer.sharedMesh = mesh;
            renderer.bones = bones;
            renderer.rootBone = model;
            renderer.sharedMaterial = materials[texture];
            renderer.localBounds = new Bounds(Vector3.up * (Tall * .5f), Vector3.one * (Tall * 2.5f));
            renderer.quality = SkinQuality.Bone4;
        }

        var box = root.GetComponent<BoxCollider>();
        if (!box) box = root.gameObject.AddComponent<BoxCollider>();
        box.center = Vector3.up * ((Tall + Step) * .5f);
        box.size = new Vector3(Wide, Tall - Step, Wide);
        // she moves by her agent.
        if (root.GetComponent<Rigidbody>() is { } body && body) UnityEngine.Object.DestroyImmediate(body);
        var agent = root.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (!agent) agent = root.gameObject.AddComponent<UnityEngine.AI.NavMeshAgent>();
        agent.agentTypeID = 0;
        agent.radius = Wide * .5f;
        agent.height = Tall;
        agent.baseOffset = 0f;
        agent.enabled = false;
    }

    private static Material MakeMaterial(string texture)
    {
        string path = Root + "Model/" + Path.GetFileNameWithoutExtension(texture) + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        var template = AssetDatabase.LoadAssetAtPath<Material>(Hunter + "ministrider_shader.mat");
        Require(template, "The body material template is missing.");
        var map = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/" + Path.GetFileNameWithoutExtension(texture) + ".png");
        Require(map, "Texture " + texture + " is missing.");
        var material = existing ? existing : new Material(template.shader);
        foreach (string slot in new[] { "_Base_Texture", "_BaseMap" }) if (material.HasProperty(slot)) material.SetTexture(slot, map);
        foreach (string zero in new[] { "_Smoothness", "_WarpStrength", "_Metallic" }) material.SetFloat(zero, 0f);
        // $phongboost 3, $phongexponent 10
        material.SetFloat("_Phong_Enable", 1f);
        material.SetFloat("_PhongBoost", 3f);
        material.SetFloat("_PhongExponent", 10f);
        string name = Path.GetFileNameWithoutExtension(texture);
        name = Root + "Textures/" + name.Substring(0, name.Length - 1);
        material.SetTexture("_Normal_Map", Bump(name + "n.png"));
        material.SetTexture("_Phong_Mask", Mask(name + "mask.png"));
        if (!existing) AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Texture2D Mask(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        Require(importer != null, path + " is missing.");
        if (importer.sRGBTexture)
        {
            importer.sRGBTexture = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Texture2D Bump(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        Require(importer != null, path + " is missing.");
        if (importer.textureType != TextureImporterType.NormalMap)
        {
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void Check()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        var renderers = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        Require(renderers.Length == 1 && renderers.All(r => r.sharedMesh && r.sharedMaterial && r.bones.All(b => b)), "Gonarch_P lost its mesh.");
        Require(prefab.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Escape"), "Gonarch_P lost its entrance burst.");
        Require(!prefab.GetComponentInChildren<Animator>(true), "Gonarch_P still has the old animator.");
        foreach (string needed in AssetDatabase.GetDependencies(Prefab, true))
            Require(!needed.Contains("Models/Gonarch/source") && !needed.Contains("Models/Gonarch/textures"), "Gonarch_P still uses " + needed);
        Require(AssetDatabase.AssetPathToGUID(Prefab) == "e218fb0590663ac42a96e55af6b29ef2", "Gonarch_P changed guid.");
    }

    private static Face Read(byte[] data)
    {
        using var r = new BinaryReader(new MemoryStream(data));
        string Str() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
        Vector3 V3() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        Quaternion Q() => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        Require(Encoding.ASCII.GetString(r.ReadBytes(4)) == "GSMD" && r.ReadInt32() == 1, "GonarchFace isnt a face.");
        Str();
        r.ReadInt32();
        int count = r.ReadInt32();
        var face = new Face
        {
            names = new string[count], parents = new int[count], positions = new Vector3[count],
            rotations = new Quaternion[count], binds = new Matrix4x4[count]
        };
        for (int i = 0; i < count; i++)
        {
            face.names[i] = Str();
            face.parents[i] = r.ReadInt32();
            face.positions[i] = V3();
            face.rotations[i] = Q();
            var bind = Matrix4x4.identity;
            for (int c = 0; c < 4; c++) { var v = V3(); bind.SetColumn(c, new Vector4(v.x, v.y, v.z, c == 3 ? 1 : 0)); }
            face.binds[i] = bind;
            Require(r.ReadInt32() != 2, "Gonarch has no procedural bones, but one turned up.");
        }
        for (int n = r.ReadInt32(); n > 0; n--) { Str(); r.ReadInt32(); r.ReadBytes(48); }
        for (int n = r.ReadInt32(); n > 0; n--) r.ReadBytes(32);
        Require(r.ReadInt32() == 0, "Gonarch has no flex rules, but some turned up.");
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            string material = Str(), texture = Str();
            Require(r.ReadInt32() == 0, "Gonarch has no eyes, but one turned up.");
            int verts = r.ReadInt32();
            var points = new Vector3[verts];
            var normals = new Vector3[verts];
            var uvs = new Vector2[verts];
            var weights = new BoneWeight[verts];
            for (int v = 0; v < verts; v++)
            {
                points[v] = V3();
                normals[v] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()).normalized;
                uvs[v] = new Vector2(r.ReadSingle(), r.ReadSingle());
                int b0 = r.ReadByte(), b1 = r.ReadByte(), b2 = r.ReadByte();
                weights[v] = new BoneWeight
                {
                    boneIndex0 = b0, boneIndex1 = b1, boneIndex2 = b2,
                    weight0 = r.ReadByte() / 255f, weight1 = r.ReadByte() / 255f, weight2 = r.ReadByte() / 255f
                };
            }
            var triangles = new int[r.ReadInt32()];
            for (int k = 0; k < triangles.Length; k++) triangles[k] = r.ReadInt32();
            Require(r.ReadInt32() == 0, "Gonarch has no blend shapes, but some turned up.");
            var mesh = new Mesh { name = "Gonarch_" + Path.GetFileNameWithoutExtension(material) + "_" + face.meshes.Count };
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.boneWeights = weights;
            mesh.triangles = triangles;
            mesh.bindposes = face.binds;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            face.meshes.Add((material, texture, mesh));
        }
        return face;
    }

    private static bool Tag(string path)
    {
        var importer = AssetImporter.GetAtPath(path.Replace('\\', '/'));
        if (importer == null || importer.assetBundleName == Bundle) return false;
        importer.SetAssetBundleNameAndVariant(Bundle, "");
        return true;
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}
