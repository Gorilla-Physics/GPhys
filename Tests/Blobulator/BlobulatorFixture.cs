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
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using GPhys.Types.Blobulator;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using Unity.XR.MockHMD;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

/// <summary>
/// Batch mode regression for the Portal 2 blobulator port and the GPhys/PaintBlob shader:
/// builds the gphys-paintblob bundle, checks the generated surfaces (radius, closed surface, outward winding,
/// tiles, portal exclusion, fast spheres, unit conversion), checks per-eye screen sampling with single pass
/// instanced stereo, then enters play mode where <see cref="BlobulatorVideoDriver"/> renders the video frames.
/// </summary>
public static class BlobulatorFixture
{
    private const string RendererPath = "Assets/BundledAssets/GPhys/Renderer/URP-HighFidelity.asset";
    public const string Output = "BlobulatorOutput";
    private const string Pending = "GPhysBlobulatorFixture.Run";
    private const string BundleName = "gphys-paintblob";

    public static void RunPortalChecks() => Check(() =>
    {
        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "report.txt"), "");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        GelPortalRegression.Run();
    }, exitOnPass: true, writePass: true);

    public static void Run() => Check(() =>
    {
        ConfigureRenderer();
        ConfigureXrBundle();
        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "report.txt"), "");
        BuildBundle();
        VerifyBundle();
        GeometryRegression();
        GelDecalRegression.Run();
        GelPortalRegression.Run();
        VerifyStereo();
        if (Argument("-blobChecksOnly", "0") == "1")
        {
            File.WriteAllText(Argument("-blobResult"), "PASS");
            EditorApplication.Exit(0);
            return;
        }
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }, exitOnPass: false, writePass: false);

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            if (Argument("-ep3Only", "0") == "1")
            {
                StartEp3();
                return;
            }
            var driver = new GameObject("Blobulator video driver").AddComponent<BlobulatorVideoDriver>();
            driver.OutputFolder = Path.GetFullPath(Path.Combine(Output, "frames"));
            driver.Frames = int.Parse(Argument("-blobFrames", "180"));
            driver.Finished = error =>
            {
                if (error != null)
                {
                    Fail(error);
                    return;
                }
                Report(driver.Summary);
                StartEp3();
            };
        };
    }

    // The Episode 3 blob video, in the same play session as the paint video.
    private static void StartEp3()
    {
        var ep3 = new GameObject("Ep3 blob video driver").AddComponent<Ep3BlobVideoDriver>();
        ep3.OutputFolder = Path.GetFullPath(Path.Combine(Output, "frames_ep3"));
        ep3.Frames = int.Parse(Argument("-ep3Frames", "440"));
        ep3.Finished = ep3Error =>
        {
            if (ep3Error != null)
            {
                Fail(ep3Error);
                return;
            }
            Report(ep3.Summary);
            File.WriteAllText(Argument("-blobResult"), "PASS");
            EditorApplication.Exit(0);
        };
    }

    private static void Fail(Exception error)
    {
        Debug.LogException(error);
        File.WriteAllText(Argument("-blobResult"), error.ToString());
        EditorApplication.Exit(1);
    }

    // ---------------------------------------------------------------- bundle

    private static void BuildBundle()
    {
        GraphicsSettings.GetRenderPipelineSettings<URPShaderStrippingSetting>().stripUnusedVariants = true;
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(PaintBlobMaterial.ShaderAssetPath);
        Require(shader != null, "Missing " + PaintBlobMaterial.ShaderAssetPath);
        Require(!ShaderUtil.ShaderHasError(shader), Messages(shader));
        var ep3Shader = AssetDatabase.LoadAssetAtPath<Shader>(Ep3BlobMaterial.ShaderAssetPath);
        Require(ep3Shader != null, "Missing " + Ep3BlobMaterial.ShaderAssetPath);
        Require(!ShaderUtil.ShaderHasError(ep3Shader), Messages(ep3Shader));
        var armShader = AssetDatabase.LoadAssetAtPath<Shader>(Ep3BlobMaterial.ArmShaderAssetPath);
        Require(armShader != null, "Missing " + Ep3BlobMaterial.ArmShaderAssetPath);
        Require(!ShaderUtil.ShaderHasError(armShader), Messages(armShader));

        const string variantsPath = "Assets/PaintBlobVariants.shadervariants";
        var variants = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(variantsPath);
        if (!variants)
        {
            variants = new ShaderVariantCollection();
            AssetDatabase.CreateAsset(variants, variantsPath);
        }
        variants.Clear();
        // Every combination of the material features (multi_compile keywords are always kept).
        string[] features = { "_INTERIOR_LAYER", "_OPACITY_TEXTURE", "_PAINTBLOB_ENVMAP" };
        for (int mask = 0; mask < 8; ++mask)
        {
            var keywords = features.Where((_, i) => (mask & (1 << i)) != 0).ToArray();
            variants.Add(new ShaderVariantCollection.ShaderVariant(shader, PassType.ScriptableRenderPipeline, keywords));
        }
        // Ep3 blob: skin (interior + opacity texture) and brain (outer layer + self-illum), plus the other combinations.
        string[] ep3Features = { "_INTERIOR_LAYER", "_OPACITY_TEXTURE", "_SELF_ILLUM_FRESNEL" };
        for (int mask = 0; mask < 8; ++mask)
        {
            var keywords = ep3Features.Where((_, i) => (mask & (1 << i)) != 0).ToArray();
            variants.Add(new ShaderVariantCollection.ShaderVariant(ep3Shader, PassType.ScriptableRenderPipeline, keywords));
        }
        variants.Add(new ShaderVariantCollection.ShaderVariant(armShader, PassType.ScriptableRenderPipeline));
        EditorUtility.SetDirty(variants);
        AssetDatabase.SaveAssets();

        var build = Stopwatch.StartNew();
        var manifest = BuildPipeline.BuildAssetBundles(Output, new[]
        {
            new AssetBundleBuild { assetBundleName = BundleName, assetNames = new[] { PaintBlobMaterial.ShaderAssetPath, Ep3BlobMaterial.ShaderAssetPath, Ep3BlobMaterial.ArmShaderAssetPath, PaintMapSystem.ShaderAssetPath, variantsPath } }
        }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle, BuildTarget.StandaloneWindows64);
        Require(manifest, "Unity did not produce the paint blob shader bundle.");
        Report($"Built {BundleName} ({new FileInfo(Path.Combine(Output, BundleName)).Length / 1024} KiB) in {build.Elapsed.TotalSeconds:F1}s");
    }

    private static void VerifyBundle()
    {
        var bundle = AssetBundle.LoadFromFile(Path.Combine(Output, BundleName));
        Require(bundle != null, "The paint blob bundle does not load.");
        try
        {
            var shader = bundle.LoadAsset<Shader>(PaintBlobMaterial.ShaderAssetPath);
            Require(PaintBlobMaterial.IsPaintBlobShader(shader), "The bundle does not contain a supported GPhys/PaintBlob shader.");
            Require(shader.passCount >= 3, $"Expected forward, depth and depth normals passes, got {shader.passCount}.");
            Report($"Bundle shader {shader.name} supported with {shader.passCount} passes");
            var ep3 = bundle.LoadAsset<Shader>(Ep3BlobMaterial.ShaderAssetPath);
            Require(Ep3BlobMaterial.IsEp3BlobShader(ep3), "The bundle does not contain a supported GPhys/Ep3Blob shader.");
            Require(ep3.passCount >= 3, $"Expected forward, depth and depth normals passes in GPhys/Ep3Blob, got {ep3.passCount}.");
            Report($"Bundle shader {ep3.name} supported with {ep3.passCount} passes");
            var arm = bundle.LoadAsset<Shader>(Ep3BlobMaterial.ArmShaderAssetPath);
            Require(Ep3BlobMaterial.IsEp3BlobArmShader(arm), "The bundle does not contain a supported GPhys/Ep3BlobArm shader.");
            Report($"Bundle shader {arm.name} supported with {arm.passCount} passes");
            var paintMap = bundle.LoadAsset<Shader>(PaintMapSystem.ShaderAssetPath);
            Require(PaintMapSystem.IsPaintMapShader(paintMap), "The bundle does not contain a supported GPhys/PaintMapDecal shader.");
            Report($"Bundle shader {paintMap.name} supported with {paintMap.passCount} passes");
        }
        finally
        {
            bundle.Unload(true);
        }
    }

    // ---------------------------------------------------------------- geometry

    private struct Surface
    {
        public Vector3[] Positions;
        public Vector3[] Normals;
        public int[] Indices;
        public int VertexCount => Positions.Length;
        public int TriangleCount => Indices.Length / 3;
    }

    private static Surface Build(ImpParticle[] particles, bool blobulator = true, BlobPortalMatrix[] portals = null, int portalCount = 0)
    {
        var context = new BlobRenderContext();
        BlobRender.RenderBlob(context, blobulator, BlobRenderInfo.Default, new Vector3(0, -500, 0), portals, portalCount, particles, particles.Length);
        var output = context.Output;
        return new Surface
        {
            Positions = output.Positions.Take(output.VertexCount).ToArray(),
            Normals = output.Normals.Take(output.VertexCount).ToArray(),
            Indices = output.Indices.Take(output.IndexCount).ToArray(),
        };
    }

    // Welds coincident vertices (section and tile borders duplicate them, like the source) and counts open edges,
    // inconsistently wound edges and connected components.
    private static (int open, int flipped, int components, int degenerate) Topology(Surface s, float weld = 1e-3f)
    {
        int[] ids = WeldVertices(s.Positions, s.VertexCount, weld, out int uniqueCount);
        var directed = new Dictionary<(int, int), int>();
        var parent = Enumerable.Range(0, uniqueCount).ToArray();
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        int degenerate = 0;
        for (int t = 0; t < s.TriangleCount; ++t)
        {
            int a = ids[s.Indices[t * 3]], b = ids[s.Indices[t * 3 + 1]], c = ids[s.Indices[t * 3 + 2]];
            if (a == b || b == c || a == c) { degenerate++; continue; }
            foreach (var e in new[] { (a, b), (b, c), (c, a) })
            {
                directed.TryGetValue(e, out int n);
                directed[e] = n + 1;
                parent[Find(e.Item1)] = Find(e.Item2);
            }
        }
        int open = 0, flipped = 0;
        foreach (var kv in directed)
        {
            if (kv.Value > 1) flipped++;
            if (!directed.ContainsKey((kv.Key.Item2, kv.Key.Item1))) open++;
        }
        var used = new HashSet<int>();
        foreach (var kv in directed) { used.Add(Find(kv.Key.Item1)); }
        return (open, flipped, used.Count, degenerate);
    }

    // Maps every vertex to the first vertex within `weld` of it. Snapping to a rounded grid alone is not enough:
    // two copies of a section border vertex can be one float ULP apart (6e-5 at x ~ 1000) and still round into
    // different cells, so the 27 neighbouring cells are searched too.
    public static int[] WeldVertices(Vector3[] positions, int count, float weld, out int uniqueCount)
    {
        var ids = new int[count];
        var cells = new Dictionary<(long, long, long), List<int>>();
        var representatives = new List<Vector3>();
        float weldSq = weld * weld;
        for (int i = 0; i < count; ++i)
        {
            Vector3 p = positions[i];
            long cx = (long)Math.Floor(p.x / weld), cy = (long)Math.Floor(p.y / weld), cz = (long)Math.Floor(p.z / weld);
            int found = -1;
            for (long dx = -1; dx <= 1 && found < 0; ++dx)
                for (long dy = -1; dy <= 1 && found < 0; ++dy)
                    for (long dz = -1; dz <= 1 && found < 0; ++dz)
                    {
                        if (!cells.TryGetValue((cx + dx, cy + dy, cz + dz), out var list)) continue;
                        foreach (int r in list)
                        {
                            if ((representatives[r] - p).sqrMagnitude <= weldSq) { found = r; break; }
                        }
                    }
            if (found < 0)
            {
                found = representatives.Count;
                representatives.Add(p);
                if (!cells.TryGetValue((cx, cy, cz), out var list)) cells[(cx, cy, cz)] = list = new List<int>();
                list.Add(found);
            }
            ids[i] = found;
        }
        uniqueCount = representatives.Count;
        return ids;
    }

    private static int OutwardTriangles(Surface s, Func<Vector3, Vector3> centerOf, out int total)
    {
        int outward = 0;
        total = 0;
        for (int t = 0; t < s.TriangleCount; ++t)
        {
            var a = s.Positions[s.Indices[t * 3]];
            var b = s.Positions[s.Indices[t * 3 + 1]];
            var c = s.Positions[s.Indices[t * 3 + 2]];
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) continue;
            total++;
            var centroid = (a + b + c) / 3;
            if (Vector3.Dot(n, centroid - centerOf(centroid)) > 0) outward++;
        }
        return outward;
    }

    private static void GeometryRegression()
    {
        var watch = Stopwatch.StartNew();
        float cubeWidth = BlobRender.paintblob_isosurface_box_width * BlobRender.r_paintblob_highres_cube;
        float expectedRadius = BlobRender.paintblob_isosurface_box_width * BlobRender.r_paintblob_blr_render_radius;

        // 1. A single particle: the isosurface is the sphere of radius renderR (field is monotonic inside the cutoff).
        var center = new Vector3(13.7f, -4.2f, 120.3f);
        var single = Build(new[] { new ImpParticle(center, 1.0f) });
        Require(single.TriangleCount > 100, $"Single particle produced only {single.TriangleCount} triangles.");
        var radii = single.Positions.Select(p => (p - center).magnitude).ToArray();
        float meanRadius = radii.Average();
        // Edge vertices are linearly interpolated on a quadratic field, so they land slightly inside the true sphere
        // (about 3.7% at the default resolution, the same as the source): never outside, never far inside.
        Require(Math.Abs(meanRadius - expectedRadius) < 0.06f * expectedRadius, $"Mean radius {meanRadius:F3} != {expectedRadius:F3}.");
        Require(radii.All(r => r <= expectedRadius + 0.01f && r >= expectedRadius - 0.15f * cubeWidth), $"Radius spread {radii.Min():F3}..{radii.Max():F3} leaves [{expectedRadius - 0.15f * cubeWidth:F3}, {expectedRadius:F3}].");
        int badNormals = Enumerable.Range(0, single.VertexCount).Count(i => Vector3.Dot(single.Normals[i], single.Positions[i] - center) <= 0);
        Require(badNormals == 0, $"{badNormals} normals point inward.");
        Require(single.Normals.All(n => Math.Abs(n.magnitude - 1) < 1e-3f), "Normals are not normalized.");
        int outward = OutwardTriangles(single, _ => center, out int total);
        Require(outward == total, $"Only {outward}/{total} triangles are wound outward (Unity front faces).");
        var topo = Topology(single);
        Require(topo.open == 0 && topo.flipped == 0 && topo.components == 1, $"Single blob topology open={topo.open} flipped={topo.flipped} components={topo.components}.");
        Report($"Single particle: {single.VertexCount} vertices, {single.TriangleCount} triangles, mean radius {meanRadius:F3} (expected {expectedRadius:F3}) units, degenerate {topo.degenerate}");

        // 2. Smaller field scale: radius scales with the particle scale (fieldRScale = 1 / scale).
        var small = Build(new[] { new ImpParticle(center, 0.7f) });
        float smallRadius = small.Positions.Select(p => (p - center).magnitude).Average();
        Require(Math.Abs(smallRadius - expectedRadius * 0.7f) < 0.08f * expectedRadius, $"Scaled radius {smallRadius:F3} != {expectedRadius * 0.7f:F3}.");

        // 3. Two far particles: two closed blobs (each particle seeds its own surface).
        var far = Build(new[] { new ImpParticle(Vector3.zero, 1), new ImpParticle(new Vector3(150, 0, 0), 1) });
        topo = Topology(far);
        Require(topo.open == 0 && topo.components == 2, $"Two far particles: open={topo.open} components={topo.components}.");

        // 4. Merging particles: one closed surface, normals out of the merged field.
        var merged = Build(new[] { new ImpParticle(Vector3.zero, 1), new ImpParticle(new Vector3(14, 3, 0), 0.8f), new ImpParticle(new Vector3(6, 12, 4), 0.9f) });
        topo = Topology(merged);
        Require(topo.open == 0 && topo.flipped == 0 && topo.components == 1, $"Merged blob topology open={topo.open} flipped={topo.flipped} components={topo.components}.");

        // 5. A long chain crossing several tiles (inner tile size is (100 - 2 * margin) * cubeWidth).
        var chain = new List<ImpParticle>();
        var random = new System.Random(7);
        for (int i = 0; i < 220; ++i)
        {
            chain.Add(new ImpParticle(new Vector3(i * 7.5f, (float)Math.Sin(i * 0.15) * 20, (float)Math.Cos(i * 0.11) * 15), 0.7f + 0.3f * (float)random.NextDouble()));
        }
        var tiled = new BlobRenderContext();
        var chainWatch = Stopwatch.StartNew();
        BlobRender.RenderBlob(tiled, true, BlobRenderInfo.Default, Vector3.zero, null, 0, chain.ToArray(), chain.Count);
        double chainMs = chainWatch.Elapsed.TotalMilliseconds;
        int tiles = 0;
        {
            // Count tiles the same way the tiler does (it is reset after drawing).
            var tiler = tiled.Tiler;
            tiler.SetCubeWidth(cubeWidth);
            tiler.SetRenderRadius(expectedRadius);
            tiler.SetCutoffRadius(BlobRender.paintblob_isosurface_box_width * BlobRender.r_paintblob_blr_cutoff_radius);
            var arr = chain.ToArray();
            tiler.BeginFrame(BlobRender.CalculateCenter(arr, arr.Length), true, arr);
            for (int i = 0; i < arr.Length; ++i) tiler.InsertParticle(i);
            tiles = tiler.NumberOfTiles;
            tiler.EndFrame();
        }
        var chainSurface = new Surface
        {
            Positions = tiled.Output.Positions.Take(tiled.Output.VertexCount).ToArray(),
            Normals = tiled.Output.Normals.Take(tiled.Output.VertexCount).ToArray(),
            Indices = tiled.Output.Indices.Take(tiled.Output.IndexCount).ToArray(),
        };
        topo = Topology(chainSurface, 2e-3f);
        Require(tiles > 1, $"The chain only used {tiles} tile(s).");
        Require(topo.open == 0 && topo.flipped == 0 && topo.components == 1, $"Tiled chain topology open={topo.open} flipped={topo.flipped} components={topo.components} over {tiles} tiles.");
        Report($"Chain of {chain.Count} particles over {tiles} tiles: {chainSurface.VertexCount} vertices, {chainSurface.TriangleCount} triangles, closed ({topo.degenerate} sliver triangles welded away), built in {chainMs:F1} ms");

        // 6. Portal exclusion: the part of the blob deeper than the portal plane is flattened onto it.
        var portal = BlobPortalMatrix.FromAxes(Vector3.right, Vector3.forward, Vector3.up, new Vector3(-5, 0, 0));
        var clipped = Build(new[] { new ImpParticle(Vector3.zero, 1) }, true, new[] { portal }, 1);
        int behind = clipped.Positions.Count(p => p.x < -5 - 1e-3f);
        int onPlane = clipped.Positions.Count(p => Math.Abs(p.x + 5) < 1e-3f);
        Require(behind == 0 && onPlane > 10, $"Portal exclusion left {behind} vertices behind the portal ({onPlane} on the plane).");
        // Same through the Unity helper: a portal at the origin whose forward is +X (meters in, Source units out).
        var unityPortal = BlobPortalMatrix.FromPortalTransform(Vector3.zero, Quaternion.LookRotation(Vector3.right));
        var clipped2 = Build(new[] { new ImpParticle(Vector3.zero, 1) }, true, new[] { unityPortal }, 1);
        Require(clipped2.Positions.All(p => p.x >= -5 - 1e-3f), "FromPortalTransform does not exclude the paint behind the portal.");
        Report($"Portal exclusion: {onPlane} vertices flattened onto the portal plane, none behind");

        // 7. Fast spheres (BLOB_RENDER_SPHERES).
        var spheres = Build(new[] { new ImpParticle(Vector3.zero, 1), new ImpParticle(new Vector3(40, 0, 0), 0.005f), new ImpParticle(new Vector3(0, 40, 0), 0.8f) }, false);
        Require(spheres.VertexCount == 2 * BlobFastSphere.VertexCount, $"Expected 2 fast spheres (scale <= 0.01 skipped), got {spheres.VertexCount} vertices.");
        outward = OutwardTriangles(spheres, p => p.y > 20 ? new Vector3(0, 40, 0) : Vector3.zero, out total);
        Require(outward == total, $"Only {outward}/{total} fast sphere triangles are wound outward.");

        // 8. Unit conversion through the component: meters in, meters out.
        var go = new GameObject("Unit conversion blob");
        var renderer = go.AddComponent<PaintBlobRenderer>();
        renderer.CullOutOfViewParticles = false;
        renderer.DrawDistanceFromEye = 0;
        var meters = new Vector3(1.0f, 2.0f, 3.0f);
        renderer.AddParticle(meters, 1.0f);
        renderer.BuildImmediate();
        var mesh = renderer.SurfaceMesh;
        float meshRadius = mesh.vertices.Select(v => (v - meters).magnitude).Average();
        float expectedMeters = expectedRadius * SourceUnits.MetersPerUnit;
        Require(Math.Abs(meshRadius - expectedMeters) < 0.06f * expectedMeters, $"Mesh radius {meshRadius:F4} m != {expectedMeters:F4} m.");
        Require(mesh.indexFormat == IndexFormat.UInt32 && mesh.bounds.Contains(meters), "Mesh format or bounds are wrong.");
        Report($"Unit conversion: radius {meshRadius:F4} m (renderR {expectedRadius} units x {SourceUnits.MetersPerUnit})");
        Object.DestroyImmediate(renderer.SurfaceObject);
        Object.DestroyImmediate(go);

        Report($"Geometry regression passed in {watch.Elapsed.TotalSeconds:F1}s");
    }

    // ---------------------------------------------------------------- stereo

    // Single pass instanced draw into a 2 slice target. The left screen texture is red and the right one green:
    // each eye must refract its own capture (VisualDisplacement renders one per eye).
    private static void VerifyStereo()
    {
        const int size = 192;
        var go = new GameObject("Stereo blob");
        var renderer = go.AddComponent<PaintBlobRenderer>();
        renderer.CullOutOfViewParticles = false;
        renderer.DrawDistanceFromEye = 0;
        renderer.AddParticle(Vector3.zero, 1);
        renderer.AddParticle(new Vector3(0.25f, 0.05f, 0), 0.9f);
        renderer.AddParticle(new Vector3(-0.2f, -0.1f, 0.05f), 0.85f);
        renderer.BuildImmediate();
        var material = new Material(renderer.SurfaceMaterial);
        var red = SolidTexture(Color.red);
        var green = SolidTexture(Color.green);
        var black = new Cubemap(4, TextureFormat.RGBA32, false);
        foreach (CubemapFace face in Enum.GetValues(typeof(CubemapFace)))
        {
            if (face == CubemapFace.Unknown) continue;
            black.SetPixels(Enumerable.Repeat(Color.black, 16).ToArray(), face);
        }
        black.Apply();
        material.SetTexture("_ReflectionTexLeft", red);
        material.SetTexture("_ReflectionTexRight", green);
        material.SetColor("_BaseColorTint", Color.white);
        material.SetTexture("_EnvMap", black);
        material.EnableKeyword("_PAINTBLOB_ENVMAP");
        material.EnableKeyword("_INTERIOR_LAYER");
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.ambientProbe = new SphericalHarmonicsL2();
        Shader.SetGlobalVector("_MainLightColor", Vector4.zero);

        var eyeTarget = new RenderTexture(new RenderTextureDescriptor(size, size, RenderTextureFormat.ARGB32, 24)
        {
            dimension = TextureDimension.Tex2DArray,
            volumeDepth = 2
        });
        Require(eyeTarget.Create(), "Could not create the two-eye render texture.");
        using (var commands = new CommandBuffer { name = "GPhys paint blob single-pass stereo" })
        {
            commands.SetRenderTarget(eyeTarget, 0, CubemapFace.Unknown, -1);
            commands.ClearRenderTarget(true, true, Color.black);
            var projection = Matrix4x4.Perspective(70, 1, .05f, 20);
            var view = Matrix4x4.Scale(new Vector3(1, 1, -1));
            commands.SetViewProjectionMatrices(view, projection);
            XRBuiltinShaderConstants.UpdateBuiltinShaderConstants(view * Matrix4x4.Translate(Vector3.right * .032f), projection, true, 0);
            XRBuiltinShaderConstants.UpdateBuiltinShaderConstants(view * Matrix4x4.Translate(Vector3.left * .032f), projection, true, 1);
            XRBuiltinShaderConstants.SetBuiltinShaderConstants(commands);
            var stereo = GlobalKeyword.Create("STEREO_INSTANCING_ON");
            commands.EnableKeyword(stereo);
            commands.SetInstanceMultiplier(2);
            int forwardPass = material.FindPass("UniversalForward");
            Require(forwardPass >= 0, "Missing the UniversalForward pass.");
            commands.DrawMesh(renderer.SurfaceMesh, Matrix4x4.Translate(Vector3.forward * 1.2f), material, 0, forwardPass);
            commands.DisableKeyword(stereo);
            commands.SetInstanceMultiplier(1);
            Graphics.ExecuteCommandBuffer(commands);
        }

        var readback = AsyncGPUReadback.Request(eyeTarget, 0, TextureFormat.RGBA32);
        readback.WaitForCompletion();
        Require(!readback.hasError && readback.layerCount == 2, "Both eye textures must be readable.");
        var image = new Texture2D(2 * size, size, TextureFormat.RGB24, false);
        var sums = new Vector3[2];
        var covered = new int[2];
        var centers = new double[2];
        for (int eye = 0; eye < 2; eye++)
        {
            var pixels = readback.GetData<Color32>(eye).ToArray();
            var lit = Enumerable.Range(0, pixels.Length).Where(i => pixels[i].r + pixels[i].g + pixels[i].b > 6).ToArray();
            covered[eye] = lit.Length;
            Require(lit.Length > 500, $"Eye {eye} drew only {lit.Length} blob pixels.");
            foreach (int i in lit) sums[eye] += new Vector3(pixels[i].r, pixels[i].g, pixels[i].b);
            sums[eye] /= lit.Length;
            centers[eye] = lit.Average(i => i % size);
            image.SetPixels32(eye * size, 0, size, size, pixels);
        }
        File.WriteAllBytes(Path.Combine(Output, "paintblob-stereo.png"), image.EncodeToPNG());
        Require(sums[0].x > sums[0].y * 2, $"Left eye did not refract the left capture (mean rgb {sums[0]}).");
        Require(sums[1].y > sums[1].x * 2, $"Right eye did not refract the right capture (mean rgb {sums[1]}).");
        Require(Math.Abs(centers[0] - centers[1]) > 2, "Both eyes used the same view matrix.");
        Report($"Stereo instancing: left eye mean rgb {sums[0]:F1} ({covered[0]} px), right eye {sums[1]:F1} ({covered[1]} px), eye centers {centers[0]:F1} / {centers[1]:F1}");

        Object.DestroyImmediate(image);
        Object.DestroyImmediate(eyeTarget);
        Object.DestroyImmediate(material);
        Object.DestroyImmediate(red);
        Object.DestroyImmediate(green);
        Object.DestroyImmediate(black);
        Object.DestroyImmediate(renderer.SurfaceObject);
        Object.DestroyImmediate(go);
    }

    private static Texture2D SolidTexture(Color color)
    {
        var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        texture.SetPixels(Enumerable.Repeat(color, 16).ToArray());
        texture.Apply();
        return texture;
    }

    // ---------------------------------------------------------------- helpers

    private static void ConfigureRenderer()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(RendererPath);
        Require(pipeline, "Missing fixture URP asset.");
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
    }

    // Same as the UberShader fixture: a configured XR loader makes Unity keep the stereo shader variants.
    private static void ConfigureXrBundle()
    {
        const BuildTargetGroup target = BuildTargetGroup.Standalone;
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget settings))
        {
            settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(settings, "Assets/GPhysBlobXRSettings.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, settings, true);
        }
        if (!settings.HasManagerSettingsForBuildTarget(target))
            settings.CreateDefaultManagerSettingsForBuildTarget(target);
        var general = settings.SettingsForBuildTarget(target);
        general.InitManagerOnStart = false;
        if (!general.Manager.activeLoaders.OfType<MockHMDLoader>().Any())
            Require(XRPackageMetadataStore.AssignLoader(general.Manager, typeof(MockHMDLoader).FullName, target),
                "Windows XR shader variants require a configured XR loader.");
        EditorUtility.SetDirty(settings);
        EditorUtility.SetDirty(general);
        EditorUtility.SetDirty(general.Manager);
        AssetDatabase.SaveAssets();
    }

    public static void Report(string line)
    {
        Debug.Log("[Blobulator] " + line);
        File.AppendAllText(Path.Combine(Output, "report.txt"), line + Environment.NewLine);
    }

    private static string Messages(Shader shader) =>
        string.Join("\n", ShaderUtil.GetShaderMessages(shader).Select(item => $"{item.file}:{item.line} {item.message}"));

    public static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static string Argument(string name, string fallback = null)
    {
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, name);
        if (index < 0 || index + 1 >= args.Length)
        {
            if (fallback != null) return fallback;
            throw new InvalidOperationException("Missing argument " + name);
        }
        return args[index + 1];
    }

    private static void Check(Action check, bool exitOnPass, bool writePass)
    {
        try
        {
            check();
            if (writePass) File.WriteAllText(Argument("-blobResult"), "PASS");
            if (exitOnPass) EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            File.WriteAllText(Argument("-blobResult"), error.ToString());
            EditorApplication.Exit(1);
        }
    }
}
#endif
