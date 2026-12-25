using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Editor-only: turns bake_squashed.py's JSON into AntlionGrubRagdoll_P. Runs in the throwaway fixture project, never in GPhysUnity.
public static class AntlionGrubRagdollBake
{
    const string Root = "Assets/BundledAssets/GPhys/";
    public const string PrefabPath = Root + "Prefabs/Ragdolls/AntlionGrubRagdoll_P.prefab";
    const string MeshPath = Root + "Models/AntlionGrub/antlion_grub_squashed_mesh.asset";

    [Serializable] class Bone { public string name; public int parent; public float[] pos, rot; }
    [Serializable] class Solid { public int bone, parent; public float mass; public float[] limits, center, size; }
    [Serializable] class Model { public Bone[] bones; public Solid[] solids; public float[] pos, nrm, uv, weights; public int[] tris, owners; }

    static Vector3 V(float[] a, int i = 0) => new(a[i], a[i + 1], a[i + 2]);
    static SoftJointLimit Limit(float degrees) => new() { limit = degrees };

    public static void Bake()
    {
        try { Build("squashed.json"); EditorApplication.Exit(0); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void Build(string json)
    {
        var m = JsonUtility.FromJson<Model>(File.ReadAllText(json));
        var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "Models/HL2Props/AntlionGrub/Antlion_grub_squashed.mat");
        if (!material) throw new Exception("no squashed grub material");

        var root = new GameObject("AntlionGrubRagdoll_P");
        var bones = new Transform[m.bones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            var b = m.bones[i];
            bones[i] = new GameObject(b.name).transform;
            bones[i].SetParent(b.parent >= 0 ? bones[b.parent] : root.transform, false);
            bones[i].localPosition = V(b.pos);
            bones[i].localRotation = new Quaternion(b.rot[0], b.rot[1], b.rot[2], b.rot[3]);
        }

        int n = m.pos.Length / 3;
        var mesh = new Mesh { name = "antlion_grub_squashed_mesh" };
        mesh.vertices = Enumerable.Range(0, n).Select(i => V(m.pos, i * 3)).ToArray();
        mesh.normals = Enumerable.Range(0, n).Select(i => V(m.nrm, i * 3)).ToArray();
        mesh.uv = Enumerable.Range(0, n).Select(i => new Vector2(m.uv[i * 2], m.uv[i * 2 + 1])).ToArray();
        mesh.boneWeights = Enumerable.Range(0, n).Select(i => new BoneWeight
        {
            boneIndex0 = m.owners[i * 3], weight0 = m.weights[i * 3], boneIndex1 = m.owners[i * 3 + 1], weight1 = m.weights[i * 3 + 1],
            boneIndex2 = m.owners[i * 3 + 2], weight2 = m.weights[i * 3 + 2]
        }).ToArray();
        mesh.triangles = m.tris;
        mesh.bindposes = bones.Select(b => b.worldToLocalMatrix).ToArray();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        // keep the old asset when there is one, its GUID is what the shipped prefab points at
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (old) { EditorUtility.CopySerialized(mesh, old); mesh = old; }
        else AssetDatabase.CreateAsset(mesh, MeshPath);

        var skin = new GameObject("antlion_grub_squashed_mesh").AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(root.transform, false);
        skin.sharedMesh = mesh;
        skin.bones = bones;
        skin.rootBone = bones[0];
        skin.sharedMaterial = material;
        skin.updateWhenOffscreen = true;

        var bodies = new Rigidbody[m.solids.Length];
        for (int i = 0; i < bodies.Length; i++)
        {
            var s = m.solids[i];
            var bone = bones[s.bone].gameObject;
            bodies[i] = bone.AddComponent<Rigidbody>();
            bodies[i].mass = s.mass;
            var box = bone.AddComponent<BoxCollider>();
            box.center = V(s.center);
            box.size = V(s.size);
        }
        for (int i = 0; i < bodies.Length; i++)
        {
            var s = m.solids[i];
            if (s.parent < 0) continue;
            var joint = bodies[i].gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = bodies[s.parent];
            joint.anchor = Vector3.zero;
            // Source bone axes in Unity: x is forward, y is left, z is up. the limits are symmetric on every axis but the leg hinge (z)
            float x = s.limits[1], y = s.limits[3], z0 = s.limits[4], z1 = s.limits[5];
            joint.axis = Vector3.up;
            joint.swingAxis = Vector3.left;
            joint.lowTwistLimit = Limit(TwistSign > 0 ? z0 : -z1);
            joint.highTwistLimit = Limit(TwistSign > 0 ? z1 : -z0);
            joint.swing1Limit = Limit(y);
            joint.swing2Limit = Limit(Mathf.Max(x, 3f));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[grub bake] {n} verts, {bones.Length} bones, {bodies.Length} bodies -> {PrefabPath}");
    }

    // a mirrored axis flips a Source angle, and PhysX has its own idea of which way twist counts. ask it.
    static float twistSign;
    static float TwistSign => twistSign != 0 ? twistSign : twistSign = MeasureTwist();

    static float MeasureTwist()
    {
        var before = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        var anchor = new GameObject("anchor").AddComponent<Rigidbody>();
        anchor.isKinematic = true;
        var arm = new GameObject("arm").AddComponent<Rigidbody>();
        arm.useGravity = false;
        arm.inertiaTensor = Vector3.one;
        var joint = arm.gameObject.AddComponent<CharacterJoint>();
        joint.connectedBody = anchor;
        joint.axis = Vector3.up;
        joint.swingAxis = Vector3.left;
        joint.lowTwistLimit = Limit(-20);
        joint.highTwistLimit = Limit(90);
        joint.swing1Limit = joint.swing2Limit = Limit(3);
        float reached = 0;
        for (int i = 0; i < 200; i++)
        {
            arm.AddTorque(Vector3.up * 5f);
            Physics.Simulate(.02f);
            reached = Mathf.Max(reached, Mathf.DeltaAngle(0, arm.transform.eulerAngles.y));
        }
        UnityEngine.Object.DestroyImmediate(arm.gameObject);
        UnityEngine.Object.DestroyImmediate(anchor.gameObject);
        Physics.simulationMode = before;
        // Unity's positive yaw is Source's negative z
        float sign = reached > 55 ? -1 : 1;
        Debug.Log($"[grub bake] +yaw stops at {reached:F0} deg with limits -20..90, so Source z maps with sign {sign}");
        if (reached is < 10 or > 110 or > 35 and < 75) throw new Exception("couldn't tell which way the twist limit goes");
        return sign;
    }
}
