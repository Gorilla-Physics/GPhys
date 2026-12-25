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

using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class DspRoomTestPlayer
{
    public static void Build()
    {
        var shader = Shader.Find("Legacy Shaders/Diffuse")
                     ?? Shader.Find("Standard")
                     ?? Shader.Find("Unlit/Color");

        if (shader == null)
            throw new System.Exception("No usable surface shader in this Unity install.");

        const string resources = "Assets/Resources";

        if (!AssetDatabase.IsValidFolder(resources))
            AssetDatabase.CreateFolder("Assets", "Resources");

        foreach (var name in GPhys.Tests.SourceDspRooms.DspRoomFixture.MaterialNames)
        {
            var mat = new Material(shader)
            {
                color = GPhys.Tests.SourceDspRooms.DspRoomFixture.ColourOf(name),
            };

            AssetDatabase.CreateAsset(mat, resources + "/mat_" + name + ".mat");
        }

        AssetDatabase.SaveAssets();

        var graphics = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");

        if (graphics != null)
        {
            var so = new SerializedObject(graphics);
            var always = so.FindProperty("m_AlwaysIncludedShaders");

            if (always != null)
            {
                always.InsertArrayElementAtIndex(always.arraySize);
                always.GetArrayElementAtIndex(always.arraySize - 1).objectReferenceValue = shader;
                so.ApplyModifiedProperties();
            }
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        const string scenePath = "Assets/DspRoomRegression.unity";
        EditorSceneManager.SaveScene(scene, scenePath);

        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
        PlayerSettings.runInBackground = true;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.defaultIsNativeResolution = false;
        PlayerSettings.resizableWindow = false;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;

        BuildReport report = BuildPipeline.BuildPlayer(new[] { scenePath }, "Player/DspRoomRegression.exe",
            BuildTarget.StandaloneWindows64, BuildOptions.Development);

        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
