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

// Editor-only: builds the HL2 turret/camera prefabs from turret_extract.py's JSON + PNGs + .anim clips.
// floor_turret, ceiling_turret, ground_turret, combine_camera. Nothing here ships, only the baked assets do.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

public static class TurretImporter
{
    public const string Root = "Assets/BundledAssets/GPhys/";
    public static readonly string[] Npcs = { "FloorTurret", "CeilingTurret", "GroundTurret", "CombineCamera" };

    [Serializable] public class Joint { public string name; public int parent, bone; public float[] pos, rot, bindPos, bindRot; }
    [Serializable] public class Hitbox { public int bone, group; public float[] center, size; }
    [Serializable] public class Sub { public string material; public int[] tris; }
    [Serializable] public class Surface
    {
        public string name, @base, mask, emission;
        public bool selfillum;
        public float[] envmaptint;
    }
    [Serializable] public class Sequence { public string label, act, clip; public bool loop, delta; }
    [Serializable] public class Data
    {
        public string name;
        public Joint[] bones, attachments;
        public Hitbox[] hitboxes;
        public float[] pos, nrm, uv, bwW, hullMin, hullMax;
        public int[] bwIdx;
        public Sub[] subs;
        public Surface[] materials;
        public Sequence[] sequences;
    }

    public static string Prefab(string npc) => Root + "Prefabs/" + npc + "_P.prefab";
    public static string ModelDir(string npc) => Root + "Models/" + npc + "/";
    public static string MaterialDir(string npc) => Root + "Materials/" + npc + "/";
    public static string AnimDir(string npc) => Root + "Animations/" + npc + "/";

    static Vector3 V(float[] p, int i = 0) => new Vector3(p[i], p[i + 1], p[i + 2]);
    static Quaternion Q(float[] q) => new Quaternion(q[0], q[1], q[2], q[3]).normalized;
    static Transform Child(string name, Transform parent)
    {
        var tr = new GameObject(name).transform;
        tr.SetParent(parent, false);
        return tr;
    }

    static Texture2D Texture(string path, bool linear)
    {
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (!importer) throw new FileNotFoundException(path);
        if (importer.sRGBTexture == linear)
        {
            importer.sRGBTexture = !linear;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material MakeMaterial(Surface s, string dir)
    {
        string path = dir + s.name + ".mat";
        var template = AssetDatabase.LoadAssetAtPath<Material>(Root + "Models/hunter/ministrider_shader.mat");
        if (!template || template.shader.name != "Shader Graphs/ministrider_shader" || ShaderUtil.ShaderHasError(template.shader))
            throw new Exception("Invalid NPC shader template");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(template);
            AssetDatabase.CreateAsset(mat, path);
        }
        else mat.CopyPropertiesFromMaterial(template);
        mat.name = s.name;
        mat.SetTexture("_Base_Texture", Texture(dir + s.@base + ".png", false));
        mat.SetTexture("_Normal_Map", null);
        mat.SetTexture("_Phong_Mask", null);
        mat.SetTexture("_PhongExponentTexture", null);
        mat.SetFloat("_Phong_Enable", 0);
        mat.SetFloat("_UseTextureForExponent", 0);
        mat.SetFloat("_HalfLambert", 0);
        var tint = s.envmaptint ?? new float[3];
        mat.SetColor("_EnvMap_Tint", new Color(tint[0], tint[1], tint[2], 1));
        bool masked = !string.IsNullOrEmpty(s.mask);
        mat.SetTexture("_CubemapMask", masked ? Texture(dir + s.mask + ".png", true) : null);
        mat.SetFloat("_UseCubemask", masked ? 1 : 0);
        bool glow = s.selfillum && !string.IsNullOrEmpty(s.emission);
        mat.SetTexture("_EmissionTexture", glow ? Texture(dir + s.emission + ".png", false) : null);
        mat.SetFloat("_EmissionStrength", glow ? 1 : 0);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static GameObject Build(string npc, Data d)
    {
        var root = new GameObject(npc + "_P");
        var model = Child(d.name, root.transform);
        var bones = new Transform[d.bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            var b = d.bones[i];
            bones[i] = Child(b.name, b.parent < 0 ? model : bones[b.parent]);
            bones[i].SetLocalPositionAndRotation(V(b.pos), Q(b.rot));
        }
        foreach (var a in d.attachments)
            Child(a.name, bones[a.bone]).SetLocalPositionAndRotation(V(a.pos), Q(a.rot));
        foreach (var h in d.hitboxes)
        {
            var box = Child("hitbox_" + d.bones[h.bone].name, bones[h.bone]).gameObject.AddComponent<BoxCollider>();
            box.center = V(h.center);
            box.size = Vector3.Max(V(h.size), Vector3.one * .01f);
        }

        string meshPath = ModelDir(npc) + d.name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (!mesh)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, meshPath);
        }
        mesh.Clear();
        mesh.name = d.name;
        var ix = Enumerable.Range(0, d.pos.Length / 3).ToArray();
        mesh.vertices = ix.Select(i => V(d.pos, i * 3)).ToArray();
        mesh.normals = ix.Select(i => V(d.nrm, i * 3)).ToArray();
        mesh.uv = ix.Select(i => new Vector2(d.uv[i * 2], d.uv[i * 2 + 1])).ToArray();
        mesh.bindposes = d.bones.Select(b => Matrix4x4.TRS(V(b.bindPos), Q(b.bindRot), Vector3.one).inverse).ToArray();
        mesh.boneWeights = ix.Select(i => new BoneWeight
        {
            boneIndex0 = d.bwIdx[i * 4], boneIndex1 = d.bwIdx[i * 4 + 1], boneIndex2 = d.bwIdx[i * 4 + 2], boneIndex3 = d.bwIdx[i * 4 + 3],
            weight0 = d.bwW[i * 4], weight1 = d.bwW[i * 4 + 1], weight2 = d.bwW[i * 4 + 2], weight3 = d.bwW[i * 4 + 3]
        }).ToArray();
        mesh.subMeshCount = d.subs.Length;
        for (int i = 0; i < d.subs.Length; i++) mesh.SetTriangles(d.subs[i].tris, i);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);

