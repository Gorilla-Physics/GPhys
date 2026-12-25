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

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MonsterFixtureBuild
{
    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var fixture = new GameObject("Monster Fixture").AddComponent<MonsterFixture>();
        fixture.body = MakeBody();
        fixture.face = MakeFace();
        AssetDatabase.CreateAsset(fixture.body, "Assets/SyntheticBody.asset");
        AssetDatabase.CreateAsset(fixture.face, "Assets/SyntheticFace.asset");
        const string baked = "Assets/Baked/chainsaw_monster.asset";
        fixture.bakeReport = ChainsawMonsterBundle.BakeAsset(baked, fixture.body, "Assets/Models");
        Debug.Log("[MonsterFixture] Baked " + fixture.bakeReport);
        fixture.baked = AssetDatabase.LoadAllAssetsAtPath(baked);
        Debug.Log($"[MonsterFixture] Imported {ChainsawMonsterBundle.ImportSounds("Assets/Sounds", "")} sounds");
        fixture.clips = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Sounds" })
            .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).Where(c => c).ToArray();
        fixture.lit = Shader.Find("Standard");
        fixture.unlit = Shader.Find("Unlit/Color");
        var keep = new Material(fixture.lit) { renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest };
        keep.SetFloat("_Mode", 1f);
        keep.EnableKeyword("_ALPHATEST_ON");
        AssetDatabase.CreateAsset(keep, "Assets/KeepCutout.mat");
        var keepUnlit = new Material(fixture.unlit);
        AssetDatabase.CreateAsset(keepUnlit, "Assets/KeepUnlit.mat");
        fixture.variantKeepers = new[] { keep, keepUnlit };
        EditorSceneManager.SaveScene(scene, "Assets/MonsterFixture.unity");
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.runInBackground = true;
        var report = BuildPipeline.BuildPlayer(new[] { "Assets/MonsterFixture.unity" }, "Player/MonsterFixture.exe",
            BuildTarget.StandaloneWindows64, BuildOptions.None);
        EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }

    private static Mesh MakeBody()
    {
        var pose = new Matrix4x4[ChainsawMonsterBundle.GorillaBones.Length];
        for (int i = 0; i < pose.Length; i++) pose[i] = Matrix4x4.identity;
        pose[0] = Matrix4x4.Translate(new Vector3(0f, .22f, 0f));
        pose[1] = Matrix4x4.Translate(new Vector3(0f, -.175f, 0f));
        foreach (int side in new[] { -1, 1 })
        {
            int i = side < 0 ? 2 : 17;
            pose[i + 1] = Matrix4x4.Translate(new Vector3(-side * .13f, -.14f, .03f));
            pose[i + 2] = Matrix4x4.Translate(new Vector3(-side * .23f, .25f, .09f));
            pose[i + 3] = Matrix4x4.Translate(new Vector3(-side * .2714f, .6229f, .0336f));
        }

        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var source = cube.GetComponent<MeshFilter>().sharedMesh;
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var weights = new List<BoneWeight>();
        var triangles = new List<int>();
        AddBox(new Vector3(0f, -.15f, -.04f), new Vector3(.38f, .58f, .22f), 0);
        AddBox(new Vector3(0f, .225f, .01f), new Vector3(.27f, .25f, .19f), 1);
        AddBox(new Vector3(-.27f, -.39f, -.05f), new Vector3(.11f, .46f, .13f), 4);
        AddBox(new Vector3(.27f, -.39f, -.05f), new Vector3(.11f, .46f, .13f), 19);
        Object.DestroyImmediate(cube);
        var mesh = new Mesh { name = "Synthetic fixture body", bindposes = pose };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.boneWeights = weights.ToArray();
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        return mesh;

        void AddBox(Vector3 center, Vector3 size, int bone)
        {
            int start = vertices.Count;
            foreach (var p in source.vertices)
            {
                vertices.Add(Vector3.Scale(p, size) + center);
                weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
            }
            uv.AddRange(source.uv);
            foreach (int index in source.triangles) triangles.Add(start + index);
        }
    }

    private static Mesh MakeFace()
    {
        var face = new Mesh { name = "Synthetic fixture face" };
        face.vertices = new[]
        {
            new Vector3(-.11f, .14f, .106f), new Vector3(-.11f, .32f, .106f),
            new Vector3(.11f, .14f, .106f), new Vector3(.11f, .32f, .106f)
        };
        face.uv = new[] { Vector2.zero, Vector2.up, Vector2.right, Vector2.one };
        face.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        face.RecalculateNormals();
        return face;
    }
}
