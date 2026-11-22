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

using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class DecalTestPlayer
{
    public static void Build()
    {
        const string spherePath = "Assets/UnreadableSphere.obj";
        var primitive = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
        using (var obj = new StreamWriter(spherePath))
        {
            obj.WriteLine("o Sphere");
            foreach (var v in mesh.vertices)
                obj.WriteLine(string.Format(CultureInfo.InvariantCulture, "v {0:R} {1:R} {2:R}", -v.x, v.y, v.z));
            int[] indices = mesh.triangles;
            for (int i = 0; i < indices.Length; i += 3)
                obj.WriteLine($"f {indices[i] + 1} {indices[i + 2] + 1} {indices[i + 1] + 1}");
        }
        Object.DestroyImmediate(primitive);
        AssetDatabase.ImportAsset(spherePath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (ModelImporter)AssetImporter.GetAtPath(spherePath);
        importer.isReadable = false;
        importer.SaveAndReimport();
        var importedSphere = AssetDatabase.LoadAssetAtPath<GameObject>(spherePath).GetComponentInChildren<MeshFilter>().sharedMesh;
        var surface = new Material(Shader.Find("Unlit/Color")) { color = Color.white };
        var decal = new Material(surface) { color = Color.red };
        AssetDatabase.CreateAsset(surface, "Assets/DecalTestSurface.mat");
        AssetDatabase.CreateAsset(decal, "Assets/DecalTestMark.mat");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var test = new GameObject("GPhys decal regression").AddComponent<DecalRegression>();
        test.importedSphere = importedSphere;
        test.surfaceMaterial = surface;
        test.decalMaterial = decal;
        var camera = new GameObject("Camera").AddComponent<Camera>();
        camera.transform.SetPositionAndRotation(new Vector3(8, 2f, 15), Quaternion.Euler(3, 180, 0));
        const string scenePath = "Assets/DecalRegression.unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
        BuildReport report = BuildPipeline.BuildPlayer(new[] { scenePath }, "Player/DecalRegression.exe",
            BuildTarget.StandaloneWindows64, BuildOptions.Development);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
