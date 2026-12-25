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

#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using GPhys.Types;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[InitializeOnLoad]
public static class HEVFlashlightRenderSetup
{
    internal const string Result = "hev-flashlight-result.txt";
    private const string Pending = "HEVFlashlightRenderCheck";

    static HEVFlashlightRenderSetup()
    {
        if (SessionState.GetBool(Pending, false)) EditorApplication.update += Monitor;
    }

    public static void Run()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/TestPipeline.asset");
        if (pipeline == null)
            throw new InvalidOperationException("The isolated URP fixture needs its test pipeline.");
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("HEV flashlight render check").AddComponent<HEVFlashlightRenderCheck>();
        EditorSceneManager.SaveScene(scene, "Assets/HEVFlashlightRenderCheck.unity");
        SessionState.SetBool(Pending, true);
        EditorApplication.update -= Monitor;
        EditorApplication.update += Monitor;
        EditorApplication.EnterPlaymode();
    }

    private static void Monitor()
    {
        if (!EditorApplication.isPlaying || !File.Exists(Result)) return;
        SessionState.SetBool(Pending, false);
        EditorApplication.update -= Monitor;
        EditorApplication.Exit(File.ReadAllText(Result) == "PASS" ? 0 : 1);
    }
}

public sealed class HEVFlashlightRenderCheck : MonoBehaviour
{
    private void Start()
    {
        Application.logMessageReceived += ReportFailure;
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        string[] args = Environment.GetCommandLineArgs();
        var bundle = AssetBundle.LoadFromFile(args[Array.IndexOf(args, "-hevBundle") + 1]);
        Require(bundle != null, "Could not open the installed GPhys bundle.");
        var texture = bundle.LoadAsset<Texture2D>(HEVFlashlight.TexturePath);
        Require(texture != null && texture.name == "flashlight001", "The installed bundle did not contain flashlight001.");
        bundle.Unload(false);

        var camera = new GameObject("Test view").AddComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true;
        camera.orthographicSize = 2.5f;
        camera.aspect = 1f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = new Vector3(0f, 0f, 4f);
        wall.transform.localScale = new Vector3(6f, 6f, .1f);
        var backing = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(.18f, .23f, .29f) };
        wall.GetComponent<Renderer>().sharedMaterial = backing;
        var rear = Instantiate(wall, Vector3.forward * 8f, Quaternion.identity);
        var aim = new GameObject("Player camera pose").transform;
        var flashlight = new HEVFlashlight();
        const int size = 384;
        var output = new RenderTexture(size, size, 24);
        var frame = new Texture2D(size, size, TextureFormat.RGB24, false);
        var center = new Vector3(0f, 0f, 3.95f);
        var edge = center + new Vector3(1.42f, 1.42f, 0f);

        Physics.SyncTransforms();
        Render();
        var baseline = Sample(center);
        var bareEdge = Sample(edge);
        flashlight.Aim(aim, texture);
        var projector = aim.GetComponentInChildren<RealtimeDecalProjector>();
        Require(projector != null && projector.enabled && projector.Material.mainTexture == texture,
            "The flashlight did not start the realtime projector with the bundled texture.");
        Render();
        var hot = Sample(center);
        var texturedEdge = Sample(edge);
        File.WriteAllBytes("hev-flashlight-projection.png", frame.EncodeToPNG());
        Require(wall.GetComponentInChildren<RealtimeDecalMesh>() != null && rear.GetComponentInChildren<RealtimeDecalMesh>() == null &&
            FindObjectsByType<Light>(FindObjectsSortMode.None).Length == 0,
            "The flashlight must draw receiver geometry within depth on a scene with no lights.");
        Require(hot.r > baseline.r + .25f && Mathf.Abs(texturedEdge.r - bareEdge.r) < .04f,
            $"The beam did not brighten the wall while leaving its black border clear. Off={baseline}, center={hot}, edge={texturedEdge}.");

        yield return null;
        aim.rotation = Quaternion.Euler(0f, 28f, 0f);
        flashlight.Aim(aim, texture);
        Render();
        var turnedPoint = center + Vector3.right * 2.10f;
        var turned = Sample(turnedPoint);
        Require(turned.r > Sample(center).r + .12f, "The flashlight did not follow the camera rotation.");
        flashlight.Disable();
        Render();
        Require(Sample(turnedPoint).r < turned.r - .12f, "Disabling left the projection visible.");

        var replacement = new GameObject("Replacement player camera").transform;
        flashlight.Aim(replacement, texture);
        Require(projector.enabled && projector.transform.parent == replacement &&
            replacement.GetComponentsInChildren<RealtimeDecalProjector>().Length == 1,
            "Changing cameras did not reuse and reattach the projector.");
        replacement.rotation = Quaternion.Euler(0f, 180f, 0f);
        flashlight.Aim(replacement, texture);
        Require(!projector.enabled, "Aiming into empty space left a stale projection.");
        var material = projector.Material;
        flashlight.Dispose();
        yield return null;
        Require(projector == null && material == null, "Disposing the flashlight left its projector or material behind.");
        Debug.Log($"HEV_FLASHLIGHT_PASS texture={texture.name} off={baseline.r:F3} center={hot.r:F3} edge={texturedEdge.r:F3} turned={turned.r:F3}");
        File.WriteAllText(HEVFlashlightRenderSetup.Result, "PASS");

        void Render()
        {
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output });
            var previous = RenderTexture.active;
            RenderTexture.active = output;
            frame.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
            RenderTexture.active = previous;
        }

        Color Sample(Vector3 world)
        {
            Vector3 uv = camera.WorldToViewportPoint(world);
            return frame.GetPixel((int)(uv.x * size), (int)(uv.y * size));
        }
    }

    private static void Require(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }

    private void ReportFailure(string message, string stack, LogType type)
    {
        if (type is LogType.Exception or LogType.Assert)
            File.WriteAllText(HEVFlashlightRenderSetup.Result, "FAIL " + message + "\n" + stack);
    }

    private void OnDestroy() => Application.logMessageReceived -= ReportFailure;
}
#endif
