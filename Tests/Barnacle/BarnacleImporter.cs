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
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using Object = UnityEngine.Object;

public static class BarnacleImporter
{
    const string Root = "Assets/BundledAssets/GPhys/";
    const string Model = Root + "Models/Barnacle/";
    const string Gib = Root + "Models/HL2Props/Gibs/";
    const string Clips = Root + "Animations/Barnacle/";
    const string Audio = Root + "Audio/Barnacle/";
    public const string Prefab = Root + "Prefabs/Barnacle_P.prefab";

    [Serializable] class Joint { public string name; public int parent, bone; public float[] pos, rot, bindPos, bindRot; }
    [Serializable] class Hitbox { public int bone; public float[] center, size; }
    [Serializable] class Sub { public string material; public int[] tris; }
    [Serializable] class Surface
    {
        public string name, @base, bump;
        public bool translucent, halflambert;
        public float phongboost, phongexponent;
        public float[] fresnel;
    }
    [Serializable] class Sequence { public string label; public bool loop; }
    [Serializable] class Data
    {
        public Joint[] bones, attachments;
        public Hitbox[] hitboxes;
        public float[] pos, nrm, uv, bwW;
        public int[] bwIdx;
        public Sub[] subs;
        public Surface[] materials;
        public Sequence[] sequences;
    }

    static Vector3 V(float[] p, int i = 0) => new Vector3(p[i], p[i+1], p[i+2]);
    static Quaternion Q(float[] q) => new Quaternion(q[0], q[1], q[2], q[3]).normalized;
    static Transform Child(string name, Transform parent)
    {
        var tr = new GameObject(name).transform;
        tr.SetParent(parent, false);
        return tr;
    }

