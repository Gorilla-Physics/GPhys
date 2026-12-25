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
public class Ep3BlobVideoDriver : MonoBehaviour
{
    public string OutputFolder;
    public int Frames = 440;
    public Action<Exception> Finished;
    public string Summary = "";

    private const int Width = 1280;
    private const int Height = 720;
    private const float Dt = 1.0f / 30.0f;
    private const int Particles = 100;
    private const float PlayerSpeed = 1.1f;
    private const float PlayerHeadHeight = 0.62f;
    private const int WalkFrame = 60;
    private const int DamageFrame = 235;
    private const int RegenerateFrame = 290;
    private const int DieFrame = 345;

    private static readonly Vector3 WallCenter = new Vector3(0, 0.22f, 0);
    private static readonly Vector3 WallSize = new Vector3(1.4f, 0.44f, 0.16f);
    private static readonly Vector3 BlobStart = new Vector3(0.25f, 0, -0.9f);
    private static readonly Vector3[] PlayerPath =
    {
        new Vector3(0.0f, 0, 0.85f), new Vector3(1.45f, 0, 0.9f), new Vector3(1.65f, 0, -0.7f),
        new Vector3(0.4f, 0, -1.55f), new Vector3(-1.2f, 0, -1.1f),
    };

    private Camera m_Camera;
    private RenderTexture m_Target;
    private Texture2D m_Readback;
    private readonly List<Object> m_Owned = new List<Object>();
    private Ep3BlobSimulation m_Blob;
    private Transform m_Player;
    private Transform m_Head;
    private NavMeshDataInstance m_NavMesh;
    private int m_Frame;
    private bool m_Done;
    private int m_PathIndex = 1;
    private Vector3 m_CameraLook;

    private float m_ClosestBeforeDamage = float.MaxValue;
    private int m_MaxCorners;
    private int m_WallViolations;
    private int m_FloorViolations;
    private int m_TouchesBeforeDamage;
    private int m_LungesBeforeDamage;
    private int m_SkinBeforeDamage;
    private int m_ShedCount;
    private float m_ExposureBefore;
    private float m_ExposureAfter;
    private int m_BrainVerticesExposed;
    private int m_SkinAfterRegrowth;
    private bool m_Melted;
    private int m_MeltedFrame = -1;
    private float m_CohesionBeforeDamage;
    private float m_CohesionAfterRegrowth;
    private readonly List<double> m_UpdateMs = new List<double>();
    private string m_Look = "";