        var skin = Child(d.name + "_mesh", model).gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = mesh;
        skin.bones = bones;
        skin.rootBone = bones[0];
        skin.updateWhenOffscreen = true;
        skin.sharedMaterials = d.subs.Select(sub => MakeMaterial(d.materials.Single(s => s.name == sub.material), MaterialDir(npc))).ToArray();

        string ctrlPath = AnimDir(npc) + npc + ".controller";
        AssetDatabase.DeleteAsset(ctrlPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        var machine = controller.layers[0].stateMachine;
        int col = 0;
        foreach (var seq in d.sequences.Where(s => !string.IsNullOrEmpty(s.clip)))
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimDir(npc) + seq.clip + ".anim");
            if (!clip || clip.empty || clip.isLooping != seq.loop) throw new Exception("Invalid clip " + seq.clip);
            var state = machine.AddState(seq.label, new Vector3(300 + col % 4 * 220, col / 4 * 70, 0));
            state.motion = clip;
            state.tag = seq.act ?? "";
            state.writeDefaultValues = false;
            if (seq.label == "idle") machine.defaultState = state;
            col++;
        }
        var bindposes = mesh.bindposes;
        var verts = mesh.vertices;
        for (int bi = 0; bi < bones.Length; bi++)
        {
            var own = bones[bi].GetComponents<BoxCollider>().Concat(bones[bi].Cast<Transform>()
                .Where(c => c.name.StartsWith("hitbox_")).SelectMany(c => c.GetComponents<BoxCollider>())).ToArray();
            Vector3 pmin = Vector3.positiveInfinity, pmax = Vector3.negativeInfinity;
            int n = 0, inside = 0;
            for (int v = 0; v < verts.Length; v++)
            {
                int best = 0;
                for (int k = 1; k < 4; k++) if (d.bwW[v * 4 + k] > d.bwW[v * 4 + best]) best = k;
                if (d.bwIdx[v * 4 + best] != bi || d.bwW[v * 4 + best] < .5f) continue;
                var local = bindposes[bi].MultiplyPoint3x4(verts[v]);
                pmin = Vector3.Min(pmin, local); pmax = Vector3.Max(pmax, local);
                n++;
                var world = bones[bi].TransformPoint(local);
                if (own.Any(c => { var p = c.transform.InverseTransformPoint(world) - c.center; var e = c.size / 2 + Vector3.one * .01f;
                        return Mathf.Abs(p.x) <= e.x && Mathf.Abs(p.y) <= e.y && Mathf.Abs(p.z) <= e.z; })) inside++;
            }
            if (n < 4 || inside >= n * .9f) continue;
            var part = Child("part_" + d.bones[bi].name, bones[bi]).gameObject.AddComponent<BoxCollider>();
            part.center = (pmin + pmax) / 2;
            part.size = Vector3.Max(pmax - pmin, Vector3.one * .01f);
        }
        var parts = model.GetComponentsInChildren<BoxCollider>(true);
        var partsBody = model.gameObject.AddComponent<Rigidbody>();
        partsBody.isKinematic = true;
        partsBody.useGravity = false;
        partsBody.interpolation = RigidbodyInterpolation.None;

        var animator = model.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;

        var hull = root.AddComponent<BoxCollider>();
        Vector3 lo = V(d.hullMin), hi = V(d.hullMax);
        hull.center = (lo + hi) / 2;
        hull.size = new Vector3(Mathf.Abs(hi.x - lo.x), Mathf.Abs(hi.y - lo.y), Mathf.Abs(hi.z - lo.z));
        if (npc == "FloorTurret")
        {
            var idle = controller.animationClips.FirstOrDefault(c => c.name.EndsWith("_idle"));
            if (idle) idle.SampleAnimation(model.gameObject, 0f);
            Object.DestroyImmediate(hull);
            foreach (var part in parts)
            {
                var phys = Child("phys_" + part.transform.name, root.transform);
                phys.SetPositionAndRotation(part.transform.position, part.transform.rotation);
                var box = phys.gameObject.AddComponent<BoxCollider>();
                box.center = part.center;
                box.size = part.size;
            }
            var body = root.AddComponent<Rigidbody>();
            body.mass = 2;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
        else hull.isTrigger = true;
        var src = root.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 1;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.minDistance = 1.5f;
        src.maxDistance = 30;
        return root;
    }

    [Serializable] class GibData { public Surface[] materials; public string[] models; }
    public const string GibDir = Root + "Models/HL2Props/Gibs/";

    static IEnumerable<string> BakeGibs()
    {
        var data = JsonUtility.FromJson<GibData>(File.ReadAllText("out/gibs.json"));
        AssetDatabase.Refresh();
        var files = new List<string>();
        foreach (var s in data.materials)
        {
            var mat = MakeMaterial(s, GibDir);
            files.Add(AssetDatabase.GetAssetPath(mat));
            foreach (var tex in new[] { s.@base, s.mask, s.emission }.Where(t => !string.IsNullOrEmpty(t))) files.Add(GibDir + tex + ".png");
        }
        foreach (var name in data.models)
        {
            string path = GibDir + name + ".obj";
            AssetDatabase.ImportAsset(path);
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.globalScale = .019f;
            importer.isReadable = true;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!model || !model.GetComponentInChildren<MeshFilter>().sharedMesh) throw new Exception("Invalid gib " + name);
            files.Add(path);
            files.Add(GibDir + name + ".mtl");
        }
        return files;
    }

    public static List<string> Bake()
    {
        AssetDatabase.Refresh();
        var files = new List<string>();
        foreach (var npc in Npcs)
        {
            var data = JsonUtility.FromJson<Data>(File.ReadAllText("out/" + npc + ".json"));
            Directory.CreateDirectory(ModelDir(npc));
            Directory.CreateDirectory(MaterialDir(npc));
            foreach (var png in Directory.GetFiles("out/" + npc, "*.png"))
                File.Copy(png, MaterialDir(npc) + Path.GetFileName(png), true);
            AssetDatabase.Refresh();
            var root = Build(npc, data);
            try
            {
                if (!PrefabUtility.SaveAsPrefabAsset(root, Prefab(npc))) throw new Exception("Prefab save failed " + npc);
            }
            finally { Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
            files.AddRange(new[] { ModelDir(npc), MaterialDir(npc), AnimDir(npc) }.SelectMany(Directory.GetFiles)
                .Where(f => !f.EndsWith(".meta")).Append(Prefab(npc)));
        }
        files.AddRange(BakeGibs());
        foreach (var dir in new[] { Root + "Audio/FloorTurret/", Root + "Audio/CombineCamera/" })
            foreach (var wav in Directory.GetFiles(dir, "*.wav"))
            {
                AssetDatabase.ImportAsset(wav.Replace('\\', '/'));
                if (!AssetDatabase.LoadAssetAtPath<AudioClip>(wav.Replace('\\', '/'))) throw new Exception("Bad wav " + wav);
                files.Add(wav);
            }
        foreach (var path in files.Select(f => f.Replace('\\', '/')))
        {
            var importer = AssetImporter.GetAtPath(path);
            if (!importer) throw new Exception("Failed to import " + path);
            if (importer.assetBundleName != "gphys") importer.SetAssetBundleNameAndVariant("gphys", "");
        }
        AssetDatabase.SaveAssets();
        return files.Select(f => f.Replace('\\', '/')).ToList();
    }
}
