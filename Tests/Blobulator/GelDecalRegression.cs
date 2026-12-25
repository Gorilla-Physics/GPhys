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
using System.IO;
using System.Linq;
using GPhys.Types;
using GPhys.Types.Blobulator;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal static class GelDecalRegression
{
    static readonly Vector3[] Quad =
    {
        new Vector3(-2, 0, -2), new Vector3(2, 0, -2),
        new Vector3(-2, 0, 2), new Vector3(2, 0, 2),
    };
    static readonly int[] Triangles = { 0, 2, 1, 2, 3, 1 };

    internal static void Run()
    {
        CheckSingleCoat();
        CheckMissedTriangle();
        CheckSteepMesh();
        CheckSplatAlpha();
    }

    static GameObject Surface(Vector3[] positions, int[] triangles)
    {
        var go = new GameObject("Gel decal regression", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
        var mesh = new Mesh { vertices = positions, triangles = triangles };
        mesh.RecalculateNormals();
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    static Color32[] PaintPixels(GameObject surface)
    {
        var map = surface.GetComponent<PaintMapReceiver>();
        map.SendMessage("LateUpdate");
        return map.PaintMap.GetPixels32();
    }

    static void CheckSingleCoat()
    {
        var go = Surface(Quad, Triangles);
        var tint = new Color32(0, 165, 255, 255);
        BlobulatorFixture.Require(PaintMapSystem.Paint(go.GetComponent<Collider>(), Vector3.zero, 1f, tint), "A quad rejected gel.");
        var pixels = PaintPixels(go);
        int max = pixels.Max(p => (int)p.a);
        BlobulatorFixture.Require(max > 80 && max <= 102, $"One impact applied multiple coats at a shared edge: alpha {max}.");
        var duplicate = Surface(Quad, Triangles.Concat(Triangles).ToArray());
        PaintMapSystem.Paint(duplicate.GetComponent<Collider>(), Vector3.zero, 1f, tint);
        BlobulatorFixture.Require(pixels.SequenceEqual(PaintPixels(duplicate)), "Duplicated mesh triangles changed gel alpha.");
        BlobulatorFixture.Report($"Gel coat: one impact peaks at {max}/255, identical with duplicated triangles.");
        DestroySurface(go);
        DestroySurface(duplicate);
    }

    static void CheckMissedTriangle()
    {
        var go = Surface(new[] { Vector3.zero, Vector3.forward * 4, Vector3.right * 4 }, new[] { 0, 1, 2 });
        bool painted = PaintMapSystem.Paint(go.GetComponent<Collider>(), new Vector3(3.5f, 0, 3.5f), .3f, new Color32(0, 165, 255, 255));
        BlobulatorFixture.Require(!painted && PaintPixels(go).All(p => p.a == 0), "A sphere missing the triangle was reported as painted.");
        BlobulatorFixture.Report("Gel misses: triangle bounding-box overlap does not swallow the fallback.");
        DestroySurface(go);
    }

    static void CheckSteepMesh()
    {
        Quaternion rotation = Quaternion.Euler(0, 0, 84);
        var positions = Quad.Select(p => rotation * p).ToArray();
        var go = Surface(positions, Triangles);
        var collider = go.GetComponent<Collider>();
        Vector3 face = rotation * Vector3.up;
        BlobulatorFixture.Require(PaintBlobRenderer.TrySurfaceContact(collider, face * .1f, .24f, out var point, out var normal),
            "The contact scan missed an 84-degree concave mesh wall.");
        BlobulatorFixture.Require(Vector3.Distance(point, Vector3.zero) < .12f && Vector3.Dot(normal, face) > .99f,
            "The contact scan returned another face or a distant point.");
        var tint = new Color32(255, 106, 0, 255);
        BlobulatorFixture.Require(PaintMapSystem.Paint(collider, point, 1f, tint), "The steep mesh rejected paint.");
        BlobulatorFixture.Require(PaintPixels(go).Count(p => p.a > 50) > 500, "Paint on the steep mesh has insufficient coverage.");

        var geometry = new DecalMeshData(positions, new[] { Triangles });
        var regular = new DecalProjection(Vector3.zero, Vector3.up, Vector2.one * 4, 4, 0);
        var gel = new DecalProjection(Vector3.zero, Vector3.up, Vector2.one * 4, 4, 0, minFacingCosine: .001f);
        var rejected = regular.Build(geometry, Matrix4x4.identity, Matrix4x4.identity, 0, 1, null);
        var projected = gel.Build(geometry, Matrix4x4.identity, Matrix4x4.identity, 0, 1, null);
        BlobulatorFixture.Require(rejected == null && projected != null, "Gel retained the bullet decal's 75-degree angle cutoff.");
        BlobulatorFixture.Require(projected.vertices.All(p => Math.Abs(Vector3.Dot(p, face) - DecalProjection.SurfaceOffset) < .00001f),
            "Projected gel depth offset collapsed at a steep angle.");
        Object.DestroyImmediate(projected);

        go.transform.SetPositionAndRotation(new Vector3(8, 3, 2), Quaternion.Euler(23, 37, 11));
        go.transform.localScale = new Vector3(.2f, 3f, 1.4f);
        Object.DestroyImmediate(go.GetComponent<PaintMapReceiver>());
        var map = go.AddComponent<PaintMapReceiver>();
        BlobulatorFixture.Require(map.Build(go.GetComponent<MeshFilter>(), positions, null, Triangles), "Scaled raw mesh paint map did not build.");
        var shell = map.Shell.GetComponent<MeshFilter>().sharedMesh.vertices;
        for (int i = 0; i < shell.Length; i++)
        {
            Vector3 delta = go.transform.TransformPoint(shell[i]) - go.transform.TransformPoint(positions[Triangles[i]]);
            BlobulatorFixture.Require(Math.Abs(delta.magnitude - .002f) < .00001f, "Non-uniform scale changed the shell's world-space offset.");
        }
        BlobulatorFixture.Report("Uneven mesh: concave contact and gel coverage at 84 degrees; scaled shells retain their surface offset.");
        DestroySurface(go);
    }

    static void CheckSplatAlpha()
    {
        var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point };
        var pixels = new Color32[16];
        for (int y = 0; y < 4; y++)
        for (int x = 0; x < 4; x++) pixels[y * 4 + x] = new Color32(84, 75, 63, (byte)(x < 2 ? 0 : 128));
        texture.SetPixels32(pixels);
        texture.Apply();
        var material = PaintMapSystem.GetSplatMaterial(texture);
        BlobulatorFixture.Require(material != null && material.shader.name == PaintMapSystem.ShaderName,
            "Projected gel used a blood decal or a generic material.");
        material.SetFloat("_FakeSmoothness", 0);
        material.SetFloat("_EnvMapScale", 0);
        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-1,-1,0), new Vector3(-1,1,0), new Vector3(1,1,0), new Vector3(1,-1,0) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 },
            uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
            colors = Enumerable.Repeat(new Color(0, .65f, 1, 1), 4).ToArray(),
        };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        var target = new RenderTexture(128, 128, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        target.Create();
        var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.Translate(new Vector3(0, 0, 2));
        var projection = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-1, 1, -1, 1, .1f, 10), true);
        using (var commands = new CommandBuffer())
        {
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, Color.red);
            commands.SetViewProjectionMatrices(view, projection);
            commands.SetGlobalVector("_WorldSpaceCameraPos", new Vector4(0, 0, -2, 1));
            commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, material.FindPass("UniversalForward"));
            Graphics.ExecuteCommandBuffer(commands);
        }
        var readback = AsyncGPUReadback.Request(target, 0, TextureFormat.RGBA32);
        readback.WaitForCompletion();
        BlobulatorFixture.Require(!readback.hasError, "Gel splat render readback failed.");
        var rendered = readback.GetData<Color32>().ToArray();
        Color32 transparent = rendered[64 * 128 + 24], half = rendered[64 * 128 + 104];
        BlobulatorFixture.Require(transparent.r > 250 && transparent.g < 3 && transparent.b < 3, "Transparent splat texels drew the RGB background.");
        BlobulatorFixture.Require(half.r > 140 && half.r < 170 && half.b > 0, $"The texture's half alpha was replaced or keyed out: {half}.");
        var image = new Texture2D(128, 128, TextureFormat.RGBA32, false);
        image.SetPixels32(rendered);
        File.WriteAllBytes(Path.Combine(BlobulatorFixture.Output, "gel-splat-alpha.png"), image.EncodeToPNG());
        BlobulatorFixture.Report($"Gel splat alpha: transparent pixels preserve background, half-alpha blend = {half}.");
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(mesh);
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(texture);
    }

    static void DestroySurface(GameObject surface)
    {
        Object.DestroyImmediate(surface.GetComponent<MeshFilter>().sharedMesh);
        Object.DestroyImmediate(surface);
    }
}
#endif