    private void Start()
    {
        try
        {
            Directory.CreateDirectory(OutputFolder);
            foreach (var old in Directory.GetFiles(OutputFolder, "*.png")) File.Delete(old);
            Time.captureDeltaTime = Dt;
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root != gameObject) Object.Destroy(root);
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

    private Texture2D Cobblestones(int size = 512, int cells = 7)
    {
        var random = new System.Random(77);
        int count = cells * cells;
        var points = new Vector2[count];
        var tints = new float[count];
        for (int y = 0; y < cells; ++y)
            for (int x = 0; x < cells; ++x)
            {
                points[y * cells + x] = new Vector2((x + 0.15f + 0.7f * (float)random.NextDouble()) / cells, (y + 0.15f + 0.7f * (float)random.NextDouble()) / cells);
                tints[y * cells + x] = 0.8f + 0.35f * (float)random.NextDouble();
            }
        var pixels = new Color32[size * size];
        for (int py = 0; py < size; ++py)
            for (int px = 0; px < size; ++px)
            {
                var uv = new Vector2((px + 0.5f) / size, (py + 0.5f) / size);
                float d1 = float.MaxValue, d2 = float.MaxValue;
                int nearest = 0;
                for (int i = 0; i < count; ++i)
                {
                    Vector2 d = uv - points[i];
                    d.x -= Mathf.Round(d.x);
                    d.y -= Mathf.Round(d.y);
                    float dist = d.magnitude;
                    if (dist < d1) { d2 = d1; d1 = dist; nearest = i; }
                    else if (dist < d2) d2 = dist;
                }
                float edge = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.004f, 0.022f, d2 - d1));
                float dome = 1.0f - 0.35f * Mathf.Clamp01(d1 * cells * 1.4f);
                float grain = 0.93f + 0.07f * Mathf.PerlinNoise(px * 0.21f, py * 0.21f);
                var stone = new Color(0.52f, 0.5f, 0.46f) * (tints[nearest] * dome * grain);
                var mortar = new Color(0.16f, 0.15f, 0.14f);
                pixels[py * size + px] = Color.Lerp(mortar, stone, edge);
            }
        var texture = Own(new Texture2D(size, size, TextureFormat.RGBA32, true));
        texture.SetPixels32(pixels);
        texture.Apply(true);
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.anisoLevel = 8;
        return texture;
    }

    private GameObject Solid(PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material, bool collider)
    {
        var primitive = GameObject.CreatePrimitive(type);
        primitive.name = name;
        primitive.transform.position = position;
        primitive.transform.localScale = scale;
        primitive.GetComponent<Renderer>().sharedMaterial = material;
        if (!collider) Object.Destroy(primitive.GetComponent<Collider>());
        return primitive;
    }

    private void BuildScene()
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.48f);
        var sh = new SphericalHarmonicsL2();
        sh.AddAmbientLight(new Color(0.42f, 0.44f, 0.48f));
        RenderSettings.ambientProbe = sh;
        RenderSettings.skybox = null;

        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Cobblestone floor";
        floor.transform.localScale = new Vector3(0.8f, 1, 0.8f);
        var cobbles = LitMaterial(Color.white, Cobblestones(), 0.25f);
        cobbles.SetTextureScale("_BaseMap", new Vector2(5, 5));
        floor.GetComponent<Renderer>().sharedMaterial = cobbles;

        var brick = LitMaterial(new Color(0.55f, 0.42f, 0.36f), null, 0.1f);
        var concrete = LitMaterial(new Color(0.62f, 0.62f, 0.6f), null, 0.15f);
        Solid(PrimitiveType.Cube, "Back wall", new Vector3(0, 1.2f, 3.0f), new Vector3(8, 2.4f, 0.3f), brick, true);
        Solid(PrimitiveType.Cube, "Left wall", new Vector3(-3.4f, 1.2f, 0), new Vector3(0.3f, 2.4f, 8), brick, true);
        Solid(PrimitiveType.Cube, "Right wall", new Vector3(3.4f, 1.2f, 0), new Vector3(0.3f, 2.4f, 8), brick, true);
        Solid(PrimitiveType.Cube, "Front wall", new Vector3(0, 0.3f, -3.4f), new Vector3(8, 0.6f, 0.3f), brick, true);
        Solid(PrimitiveType.Cube, "Low wall", WallCenter, WallSize, concrete, true);
        Solid(PrimitiveType.Cube, "Crate", new Vector3(-1.9f, 0.3f, 1.4f), new Vector3(0.6f, 0.6f, 0.6f), LitMaterial(new Color(0.5f, 0.36f, 0.2f), null, 0.2f), true);
        Solid(PrimitiveType.Cylinder, "Barrel", new Vector3(2.3f, 0.35f, 1.6f), new Vector3(0.45f, 0.35f, 0.45f), LitMaterial(new Color(0.75f, 0.2f, 0.12f), null, 0.4f), true);

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.15f;
        sun.color = new Color(1.0f, 0.96f, 0.9f);
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50, -30, 0);

        BuildNavMesh();

        m_Player = new GameObject("Player").transform;
        m_Player.position = PlayerPath[0];
        var suit = LitMaterial(new Color(0.85f, 0.45f, 0.1f), null, 0.4f);
        var skin = LitMaterial(new Color(0.3f, 0.27f, 0.26f), null, 0.3f);
        var body = Solid(PrimitiveType.Capsule, "Body", Vector3.zero, new Vector3(0.3f, 0.24f, 0.3f), suit, false);
        body.transform.SetParent(m_Player, false);
        body.transform.localPosition = new Vector3(0, 0.26f, 0);
        var head = Solid(PrimitiveType.Sphere, "Head", Vector3.zero, Vector3.one * 0.2f, skin, false);
        head.transform.SetParent(m_Player, false);
        head.transform.localPosition = new Vector3(0, PlayerHeadHeight, 0);
        m_Head = head.transform;

        Mesh gorillaMesh = Resources.Load<Mesh>("gorilla_1");
        if (gorillaMesh != null)
        {
            var gorilla = new GameObject("GorillaSizeReference");
            gorilla.AddComponent<MeshFilter>().sharedMesh = gorillaMesh;
            gorilla.AddComponent<MeshRenderer>().sharedMaterial = LitMaterial(new Color(0.35f, 0.3f, 0.28f), null, 0.2f);
            gorilla.transform.rotation = Quaternion.Euler(-90, 180, 0);
            Bounds gb = gorillaMesh.bounds;
            Vector3 size = gb.size;
            float bottom = gorilla.transform.rotation * gb.center is var c ? (c.y - Mathf.Abs((gorilla.transform.rotation * gb.extents).y)) : 0;
            gorilla.transform.position = PlayerPath[0] + new Vector3(0.9f, -bottom, 0.4f);
            Debug.Log("[Blobulator] Gorilla reference mesh bounds " + size.ToString("F2") + " (upright height " + Mathf.Abs((gorilla.transform.rotation * gb.extents).y * 2).ToString("F2") + " m)");
        }
        else Debug.LogWarning("[Blobulator] gorilla_1 mesh missing");

        var go = new GameObject("npc_blob");
        m_Blob = go.AddComponent<Ep3BlobSimulation>();
        m_Blob.CollisionMask = ~((1 << 2) | (1 << 4));
        m_Blob.Target = m_Head;
        m_Blob.TargetHeight = PlayerHeadHeight;
        m_Blob.Spawn(BlobStart, Particles);
        m_Blob.Melted = () => { m_Melted = true; m_MeltedFrame = m_Frame; };

        m_Camera = new GameObject("Video camera").AddComponent<Camera>();
        m_Camera.tag = "MainCamera";
        m_Camera.fieldOfView = 50;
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
        m_Blob.ViewCamera = m_Camera;
        m_CameraLook = (BlobStart + PlayerPath[0]) * 0.5f;
        PlaceCamera(1);
    }

    private void BuildNavMesh()
    {
        var settings = NavMesh.GetSettingsByID(0);
        settings.agentRadius = 0.2f;
        settings.agentHeight = 0.5f;
        settings.agentClimb = 0.1f;
        settings.overrideVoxelSize = true;
        settings.voxelSize = 0.04f;
        var sources = new List<NavMeshBuildSource>
        {
            new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(6.5f, 0.1f, 6.5f), transform = Matrix4x4.Translate(new Vector3(0, -0.05f, 0)), area = 0 },
            new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = WallSize, transform = Matrix4x4.Translate(WallCenter), area = 1 },
            new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(0.6f, 0.6f, 0.6f), transform = Matrix4x4.Translate(new Vector3(-1.9f, 0.3f, 1.4f)), area = 1 },
        };
        var data = NavMeshBuilder.BuildNavMeshData(settings, sources, new Bounds(new Vector3(0, 1, 0), new Vector3(7, 3, 7)), Vector3.zero, Quaternion.identity);
        BlobulatorFixtureChecks.Require(data != null, "Could not build the blob NavMesh.");
        m_NavMesh = NavMesh.AddNavMeshData(data);
        BlobulatorFixtureChecks.Require(m_NavMesh.valid, "Could not add the blob NavMesh.");
    }

    private void PlaceCamera(float blend)
    {
        Vector3 focus = (m_Blob.CenterMeters + m_Player.position) * 0.5f;
        focus.y = 0.1f;
        m_CameraLook = Vector3.Lerp(m_CameraLook, focus, blend);
        m_Camera.transform.position = m_CameraLook + new Vector3(0.3f, 2.1f, -2.4f);
        m_Camera.transform.LookAt(m_CameraLook);
    }

    private void Update()
    {
        if (m_Done || m_Camera == null) return;
        try
        {
            MovePlayer();
            if (m_Frame == DamageFrame) Damage();
            if (m_Frame == RegenerateFrame) Regenerate();
            if (m_Frame == DieFrame) m_Blob.Die();
        }
        catch (Exception e)
        {
            Finish(e);
        }
    }

    private void MovePlayer()
    {
        if (m_Frame < WalkFrame || m_PathIndex >= PlayerPath.Length) return;
        Vector3 target = PlayerPath[m_PathIndex];
        Vector3 to = target - m_Player.position;
        float step = PlayerSpeed * Dt;
        if (to.magnitude <= step)
        {
            m_Player.position = target;
            m_PathIndex++;
        }
        else
        {
            m_Player.position += to.normalized * step;
            m_Player.rotation = Quaternion.LookRotation(to.normalized);
        }
    }

    private void Damage()
    {
        m_SkinBeforeDamage = m_Blob.LiveSkinCount;
        m_ExposureBefore = m_Blob.BrainExposure;
        m_TouchesBeforeDamage = m_Blob.TouchCount;
        m_LungesBeforeDamage = m_Blob.LungeCount;
        m_CohesionBeforeDamage = Cohesion();
        Vector3 center = m_Blob.CenterMeters;
        Vector3 hit = center + (m_Camera.transform.position - center).normalized * 0.2f;
        m_ShedCount = m_Blob.Shed(Mathf.RoundToInt(m_SkinBeforeDamage * 0.7f), hit, center - m_Camera.transform.position);
        m_ExposureAfter = m_Blob.BrainExposure;
    }

    private void Regenerate()
    {
        BlobulatorFixtureChecks.Require(m_Blob.TotalParticleCount == m_Blob.LiveParticleCount,
            $"{m_Blob.TotalParticleCount - m_Blob.LiveParticleCount} shed particles were never removed.");
        m_BrainVerticesExposed = m_Blob.BrainRenderer.SurfaceMesh.vertexCount;
        m_Blob.Regenerate(m_SkinBeforeDamage - m_Blob.LiveSkinCount);
    }

    private float Cohesion()
    {
        int live = 0, near = 0;
        Vector3 center = m_Blob.CenterMeters;
        for (int i = 0; i < m_Blob.TotalParticleCount; ++i)
        {
            if (!m_Blob.IsParticleAlive(i)) continue;
            live++;
            if ((m_Blob.GetParticlePositionMeters(i) - center).magnitude < 1.0f) near++;
        }
        return live > 0 ? (float)near / live : 0;
    }

    private void Measure()
    {
        float radius = SourceUnits.ToMeters(m_Blob.ParticleRadius);
        var wall = new Bounds(WallCenter, WallSize - Vector3.one * radius);
        for (int i = 0; i < m_Blob.TotalParticleCount; ++i)
        {
            Vector3 p = m_Blob.GetParticlePositionMeters(i);
            if (wall.Contains(p)) m_WallViolations++;
            if (p.y < radius * 0.5f) m_FloorViolations++;
        }
        if (m_Frame < DamageFrame)
        {
            Vector3 center = m_Blob.CenterMeters;
            Vector3 player = m_Player.position;
            center.y = player.y = 0;
            m_ClosestBeforeDamage = Mathf.Min(m_ClosestBeforeDamage, Vector3.Distance(center, player));
            m_MaxCorners = Math.Max(m_MaxCorners, m_Blob.CornerCount);
        }
        if (m_Frame % 10 == 0)
            Debug.Log($"[Ep3Blob] frame {m_Frame}: center {m_Blob.CenterMeters:F2} size {m_Blob.BoundsMeters.size:F2} live {m_Blob.LiveParticleCount} " +
                      $"contact {m_Blob.ContactingParticles} state {m_Blob.StalkState} dist {m_Blob.DistanceToTarget:F0} corners {m_Blob.CornerCount} " +
                      $"touches {m_Blob.TouchCount} ms {m_Blob.LastUpdateMilliseconds:F2} skinVerts {m_Blob.SkinRenderer.SurfaceMesh.vertexCount} " +
                      $"arms {m_Blob.ArmSegmentCount} pulses {m_Blob.PulseCount} glow {m_Blob.BrainGlow:F2}");
        if (!m_Blob.IsDead) m_MaxArmSegments = Math.Max(m_MaxArmSegments, m_Blob.ArmSegmentCount);
        if (m_Frame > 5 && !m_Blob.IsDead) m_UpdateMs.Add(m_Blob.LastUpdateMilliseconds);
        if (m_Frame == DieFrame - 1)
        {
            m_SkinAfterRegrowth = m_Blob.LiveSkinCount;
            m_CohesionAfterRegrowth = Cohesion();
        }
    }

    private void LateUpdate()
    {
        if (m_Done || m_Camera == null) return;
        try
        {
            Measure();
            PlaceCamera(0.06f);
            RenderFrame(Path.Combine(OutputFolder, $"frame_{m_Frame:D4}.png"));
            if (m_Frame == 200) VerifyLook("ep3blob-look.png", false);
            if (m_Frame == DamageFrame + 20) VerifyLook("ep3blob-brain.png", true);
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

    private int m_MaxArmSegments;

    private void VerifyLook(string still, bool exposed)
    {
        var armRenderer = m_Blob.ArmRenderer;
        BlobulatorFixtureChecks.Require(armRenderer != null && Ep3BlobMaterial.IsEp3BlobArmShader(armRenderer.sharedMaterial.shader), "The blob has no arms on GPhys/Ep3BlobArm.");
        BlobulatorFixtureChecks.Require(armRenderer.gameObject.layer == 0, "The arms must be on a captured layer.");
        BlobulatorFixtureChecks.Require(m_Blob.ArmSegmentCount > 10, $"The blob only has {m_Blob.ArmSegmentCount} arm segments at frame {m_Frame}.");
        var skinRenderer = m_Blob.SkinRenderer;
        var brainRenderer = m_Blob.BrainRenderer;
        BlobulatorFixtureChecks.Require(skinRenderer.SurfaceMesh.vertexCount > 0, $"The blob skin has no surface at frame {m_Frame}.");
        BlobulatorFixtureChecks.Require(brainRenderer.SurfaceMesh.vertexCount > 0, $"The blob brain has no surface at frame {m_Frame}.");
        BlobulatorFixtureChecks.Require(skinRenderer.SurfaceObject.layer == 4 && brainRenderer.SurfaceObject.layer == 0,
            "The skin must be on layer 4 and the brain on a captured layer.");
        var displacement = skinRenderer.SurfaceObject.GetComponent<VisualDisplacement>();
        BlobulatorFixtureChecks.Require(displacement != null && displacement.isActiveAndEnabled, "The blob skin has no active VisualDisplacement.");
        BlobulatorFixtureChecks.Require(brainRenderer.SurfaceObject.GetComponent<VisualDisplacement>() == null, "The brain must not capture the screen.");
        BlobulatorFixtureChecks.Require(Ep3BlobMaterial.IsEp3BlobShader(skinRenderer.SurfaceMaterial.shader), "The skin is not using GPhys/Ep3Blob.");

        RenderFrame(Path.Combine(OutputFolder, "..", still));
        var with = m_Readback.GetPixels32();
        skinRenderer.SurfaceObject.SetActive(false);
        brainRenderer.SurfaceObject.SetActive(false);
        armRenderer.gameObject.SetActive(false);
        RenderFrame(null);
        var without = m_Readback.GetPixels32();
        skinRenderer.SurfaceObject.SetActive(true);
        brainRenderer.SurfaceObject.SetActive(true);
        armRenderer.gameObject.SetActive(true);
        int changed = 0, pink = 0;
        double r = 0, g = 0, b = 0;
        for (int i = 0; i < with.Length; ++i)
        {
            int d = Math.Abs(with[i].r - without[i].r) + Math.Abs(with[i].g - without[i].g) + Math.Abs(with[i].b - without[i].b);
            if (d <= 24) continue;
            changed++;
            r += with[i].r; g += with[i].g; b += with[i].b;
            if (with[i].r > with[i].g + 18 && with[i].r > with[i].b + 8) pink++;
        }
        BlobulatorFixtureChecks.Require(changed > 3000, $"The blob only changed {changed} pixels at frame {m_Frame}.");
        r /= changed; g /= changed; b /= changed;
        string label = exposed ? "exposed" : "covered";
        m_Look += $"{label}: {changed} px, mean rgb ({r:F0}, {g:F0}, {b:F0}), {pink} pink px; ";
        if (!exposed)
        {
            BlobulatorFixtureChecks.Require(r > 110 && g > 110 && b > 105 && Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) < 45, $"The skin is not milky white: mean rgb ({r:F0}, {g:F0}, {b:F0}).");
            BlobulatorFixtureChecks.Require(pink > 40, $"The brain does not show through the skin ({pink} pink pixels).");
        }
        else
        {
            BlobulatorFixtureChecks.Require(pink > 400, $"The exposed brain is not visible ({pink} pink pixels).");
        }
    }

    private void Complete()
    {
        double radius = SourceUnits.ToMeters(m_Blob.ParticleRadius);
        BlobulatorFixtureChecks.Require(m_FloorViolations == 0, $"Blob particles sank into the floor {m_FloorViolations} times.");
        BlobulatorFixtureChecks.Require(m_WallViolations == 0, $"Blob particles went through the low wall {m_WallViolations} times.");
        BlobulatorFixtureChecks.Require(m_MaxCorners >= 3, $"The stalk path never bent around the wall (at most {m_MaxCorners} corners).");
        BlobulatorFixtureChecks.Require(m_ClosestBeforeDamage < 0.45f, $"The blob never caught the player (closest {m_ClosestBeforeDamage:F2} m).");
        BlobulatorFixtureChecks.Require(m_TouchesBeforeDamage >= 3, $"The blob only touched the player {m_TouchesBeforeDamage} times.");
        BlobulatorFixtureChecks.Require(m_LungesBeforeDamage >= 1, "The blob never lunged.");
        BlobulatorFixtureChecks.Require(m_CohesionBeforeDamage > 0.85f, $"The blob fell apart: {m_CohesionBeforeDamage:P0} of it within 0.6 m of its center.");
        BlobulatorFixtureChecks.Require(m_ShedCount == Mathf.RoundToInt(m_SkinBeforeDamage * 0.7f), $"Only {m_ShedCount} particles were shed.");
        BlobulatorFixtureChecks.Require(m_ExposureAfter > m_ExposureBefore * 2, $"Brain exposure only went from {m_ExposureBefore:F2} to {m_ExposureAfter:F2}.");
        BlobulatorFixtureChecks.Require(m_BrainVerticesExposed > 0, "The exposed brain has no surface.");
        BlobulatorFixtureChecks.Require(m_SkinAfterRegrowth == m_SkinBeforeDamage, $"The skin regrew to {m_SkinAfterRegrowth} particles, expected {m_SkinBeforeDamage}.");
        BlobulatorFixtureChecks.Require(m_CohesionAfterRegrowth > 0.85f, $"The regrown blob is scattered: {m_CohesionAfterRegrowth:P0} of it within 0.6 m of its center.");
        BlobulatorFixtureChecks.Require(m_Melted, "The blob never finished melting.");
        BlobulatorFixtureChecks.Require(m_MaxArmSegments >= Particles / 2, $"The armature only reached {m_MaxArmSegments} segments.");
        BlobulatorFixtureChecks.Require(m_Blob == null || m_Blob.PulseCount >= 5, "The arms never pulsed.");
        BlobulatorFixtureChecks.Require(m_Blob == null || m_Blob.MaxBrainGlow > 0.1f, "No arm pulse ever made the brain glow.");
        Summary += $"Ep3 blob ({Particles} particles, radius {radius:F3} m): caught the player at {m_ClosestBeforeDamage:F2} m after pathing around the wall " +
                   $"(paths up to {m_MaxCorners} corners), {m_TouchesBeforeDamage} touches (acid damage events), {m_LungesBeforeDamage} lunges, " +
                   $"{m_CohesionBeforeDamage:P0} cohesive, never in the wall or the floor\n";
        Summary += $"Ep3 blob damage: shed {m_ShedCount} of {m_SkinBeforeDamage} skin particles, brain exposure {m_ExposureBefore:F2} -> {m_ExposureAfter:F2}, " +
                   $"regrew to {m_SkinAfterRegrowth} ({m_CohesionAfterRegrowth:P0} cohesive), melted {(m_MeltedFrame - DieFrame) * Dt:F1}s after dying\n";
        Summary += $"Ep3 blob look: {m_Look}\n";
        if (m_Blob != null)
            Summary += $"Ep3 blob arms: up to {m_MaxArmSegments} segments, {m_Blob.PulseCount} pulses, brain glow up to {m_Blob.MaxBrainGlow:F2}\n";
        if (m_UpdateMs.Count > 0)
            Summary += $"Ep3 blob update (3 physics steps + blobulator feed): avg {m_UpdateMs.Average():F2} ms, max {m_UpdateMs.Max():F2} ms\n";
        Finish(null);
    }

    private void Finish(Exception error)
    {
        if (m_Done) return;
        m_Done = true;
        Time.captureDeltaTime = 0;
        if (m_NavMesh.valid) NavMesh.RemoveNavMeshData(m_NavMesh);
        Finished?.Invoke(error);
    }
}
