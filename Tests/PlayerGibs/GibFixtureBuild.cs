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

using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class GibFixtureBuild
{
    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var fixture = new GameObject("Gib Fixture").AddComponent<GibFixture>();
        fixture.body = AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/Body" })
            .Select(g => AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(g))).First(m => m);
        fixture.lit = Shader.Find("Standard");
        fixture.particle = Shader.Find("Particles/Standard Unlit");
        fixture.decal = Shader.Find("Legacy Shaders/Transparent/Cutout/Diffuse");
        fixture.bloodShader = Shader.Find("Hidden/GibFixtureBlood");
        fixture.bloodTextures = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Blood" })
            .Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(t => t).OrderBy(t => t.name).ToArray();
        if (!fixture.bloodShader || fixture.bloodTextures.Length == 0)
        {
            Debug.LogError("Blood shader or splat textures missing.");
            EditorApplication.Exit(1);
            return;
        }
        EditorSceneManager.SaveScene(scene, "Assets/GibFixture.unity");
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.runInBackground = true;
        var report = BuildPipeline.BuildPlayer(new[] { "Assets/GibFixture.unity" }, "Player/GibFixture.exe",
            BuildTarget.StandaloneWindows64, BuildOptions.None);
        EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}
