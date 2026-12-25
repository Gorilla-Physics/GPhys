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
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using GPhys.Types;
using GPhys.Types.Blobulator;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

[DefaultExecutionOrder(10000)]
public class BlobulatorVideoDriver : MonoBehaviour
{
    public string OutputFolder;
    public int Frames = 180;
    public Action<Exception> Finished;
    public string Summary = "";

    private const int Width = 1280;
    private const int Height = 720;
    private const float Dt = 1.0f / 30.0f;
    private static readonly float Gravity = SourceUnits.ToMeters(600.0f);
    private const float AirDrag = 0.1f;
    private const float SmallBoxWidth = 4.0f;

    private static readonly Vector3 OrbitCenter = new Vector3(-1.2f, 0.42f, 1.5f);
    private const float OrbitRadius = 0.72f;
    private const float OrbitPeriod = 6.0f;
    private const float OrbitStartAngle = -90.0f;
    private static readonly Vector3 FenceCenter = new Vector3(-1.2f, 0.3f, 1.5f);
    private static readonly Vector3 FenceSize = new Vector3(1.1f, 0.6f, 0.06f);
    private const float NpcRadius = 0.15f;
    private const float NpcHeight = 0.7f;

    private struct Blob
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public float Scale;
        public float Age;
    }

    private sealed class Stream
    {
        public PaintBlobRenderer Renderer;
        public readonly List<Blob> Blobs = new List<Blob>();
        public Vector3 Origin;
        public Vector3 Direction;
        public float Speed;
        public float Rate;
        public float Accumulator;
        public float KillX;
        public bool KillAbove;
    }

    private Camera m_Camera;
    private RenderTexture m_Target;
    private Texture2D m_Readback;
    private readonly List<Stream> m_Streams = new List<Stream>();
    private readonly List<Object> m_Owned = new List<Object>();
    private System.Random m_Random;
    private int m_Frame;
    private bool m_Done;
    private Material m_Facing;
    private readonly List<double> m_BuildMs = new List<double>();
    private int m_MaxParticles;
    private int m_MaxVertices;
    private bool m_SawTwoPass;
    private Transform m_Orb;
    private FollowerNpc m_Npc;
    private NavMeshDataInstance m_NavMesh;
    private int m_NavMeshAgentType = -1;
    private string m_CaptureSize = "";
    private GelSprayer m_Sprayer;
    private int m_SprayerAirborneSeen;
    private int m_SprayerMaxStuck;

    private void Start()
    {
        try
        {
            Directory.CreateDirectory(OutputFolder);
            foreach (var old in Directory.GetFiles(OutputFolder, "*.png")) File.Delete(old);
            m_Random = new System.Random(12345);
            Time.captureDeltaTime = Dt;
            BuildScene();
        }
        catch (Exception e)
        {
            Finish(e);
        }
    }

    private T Own<T>(T obj) where T : Object
    {
        m_Owned.Add(obj);
        return obj;
    }

    private Material LitMaterial(Color color, Texture2D texture = null, float smoothness = 0.3f)
    {
        var material = Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        if (texture != null) material.SetTexture("_BaseMap", texture);
        return material;
    }

    private Texture2D Checker(Color a, Color b, int cells, int size = 256)
    {
        var texture = Own(new Texture2D(size, size, TextureFormat.RGBA32, true));
        var pixels = new Color32[size * size];
        int cell = size / cells;
        for (int y = 0; y < size; ++y)
            for (int x = 0; x < size; ++x)
                pixels[y * size + x] = (((x / cell) + (y / cell)) & 1) == 0 ? a : b;
        texture.SetPixels32(pixels);
        texture.Apply(true);
        texture.wrapMode = TextureWrapMode.Repeat;
        return texture;
    }

    private GameObject Box(string name, Vector3 position, Vector3 scale, Material material, Quaternion? rotation = null)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetPositionAndRotation(position, rotation ?? Quaternion.identity);
        box.transform.localScale = scale;
        box.GetComponent<Renderer>().sharedMaterial = material;
        Object.Destroy(box.GetComponent<Collider>());
        return box;
    }

    private void BuildScene()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.4f);
        var sh = new SphericalHarmonicsL2();
        sh.AddAmbientLight(new Color(0.32f, 0.34f, 0.4f));
        RenderSettings.ambientProbe = sh;
        RenderSettings.skybox = null;

        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.transform.localScale = new Vector3(1.2f, 1, 1.2f);
        var floorMaterial = LitMaterial(Color.white, Checker(new Color(0.78f, 0.78f, 0.76f), new Color(0.55f, 0.56f, 0.58f), 16), 0.2f);
        floorMaterial.SetTextureScale("_BaseMap", new Vector2(4, 4));
        floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
        var wallMaterial = LitMaterial(Color.white, Checker(new Color(0.9f, 0.9f, 0.88f), new Color(0.2f, 0.22f, 0.25f), 8), 0.1f);
        Box("Back wall", new Vector3(0, 2, 3), new Vector3(12, 4, 0.2f), wallMaterial);
        Box("Red prop", new Vector3(-2.7f, 0.35f, 2.6f), new Vector3(0.7f, 0.7f, 0.7f), LitMaterial(new Color(0.85f, 0.15f, 0.12f)), Quaternion.Euler(0, 25, 0));
        Box("Yellow prop", new Vector3(1.8f, 0.25f, 2.3f), new Vector3(0.5f, 0.5f, 0.5f), LitMaterial(new Color(0.95f, 0.8f, 0.15f)), Quaternion.Euler(0, -15, 0));
        BuildFenceAndNpc();

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.1f;
        sun.color = new Color(1.0f, 0.97f, 0.92f);
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(55, -35, 0);
        var lamp = new GameObject("Lamp").AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.range = 6;
        lamp.intensity = 3;
        lamp.color = new Color(1.0f, 0.85f, 0.7f);
        lamp.transform.position = new Vector3(-0.4f, 1.8f, -0.8f);

        var portalRotation = Quaternion.LookRotation(Vector3.left);
        var portalPosition = new Vector3(0.95f, 0.75f, 0.35f);
        var portalFrame = LitMaterial(new Color(0.1f, 0.45f, 1.0f), null, 0.8f);
        portalFrame.EnableKeyword("_EMISSION");
        portalFrame.SetColor("_EmissionColor", new Color(0.1f, 0.4f, 1.0f) * 2);
        float halfWidth = SourceUnits.ToMeters(32), halfHeight = SourceUnits.ToMeters(56);
        Box("Portal left", portalPosition + new Vector3(0, 0, -halfWidth), new Vector3(0.03f, halfHeight * 2, 0.03f), portalFrame);
        Box("Portal right", portalPosition + new Vector3(0, 0, halfWidth), new Vector3(0.03f, halfHeight * 2, 0.03f), portalFrame);
        Box("Portal top", portalPosition + new Vector3(0, halfHeight, 0), new Vector3(0.03f, 0.03f, halfWidth * 2), portalFrame);
        Box("Portal bottom", portalPosition + new Vector3(0, -halfHeight, 0), new Vector3(0.03f, 0.03f, halfWidth * 2), portalFrame);

        var bounce = BlobulatorSystem.CreatePaintBlob(PaintPowerType.Bounce);
        bounce.IsosurfaceBoxWidth = SmallBoxWidth;
        bounce.AddPortal(portalPosition, portalRotation);
        m_Streams.Add(new Stream
        {
            Renderer = bounce, Origin = new Vector3(-1.7f, 1.35f, 0.35f), Direction = new Vector3(1, 0.55f, 0).normalized,
            Speed = 3.6f, Rate = 40, KillX = 1.5f, KillAbove = true,
        });
        var speed = BlobulatorSystem.CreatePaintBlob(PaintPowerType.Speed);
        speed.IsosurfaceBoxWidth = SmallBoxWidth;
        m_Streams.Add(new Stream
        {
            Renderer = speed, Origin = new Vector3(1.9f, 1.25f, 1.0f), Direction = new Vector3(-1, 0.5f, -0.25f).normalized,
            Speed = 3.0f, Rate = 34, KillX = -2.5f, KillAbove = false,
        });

        var sprayerBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
        sprayerBody.name = "Gel sprayer";
        Object.Destroy(sprayerBody.GetComponent<Collider>());
        sprayerBody.transform.position = new Vector3(1.35f, 1.5f, 0.1f);
        sprayerBody.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
        sprayerBody.GetComponent<Renderer>().sharedMaterial = LitMaterial(new Color(0.3f, 0.32f, 0.35f), null, 0.5f);
        m_Sprayer = sprayerBody.AddComponent<GelSprayer>();
        m_Sprayer.GelType = PaintPowerType.Speed;
        m_Sprayer.SprayRate = 40f;
        m_Sprayer.enabled = false;

        m_Camera = new GameObject("Video camera").AddComponent<Camera>();
        m_Camera.tag = "MainCamera";
        m_Camera.transform.position = new Vector3(-0.35f, 2.3f, -1.7f);
        m_Camera.transform.LookAt(new Vector3(-0.35f, 0.25f, 1.15f));
        m_Camera.fieldOfView = 55;
        m_Camera.nearClipPlane = 0.05f;
        m_Camera.farClipPlane = 50;
        m_Camera.clearFlags = CameraClearFlags.SolidColor;
        m_Camera.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
        m_Camera.allowHDR = false;
        m_Camera.enabled = false;
        var cameraData = m_Camera.GetUniversalAdditionalCameraData();
        cameraData.renderShadows = true;
        cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        m_Target = Own(new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1 });
        m_Target.Create();
        m_Camera.targetTexture = m_Target;
        m_Readback = Own(new Texture2D(Width, Height, TextureFormat.RGB24, false));
        foreach (var stream in m_Streams) stream.Renderer.ViewCamera = m_Camera;

        var facingShader = Shader.Find("Hidden/GPhys/BlobFacing");
        BlobulatorFixtureChecks.Require(facingShader != null && facingShader.isSupported, "Missing the facing check shader.");
        m_Facing = Own(new Material(facingShader));
    }

    private GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 scale, Material material)
    {
        var primitive = GameObject.CreatePrimitive(type);
        primitive.name = name;
        Object.Destroy(primitive.GetComponent<Collider>());
        primitive.transform.SetParent(parent, false);
        primitive.transform.localPosition = localPosition;
        primitive.transform.localScale = scale;
        primitive.GetComponent<Renderer>().sharedMaterial = material;
        return primitive;
    }

    private void BuildFenceAndNpc()
    {
        var wood = LitMaterial(new Color(0.55f, 0.37f, 0.2f), null, 0.15f);
        var fence = new GameObject("Fence").transform;
        fence.position = new Vector3(FenceCenter.x, 0, FenceCenter.z);
        const int posts = 6;
        for (int i = 0; i < posts; ++i)
        {
            float x = -FenceSize.x * 0.5f + 0.025f + i * (FenceSize.x - 0.05f) / (posts - 1);
            Primitive(PrimitiveType.Cube, "Post", fence, new Vector3(x, FenceSize.y * 0.5f, 0), new Vector3(0.05f, FenceSize.y, 0.05f), wood);
        }
        Primitive(PrimitiveType.Cube, "Low rail", fence, new Vector3(0, 0.2f, 0), new Vector3(FenceSize.x, 0.05f, 0.035f), wood);
        Primitive(PrimitiveType.Cube, "High rail", fence, new Vector3(0, 0.47f, 0), new Vector3(FenceSize.x, 0.05f, 0.035f), wood);

        var settings = NavMesh.CreateSettings();
        settings.agentRadius = NpcRadius;
        settings.agentHeight = NpcHeight;
        settings.agentClimb = 0.1f;
        settings.agentSlope = 45;
        settings.overrideVoxelSize = true;
        settings.voxelSize = 0.03f;
        m_NavMeshAgentType = settings.agentTypeID;
        var sources = new List<NavMeshBuildSource>
        {
            new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(12, 0.1f, 12), transform = Matrix4x4.Translate(new Vector3(0, -0.05f, 0)), area = 0 },
            new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = FenceSize, transform = Matrix4x4.Translate(FenceCenter), area = 1 },
        };
        var data = NavMeshBuilder.BuildNavMeshData(settings, sources, new Bounds(new Vector3(0, 1, 0), new Vector3(12, 3, 12)), Vector3.zero, Quaternion.identity);
        BlobulatorFixtureChecks.Require(data != null, "Could not build the NavMesh.");
        m_NavMesh = NavMesh.AddNavMeshData(data);
        BlobulatorFixtureChecks.Require(m_NavMesh.valid, "Could not add the NavMesh.");

        var orbMaterial = LitMaterial(new Color(0.3f, 1.0f, 0.65f), null, 0.9f);
        orbMaterial.EnableKeyword("_EMISSION");
        orbMaterial.SetColor("_EmissionColor", new Color(0.25f, 1.0f, 0.6f) * 1.6f);
        m_Orb = Primitive(PrimitiveType.Sphere, "Orb", null, OrbitPosition(0), Vector3.one * 0.18f, orbMaterial).transform;
        var orbLight = m_Orb.gameObject.AddComponent<Light>();
        orbLight.type = LightType.Point;
        orbLight.range = 1.4f;
        orbLight.intensity = 1.5f;
        orbLight.color = new Color(0.35f, 1.0f, 0.65f);

        var npc = new GameObject("Follower NPC");
        npc.transform.SetPositionAndRotation(new Vector3(FenceCenter.x - 0.2f, 0, FenceCenter.z + 0.45f), Quaternion.LookRotation(Vector3.back));
        var bodyMaterial = LitMaterial(new Color(0.45f, 0.26f, 0.78f), null, 0.35f);
        var headMaterial = LitMaterial(new Color(0.72f, 0.6f, 0.92f), null, 0.4f);
        var eyeMaterial = LitMaterial(new Color(0.05f, 0.05f, 0.08f), null, 0.8f);
        Primitive(PrimitiveType.Capsule, "Body", npc.transform, new Vector3(0, 0.26f, 0), new Vector3(0.26f, 0.24f, 0.26f), bodyMaterial);
        var head = Primitive(PrimitiveType.Sphere, "Head", npc.transform, new Vector3(0, 0.6f, 0), Vector3.one * 0.2f, headMaterial).transform;
        Primitive(PrimitiveType.Sphere, "Eye L", head, new Vector3(-0.22f, 0.08f, 0.42f), Vector3.one * 0.22f, eyeMaterial);
        Primitive(PrimitiveType.Sphere, "Eye R", head, new Vector3(0.22f, 0.08f, 0.42f), Vector3.one * 0.22f, eyeMaterial);
        m_Npc = npc.AddComponent<FollowerNpc>();
        m_Npc.Target = m_Orb;
        m_Npc.Forbidden = new Bounds(FenceCenter, new Vector3(FenceSize.x, 2.0f, FenceSize.z + 2 * (NpcRadius - 0.03f)));
        m_Npc.SideNormal = Vector3.forward;
        m_Npc.Setup(m_NavMeshAgentType, NpcRadius, NpcHeight, 1.1f);
        BlobulatorFixtureChecks.Require(m_Npc.Agent.isOnNavMesh, "The NPC is not on the NavMesh.");
    }

    private static Vector3 OrbitPosition(float time)
    {
        float angle = OrbitStartAngle * Mathf.Deg2Rad + time * Mathf.PI * 2.0f / OrbitPeriod;
        return OrbitCenter + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * OrbitRadius;
    }

    private float Range(float a, float b) => a + (float)m_Random.NextDouble() * (b - a);

    private void Simulate(Stream stream)
    {
        stream.Accumulator += stream.Rate * Dt;
        while (stream.Accumulator >= 1 && m_Frame < Frames - 45)
        {
            stream.Accumulator -= 1;
            var jitter = new Vector3(Range(-0.08f, 0.08f), Range(-0.08f, 0.08f), Range(-0.12f, 0.12f));
            stream.Blobs.Add(new Blob
            {
                Position = stream.Origin + jitter * 0.3f,
                Velocity = (stream.Direction + jitter) * stream.Speed * Range(0.9f, 1.1f),
                Scale = Range(BlobRender.paintblob_min_radius_scale, BlobRender.paintblob_max_radius_scale),
            });
        }
        for (int i = stream.Blobs.Count - 1; i >= 0; --i)
        {
            var b = stream.Blobs[i];
            b.Age += Dt;
            b.Velocity += Vector3.down * Gravity * Dt;
            b.Velocity *= 1 - AirDrag * Dt;
            b.Position += b.Velocity * Dt;
            float floorY = SourceUnits.ToMeters(stream.Renderer.IsosurfaceBoxWidth * BlobRender.r_paintblob_blr_render_radius) * b.Scale * 0.45f;
            if (b.Position.y < floorY)
            {
                b.Position.y = floorY;
                b.Velocity.y = -b.Velocity.y * 0.25f;
                b.Velocity.x *= 0.82f;
                b.Velocity.z *= 0.82f;
            }
            bool killed = b.Age > 4.0f || (stream.KillAbove ? b.Position.x > stream.KillX : b.Position.x < stream.KillX);
            if (killed) stream.Blobs.RemoveAt(i);
            else stream.Blobs[i] = b;
        }
        var renderer = stream.Renderer;
        renderer.ClearParticles();
        foreach (var b in stream.Blobs) renderer.AddParticle(b.Position, b.Scale);
    }

    private void Update()
    {
        if (m_Done || m_Camera == null) return;
        try
        {
            foreach (var stream in m_Streams) Simulate(stream);
            m_Orb.position = OrbitPosition(m_Frame * Dt);
        }
        catch (Exception e)
        {
            Finish(e);
        }
    }

    private void LateUpdate()
    {
        if (m_Done || m_Camera == null) return;
        try
        {
            foreach (var stream in m_Streams)
            {
                var r = stream.Renderer;
                m_MaxParticles = Math.Max(m_MaxParticles, r.ParticleCount);
                m_MaxVertices = Math.Max(m_MaxVertices, r.SurfaceMesh.vertexCount);
                if (r.IsBuilding) m_SawTwoPass = true;
            }
            if (m_Frame % 15 == 5) MeasureBuild();

            RenderFrame(Path.Combine(OutputFolder, $"frame_{m_Frame:D4}.png"));

            if (m_Frame == 75) VerifyCapture();
            if (m_Frame == 90) VerifyFacing();
            if (m_Frame == 100) VerifyCoverage();
            if (m_Frame == 130) VerifyDecals();
            if (m_Frame == 131 && m_Sprayer != null) m_Sprayer.enabled = true;
            if (m_Sprayer != null)
            {
                if (m_Sprayer.BlobCount > m_Sprayer.StuckCount) m_SprayerAirborneSeen++;
                m_SprayerMaxStuck = Mathf.Max(m_SprayerMaxStuck, m_Sprayer.StuckCount);
            }
            if (m_Frame == 175) VerifySprayer();

            m_Frame++;
            if (m_Frame >= Frames) Complete();
        }
        catch (Exception e)
        {
            Finish(e);
        }
    }

    private void RenderFrame(string path)
    {
        m_Camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = m_Target;
        m_Readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        m_Readback.Apply(false);
        RenderTexture.active = previous;
        if (path != null) File.WriteAllBytes(path, m_Readback.EncodeToPNG());
    }

    private void MeasureBuild()
    {
        var stream = m_Streams[0];
        if (stream.Blobs.Count == 0) return;
        var particles = stream.Blobs.Select(b => new ImpParticle(SourceUnits.ToSource(b.Position), b.Scale)).ToArray();
        var context = new BlobRenderContext();
        var info = BlobRenderInfo.Default;
        info.CubeWidth = stream.Renderer.IsosurfaceBoxWidth;
        var watch = Stopwatch.StartNew();
        BlobRender.RenderBlob(context, true, info, SourceUnits.ToSource(m_Camera.transform.position), null, 0, particles, particles.Length);
        m_BuildMs.Add(watch.Elapsed.TotalMilliseconds);
    }

    private int m_SimpleLook;

    private void VerifyCapture()
    {
        foreach (var stream in m_Streams)
        {
            var r = stream.Renderer;
            BlobulatorFixtureChecks.Require(r.SurfaceMesh.vertexCount > 0, $"{r.PaintType} blob has no surface at frame {m_Frame}.");
            var displacement = r.SurfaceObject.GetComponent<VisualDisplacement>();
            if (!r.SurfaceMaterial.IsKeywordEnabled("_INTERIOR_LAYER"))
            {
                BlobulatorFixtureChecks.Require(r.SurfaceMaterial.GetFloat("_FakeSmoothness") > 0.5f, $"{r.PaintType} blob lost its fake smoothness.");
                BlobulatorFixtureChecks.Require(displacement == null || !displacement.isActiveAndEnabled, $"{r.PaintType} blob captures the screen although it has no interior layer.");
                m_SimpleLook++;
                continue;
            }
            BlobulatorFixtureChecks.Require(displacement != null && displacement.isActiveAndEnabled, $"{r.PaintType} blob has no active VisualDisplacement.");
            BlobulatorFixtureChecks.Require(r.SurfaceObject.layer == 4, "The blob surface must stay on layer 4 (excluded from its own capture).");
            var left = r.SurfaceMaterial.GetTexture("_ReflectionTexLeft");
            BlobulatorFixtureChecks.Require(left is RenderTexture, $"{r.PaintType} blob never received the VisualDisplacement eye texture.");
            BlobulatorFixtureChecks.Require(left.width == Width && left.height == Height,
                $"The {r.PaintType} capture is {left.width}x{left.height}, it should match the {Width}x{Height} camera.");
            m_CaptureSize = $"{left.width}x{left.height}";
        }
        BlobulatorFixtureChecks.Require(m_Streams[0].Renderer.LastBuildParticleCount > BlobRender.NUMBER_OF_PARTICLES_FOR_SINGLE_PASS,
            "The bounce stream never exceeded 16 particles, the two pass path was not exercised.");
        BlobulatorFixtureChecks.Require(m_SawTwoPass, "No worker thread build was observed.");
        Summary += $"VisualDisplacement capture bound to both blobs at {m_CaptureSize} (camera resolution); two pass builds observed\n";
    }

    private void VerifyFacing()
    {
        var hidden = new List<Renderer>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.gameObject.layer != 4 && r.enabled) { r.enabled = false; hidden.Add(r); }
        }
        foreach (var stream in m_Streams) stream.Renderer.SurfaceObject.GetComponent<MeshRenderer>().sharedMaterial = m_Facing;
        RenderFrame(Path.Combine(OutputFolder, "..", "facing.png"));
        var pixels = m_Readback.GetPixels32();
        int green = pixels.Count(p => p.g > 200 && p.r < 60);
        int red = pixels.Count(p => p.r > 200 && p.g < 60);
        foreach (var r in hidden) r.enabled = true;
        BlobulatorFixtureChecks.Require(green > 2000, $"Only {green} blob pixels rendered for the facing check.");
        BlobulatorFixtureChecks.Require(red < green * 0.05f, $"{red} back-facing pixels against {green} front-facing ones: the winding is wrong.");
        Summary += $"Facing check: {green} front-facing pixels, {red} back-facing\n";
    }

    private void VerifyCoverage()
    {
        RenderFrame(null);
        var with = m_Readback.GetPixels32();
        foreach (var stream in m_Streams) stream.Renderer.SurfaceObject.SetActive(false);
        RenderFrame(null);
        var without = m_Readback.GetPixels32();
        foreach (var stream in m_Streams) stream.Renderer.SurfaceObject.SetActive(true);
        int changed = 0;
        long blue = 0, orange = 0;
        for (int i = 0; i < with.Length; ++i)
        {
            int d = Math.Abs(with[i].r - without[i].r) + Math.Abs(with[i].g - without[i].g) + Math.Abs(with[i].b - without[i].b);
            if (d > 30)
            {
                changed++;
                if (with[i].b > with[i].r + 20) blue++;
                if (with[i].r > with[i].b + 20) orange++;
            }
        }
        BlobulatorFixtureChecks.Require(changed > 5000, $"The blobs only changed {changed} pixels.");
        BlobulatorFixtureChecks.Require(blue > 500 && orange > 500, $"Paint colors missing: {blue} blue-ish and {orange} orange-ish pixels.");
        Summary += $"Coverage: blobs change {changed} pixels ({blue} bounce blue, {orange} speed orange)\n";
    }

    private void VerifyDecals()
    {
        foreach (var stream in m_Streams) stream.Renderer.SurfaceObject.SetActive(false);
        var decals = new List<GameObject>();
        foreach (var receiver in Object.FindObjectsByType<PaintMapReceiver>(FindObjectsSortMode.None))
            if (receiver.Shell != null) decals.Add(receiver.Shell);
        int covered = 0;
        foreach (var receiver in Object.FindObjectsByType<PaintMapReceiver>(FindObjectsSortMode.None)) covered += receiver.CoveredTexels();
        RenderFrame(Path.Combine(OutputFolder, "paintblob-decals.png"));
        var with = m_Readback.GetPixels32();
        foreach (var d in decals) d.SetActive(false);
        RenderFrame(null);
        var without = m_Readback.GetPixels32();
        foreach (var d in decals) d.SetActive(true);
        foreach (var stream in m_Streams) stream.Renderer.SurfaceObject.SetActive(true);
        int changed = 0, blue = 0, orange = 0;
        for (int i = 0; i < with.Length; ++i)
        {
            int diff = Math.Abs(with[i].r - without[i].r) + Math.Abs(with[i].g - without[i].g) + Math.Abs(with[i].b - without[i].b);
            if (diff <= 30) continue;
            changed++;
            if (with[i].b > with[i].r + 40) blue++;
            if (with[i].r > with[i].b + 40) orange++;
        }
        BlobulatorFixtureChecks.Require(decals.Count >= 1 && covered > 500, $"Only {decals.Count} paintmap shells with {covered} painted texels at frame {m_Frame}.");
        BlobulatorFixtureChecks.Require(changed > 1500, $"The paint decals only change {changed} pixels of the screenshot.");
        BlobulatorFixtureChecks.Require(blue > 200 && orange > 200, $"Decal colors missing: {blue} blue-ish and {orange} orange-ish pixels.");
        Summary += $"Paintmap screenshot: {decals.Count} shell(s) with {covered} painted texels change {changed} pixels ({blue} bounce blue, {orange} speed orange), saved paintblob-decals.png\n";
    }

    private void VerifySprayer()
    {
        BlobulatorFixtureChecks.Require(m_Sprayer != null, "The gel sprayer went missing.");
        BlobulatorFixtureChecks.Require(m_SprayerAirborneSeen > 10,
            $"The sprayer's gel was only in the air on {m_SprayerAirborneSeen} frames, so it is not falling.");
        BlobulatorFixtureChecks.Require(m_Sprayer.TotalLanded > 10,
            $"Only {m_Sprayer.TotalLanded} sprayed blobs ever landed on a surface.");
        BlobulatorFixtureChecks.Require(m_SprayerMaxStuck > 0,
            "No sprayed gel ever splashed on a surface, so it does not paint.");
        int maxSplashing = Mathf.CeilToInt(m_Sprayer.SprayRate * m_Sprayer.SplashSeconds) + 2;
        BlobulatorFixtureChecks.Require(m_Sprayer.StuckCount <= maxSplashing && m_Sprayer.StuckCount < m_Sprayer.TotalLanded,
            $"{m_Sprayer.StuckCount} sprayed blobs are still lying on the surface: landed gel must vanish into its decal.");
        BlobulatorFixtureChecks.Require(m_Sprayer.TotalSplatted >= m_Sprayer.TotalLanded * 0.9f,
            $"Only {m_Sprayer.TotalSplatted} of {m_Sprayer.TotalLanded} landed blobs left paint on the surface.");
        VerifyPaintSplat();
        RenderFrame(Path.Combine(OutputFolder, "paintblob-sprayer.png"));
        var surfaces = new List<GameObject>();
        foreach (var renderer in Object.FindObjectsByType<PaintBlobRenderer>(FindObjectsSortMode.None))
            if (renderer.SurfaceObject != null) { surfaces.Add(renderer.SurfaceObject); renderer.SurfaceObject.SetActive(false); }
        RenderFrame(Path.Combine(OutputFolder, "paintblob-sprayer-decals.png"));
        foreach (var surface in surfaces) surface.SetActive(true);
        Summary += $"Gel sprayer: {m_Sprayer.TotalLanded} blobs landed, {m_Sprayer.TotalSplatted} left paint, at most {m_SprayerMaxStuck} splashing at once ({m_Sprayer.StuckCount} at frame {m_Frame}), airborne on {m_SprayerAirborneSeen} frames, saved paintblob-sprayer.png and paintblob-sprayer-decals.png\n";
    }

    private void VerifyPaintSplat()
    {
        var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.name = "Paint splat size check";
        plane.transform.position = new Vector3(0f, -60f, 0f);
        plane.transform.localScale = Vector3.one * 8f;
        plane.GetComponent<Renderer>().sharedMaterial = LitMaterial(Color.white);
        bool splatted = m_Streams[0].Renderer.SplatAt(plane.GetComponent<Collider>(), plane.transform.position, Vector3.up, 0.19f);
        var map = plane.GetComponent<PaintMapReceiver>();
        Vector2 painted = map != null ? map.PaintedSizeMeters() : Vector2.zero;
        BlobulatorFixtureChecks.Require(splatted && map != null, "A gel splat did not build a paint map on the test plane.");
        BlobulatorFixtureChecks.Require(painted.x > 1.9f && painted.x < 3.2f && painted.y > 1.9f && painted.y < 3.2f,
            $"One blob only painted {painted.x:F2} m x {painted.y:F2} m instead of a wide paint sphere.");
        Summary += $"Paint splat: one blob leaves a {painted.x:F2} m x {painted.y:F2} m decal on an 80 m plane (atlas {map.AtlasSize.x})\n";
    }

    private void VerifyNpc()
    {
        BlobulatorFixtureChecks.Require(m_Npc.FramesInsideForbidden == 0, $"The NPC stood inside the fence for {m_Npc.FramesInsideForbidden} frames.");
        BlobulatorFixtureChecks.Require(m_Npc.SideChanges >= 1, "The NPC never got to the other side of the fence.");
        BlobulatorFixtureChecks.Require(m_Npc.MaxCorners >= 3, $"The NPC paths never bent around the fence (at most {m_Npc.MaxCorners} corners).");
        BlobulatorFixtureChecks.Require(m_Npc.DistanceWalked > 2.0f, $"The NPC only walked {m_Npc.DistanceWalked:F2} m.");
        BlobulatorFixtureChecks.Require(m_Npc.ClosestDistance < 0.5f, $"The NPC never got closer than {m_Npc.ClosestDistance:F2} m to the orb.");
        Summary += $"NPC followed the orb: walked {m_Npc.DistanceWalked:F2} m, closest {m_Npc.ClosestDistance:F2} m, crossed sides {m_Npc.SideChanges} time(s) around the fence, paths up to {m_Npc.MaxCorners} corners, never inside the fence\n";
    }

    private void Complete()
    {
        VerifyNpc();
        BlobulatorFixtureChecks.Require(GPhys.Types.DecalSystem.PaintDecals > 20, $"The paint blobs only left {GPhys.Types.DecalSystem.PaintDecals} decals.");
        Summary += $"Paint decals: {GPhys.Types.DecalSystem.PaintDecals} projected on the surfaces the blobs touched\n";
        Summary += $"Rendered {Frames} frames at {Width}x{Height}; up to {m_MaxParticles} particles per stream, {m_MaxVertices} vertices per blob\n";
        if (m_BuildMs.Count > 0)
            Summary += $"Synchronous rebuild of the bounce stream: avg {m_BuildMs.Average():F2} ms, max {m_BuildMs.Max():F2} ms ({m_BuildMs.Count} samples)\n";
        Finish(null);
    }

    private void Finish(Exception error)
    {
        if (m_Done) return;
        m_Done = true;
        Time.captureDeltaTime = 0;
        if (m_NavMesh.valid) NavMesh.RemoveNavMeshData(m_NavMesh);
        if (m_NavMeshAgentType >= 0) NavMesh.RemoveSettings(m_NavMeshAgentType);
        Finished?.Invoke(error);
    }
}

public static class BlobulatorFixtureChecks
{
    public static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