    static Texture2D Texture(string path, bool normal)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (!importer) throw new FileNotFoundException(path);
        if (normal && importer.textureType != TextureImporterType.NormalMap)
        {
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material MakeMaterial(string dir, Surface s)
    {
        string path = dir + s.name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "Models/hunter/ministrider_shader.shadergraph");
        if (!shader || ShaderUtil.ShaderHasError(shader)) throw new Exception("Invalid NPC shader");
        if (!mat)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_Base_Texture", Texture(dir + s.@base + ".png", false));
        if (s.bump != null && File.Exists(dir + s.bump + ".png"))
            mat.SetTexture("_Normal_Map", Texture(dir + s.bump + ".png", true));
        mat.SetFloat("_Phong_Enable", 1);
        mat.SetFloat("_PhongBoost", s.phongboost);
        mat.SetFloat("_PhongExponent", s.phongexponent);
        mat.SetFloat("_HalfLambert", s.halflambert ? 1 : 0);
        if (s.fresnel != null) mat.SetVector("_PhongFresnelRanges", V(s.fresnel));
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void Rig(Data d, Transform root)
    {
        var model = Child("barnacle", root);
        var bones = new Transform[d.bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            var b = d.bones[i];
            var bone = bones[i] = Child(b.name, b.parent < 0 ? model : bones[b.parent]);
            bone.SetLocalPositionAndRotation(V(b.pos), Q(b.rot));
        }
        foreach (var a in d.attachments)
            Child(a.name, bones[a.bone]).SetLocalPositionAndRotation(V(a.pos), Q(a.rot));

        foreach (var h in d.hitboxes)
        {
            var bone = bones[h.bone];
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = bone.TransformPoint(V(h.center));
            Vector3 size = V(h.size);
            Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
            box.size = Abs(bone.right * size.x) + Abs(bone.up * size.y) + Abs(bone.forward * size.z);
        }
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Model + "Barnacle.asset");
        if (!mesh)
        {
            mesh = new Mesh { name = "Barnacle" };
            AssetDatabase.CreateAsset(mesh, Model + "Barnacle.asset");
        }
        mesh.Clear();
        var indices = Enumerable.Range(0, d.pos.Length / 3).ToArray();
        mesh.vertices = indices.Select(i => V(d.pos, i * 3)).ToArray();
        mesh.normals = indices.Select(i => V(d.nrm, i * 3)).ToArray();
        mesh.uv = indices.Select(i => new Vector2(d.uv[i*2], d.uv[i*2+1])).ToArray();
        mesh.bindposes = d.bones.Select(b => Matrix4x4.TRS(V(b.bindPos), Q(b.bindRot), Vector3.one).inverse).ToArray();
        mesh.boneWeights = indices.Select(i => new BoneWeight
        {
            boneIndex0 = d.bwIdx[i*4], boneIndex1 = d.bwIdx[i*4+1], boneIndex2 = d.bwIdx[i*4+2], boneIndex3 = d.bwIdx[i*4+3],
            weight0 = d.bwW[i*4], weight1 = d.bwW[i*4+1], weight2 = d.bwW[i*4+2], weight3 = d.bwW[i*4+3]
        }).ToArray();
        mesh.subMeshCount = d.subs.Length;
        for (int i = 0; i < d.subs.Length; i++) mesh.SetTriangles(d.subs[i].tris, i);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        var skin = model.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = mesh;
        skin.bones = bones;
        skin.rootBone = model;
        skin.updateWhenOffscreen = true;
        skin.sharedMaterials = d.subs.Select(sub => MakeMaterial(Model, d.materials.Single(s => s.name == sub.material))).ToArray();
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Model + "Barnacle.controller");
        if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(Model + "Barnacle.controller");
        var machine = controller.layers[0].stateMachine;
        foreach (var seq in d.sequences)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Clips + "barnacle_" + seq.label + ".anim");
            if (!clip || clip.empty || clip.isLooping != seq.loop) throw new Exception("Invalid clip " + seq.label);
            var state = machine.states.Select(x => x.state).FirstOrDefault(x => x.name == seq.label) ?? machine.AddState(seq.label);
            state.motion = clip;
            if (seq.label == "idle01") machine.defaultState = state;
        }
        model.gameObject.AddComponent<Animator>().runtimeAnimatorController = controller;
    }

    public static void Bake()
    {
        var data = JsonUtility.FromJson<Data>(File.ReadAllText("out/barnacle_unity.json"));
        if (data.bones.Length != 21 || data.attachments.Length != 6 || data.sequences.Length != 17 ||
            data.hitboxes.Length != 2 || Directory.GetFiles(Audio, "*.wav").Length != 19)
            throw new Exception("Incomplete barnacle source data");
        var root = new GameObject("Barnacle_P");
        try
        {
            Rig(data, root.transform);
            if (!PrefabUtility.SaveAsPrefabAsset(root, Prefab)) throw new Exception("Prefab save failed");
        }
        finally { Object.DestroyImmediate(root); }

        foreach (string name in new[] { "skull1", "rib", "scapula", "spine" })
        {
            MakeMaterial(Gib, new Surface { name = name, @base = name, bump = name + "_normal", phongboost = 1, phongexponent = 10 });
            string path = Gib + (name == "skull1" ? "hgibs" : "hgibs_" + name) + ".obj";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.globalScale = .019f;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<MeshFilter>().sharedMesh)
                throw new Exception("Invalid gib " + name);
        }

        AssetDatabase.SaveAssets();
        var files = new[] { Model, Gib, Audio, Clips }.SelectMany(dir => Directory.GetFiles(dir))
            .Where(f => !f.EndsWith(".meta")).Append(Prefab).Select(f => f.Replace('\\','/')).ToArray();
        foreach (var path in files)
        {
            var importer = AssetImporter.GetAtPath(path);
            if (!importer) throw new Exception("Failed to import " + path);
            if (importer.assetBundleName != "gphys") importer.SetAssetBundleNameAndVariant("gphys", "");
        }
        AssetDatabase.SaveAssets();
        File.WriteAllLines("barnacle-files.txt", files);
        Debug.Log("Baked " + files.Length + " barnacle assets");
    }
}
