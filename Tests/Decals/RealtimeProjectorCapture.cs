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
using Object = UnityEngine.Object;
using Surface = GPhys.Types.ImpactSoundManager.SurfaceType;

[InitializeOnLoad]
public static class RealtimeProjectorCaptureSetup
{
    internal const string Result = "realtime-decal-result.txt";
    private const string Pending = "RealtimeProjectorCapture";

    static RealtimeProjectorCaptureSetup()
    {
        if (SessionState.GetBool(Pending, false)) EditorApplication.update += Monitor;
    }

    public static void Run()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/TestPipeline.asset");
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var fixture = new GameObject("Realtime projector tests").AddComponent<RealtimeProjectorCapture>();
        fixture.Record = Array.IndexOf(Environment.GetCommandLineArgs(), "-recordDecalSuite") >= 0;
        EditorSceneManager.SaveScene(scene, "Assets/RealtimeProjectorCapture.unity");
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

public sealed class RealtimeProjectorCapture : MonoBehaviour
{
    public bool Record;
    private const int Width = 960, Height = 540, Fps = 30;
    private const string Folder = "decal-suite-frames";
    private Camera view;
    private RenderTexture target;
    private Texture2D pixels;
    private Material backing;
    private int frame;

    private void Start()
    {
        Application.logMessageReceived += OnLog;
        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 0;
        Time.captureFramerate = Fps;
        var camera = new GameObject("Decal test camera");
        view = camera.AddComponent<Camera>();
        view.enabled = false;
        view.orthographic = true;
        view.orthographicSize = .8f;
        view.aspect = (float)Width / Height;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = new Color(.055f, .085f, .13f);
        view.nearClipPlane = .018f;
        view.farClipPlane = 36f;
        target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        backing = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(.25f, .29f, .35f) };
        var key = new GameObject("Key light").AddComponent<Light>();
        key.type = LightType.Directional;
        key.intensity = 1.1f;
        key.transform.rotation = Quaternion.Euler(31f, 154f, 0f);
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        Look(new Vector3(0f, 0f, 3f), Vector3.zero, .7f);
        var front = Panel("Front surface", new Vector3(-.55f, 0f, 0f), new Vector3(1.04f, .98f, .1f));
        var rear = Panel("Second surface", new Vector3(.54f, 0f, -.27f), new Vector3(1.04f, .98f, .1f));
        var beyond = Panel("Beyond projection depth", new Vector3(.54f, -.58f, -.7f), new Vector3(1.04f, .42f, .1f));
        Vector3 frontPoint = front.transform.position + Vector3.forward * .05f;
        Vector3 rearPoint = rear.transform.position + Vector3.forward * .05f;
        Vector3 farPoint = beyond.transform.position + Vector3.forward * .05f;
        var source = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = Color.black };
        source.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        source.EnableKeyword("_EMISSION");
        var projector = RealtimeDecalProjector.Create(source, new Vector3(0f, 0f, .3f), Quaternion.LookRotation(Vector3.back),
            new Vector2(2.1f, 1.35f), .65f);

        Physics.SyncTransforms();
        source.SetColor("_EmissionColor", Color.red);
        Read();
        Color red = Sample(frontPoint), rearRed = Sample(rearPoint), outside = Sample(farPoint);
        Debug.Log($"REALTIME_SAMPLE front={red} rear={rearRed} beyond={outside}");
        Require(IsRed(red) && IsRed(rearRed) && !IsRed(outside), "The material did not reach both in-range surfaces at the intended depth.");
        var mesh = front.GetComponentInChildren<RealtimeDecalMesh>().GetComponent<MeshFilter>().sharedMesh;

        source.SetColor("_EmissionColor", Color.green);
        Read();
        Require(IsGreen(Sample(frontPoint)), "The original material did not refresh within the same frame.");
        yield return null;
        source.SetColor("_EmissionColor", Color.blue);
        source.EnableKeyword("_EMISSION");
        Read();
        Color blue = Sample(frontPoint);
        Require(blue.b > .75f && blue.r < .25f, $"The material did not refresh before the next render. Sample={blue}.");

        var direct = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        direct.SetPixel(0, 0, new Color(1f, 0f, 0f, .5f));
        direct.Apply();
        var transparent = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { mainTexture = direct };
        transparent.SetFloat("_Surface", 1f);
        transparent.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        transparent.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        transparent.SetFloat("_ZWrite", 0f);
        transparent.SetOverrideTag("RenderType", "Transparent");
        transparent.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        transparent.renderQueue = (int)RenderQueue.Transparent;
        projector.Material = transparent;
        projector.Refresh();
        Read();
        Color mixed = Sample(frontPoint);
        Require(mixed.r > .45f && mixed.r < .88f && mixed.g > .07f, "The direct texture did not blend straight alpha.");

        Require(front.GetComponentInChildren<RealtimeDecalMesh>().GetComponent<MeshFilter>().sharedMesh == mesh,
            "An unchanged receiver allocated a replacement mesh.");
        projector.Material = source;
        projector.transform.position += Vector3.right * 1.1f;
        projector.Refresh();
        Read();
        Require(Sample(frontPoint).b < .5f && Sample(rearPoint).b > .75f, "Moving the projector left a stale stamp.");
        projector.transform.position -= Vector3.right * 1.1f;
        var hiddenPanel = Panel("Offscreen surface", new Vector3(50f, 0f, 0f), Vector3.one);
        var hiddenProjector = RealtimeDecalProjector.Create(source, hiddenPanel.transform.position + Vector3.forward,
            Quaternion.LookRotation(Vector3.back), Vector2.one, 2f);
        Physics.SyncTransforms();
        Read();
        Require(hiddenPanel.GetComponentInChildren<RealtimeDecalMesh>() == null, "An offscreen projector built geometry.");
        Destroy(hiddenProjector.gameObject);
        Destroy(hiddenPanel);

        var sourceQuad = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        sourceQuad.SetTexture("_BaseMap", Pattern());
        projector.Material = sourceQuad;
        projector.Refresh();
        Read();
        Color leftColor = Sample(frontPoint), rightColor = Sample(rearPoint);
        Require(leftColor.b > .75f && leftColor.r < .30f && rightColor.r > .75f && rightColor.b < .40f,
            $"An asymmetric material texture did not keep its orientation. Left={leftColor} right={rightColor}.");
        MeasureUpdates(projector);
        VerifyLiveSkin(sourceQuad);
        yield return VerifyColdSource(sourceQuad);
        Debug.Log("REALTIME_PROJECTOR_PASS URP lit material, transparent texture, orientation, depth, unreadable static and skinned meshes, same-frame updates, and offscreen culling");

        if (Record)
        {
            Directory.CreateDirectory(Folder);
            for (int i = 0; i < 150; i++)
            {
                float t = i / (float)Fps;
                float sway = Mathf.Sin(t * 1.3f);
                projector.transform.position = new Vector3(sway * .22f, Mathf.Sin(t * 1.6f) * .10f, .32f);
                projector.transform.rotation = Quaternion.LookRotation(new Vector3(sway * .10f, 0f, -1f));
                projector.Depth = t < 2.5f ? .67f : 1.19f;
                sourceQuad.SetTextureOffset("_BaseMap", new Vector2(Mathf.Sin(t * 1.55f) * .17f, 0f));
                sourceQuad.SetColor("_BaseColor", Color.Lerp(new Color(.64f, 1f, .92f), new Color(1f, .78f, .95f), .5f + .5f * sway));
                rear.transform.position += Vector3.up * (.0015f * sway);
                Look(new Vector3(1.05f - .37f * t, .42f, 3.4f), new Vector3(0f, -.12f, -.08f), .78f);
                SaveFrame();
                yield return null;
            }
        }
        Destroy(projector.gameObject);
        Destroy(front);
        Destroy(rear);
        Destroy(beyond);
        yield return null;
        if (Record) yield return RecordExisting();
        Debug.Log($"DECAL_SUITE_FRAMES {frame}");
        File.WriteAllText(RealtimeProjectorCaptureSetup.Result, "PASS");
    }

    private static void MeasureUpdates(RealtimeDecalProjector projector)
    {
        var origin = projector.transform.position;
        var durations = new double[100];
        projector.Refresh();
        for (int i = 0; i < durations.Length; i++)
        {
            projector.transform.position = origin + Vector3.right * (i % 2 == 0 ? .011f : -.011f);
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            projector.Refresh();
            durations[i] = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000d / System.Diagnostics.Stopwatch.Frequency;
        }
        projector.transform.position = origin;
        projector.Refresh();
        Array.Sort(durations);
        Debug.Log($"REALTIME_PROJECTOR_CPU two moving intersections median={durations[50]:F3}ms p95={durations[94]:F3}ms");
    }

    private IEnumerator VerifyColdSource(Material material)
    {
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.transform.position = Vector3.right * 7f;
        sphere.GetComponent<Renderer>().sharedMaterial = backing;
        var filter = sphere.GetComponent<MeshFilter>();
        var mesh = Instantiate(filter.sharedMesh);
        mesh.UploadMeshData(true);
        filter.sharedMesh = mesh;
        Require(!mesh.isReadable, "The live GPU-readback fixture needs Read/Write off.");
        RealtimeDecalProjector.Prewarm(mesh);
        var projector = RealtimeDecalProjector.Create(material, sphere.transform.position + Vector3.forward * .8f,
            Quaternion.LookRotation(Vector3.back), new Vector2(.61f, .61f), .65f);
        Look(sphere.transform.position + Vector3.forward * 3f, sphere.transform.position, .75f);
        Physics.SyncTransforms();
        for (int i = 0; i < 120 && sphere.GetComponentInChildren<RealtimeDecalMesh>() == null; i++)
        {
            RenderPipeline.SubmitRenderRequest(view, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            yield return null;
        }
        Require(sphere.GetComponentInChildren<RealtimeDecalMesh>() != null, "The realtime projector missed the cached GPU mesh.");
        Destroy(projector.gameObject);
        Destroy(sphere);
        Destroy(mesh);
        yield return null;
        Look(new Vector3(0f, 0f, 3f), Vector3.zero, .7f);
    }

    private void VerifyLiveSkin(Material source)
    {
        var primitive = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var mesh = Instantiate(primitive.GetComponent<MeshFilter>().sharedMesh);
        primitive.SetActive(false);
        Destroy(primitive);
        var rig = new GameObject("Live projector skinned sphere", typeof(SkinnedMeshRenderer), typeof(SphereCollider));
        rig.transform.position = Vector3.right * 7f;
        var bone = new GameObject("Skin joint").transform;
        bone.SetParent(rig.transform, false);
        var weights = new BoneWeight[mesh.vertexCount];
        Array.Fill(weights, new BoneWeight { boneIndex0 = 0, weight0 = 1f });
        mesh.bindposes = new[] { Matrix4x4.identity };
        mesh.boneWeights = weights;
        mesh.UploadMeshData(true);
        var skin = rig.GetComponent<SkinnedMeshRenderer>();
        skin.rootBone = bone;
        skin.bones = new[] { bone };
        skin.sharedMesh = mesh;
        skin.sharedMaterial = backing;
        skin.updateWhenOffscreen = true;
        Look(rig.transform.position + Vector3.forward * 3f, rig.transform.position, .75f);
        var projector = RealtimeDecalProjector.Create(source, rig.transform.position + Vector3.forward * .8f,
            Quaternion.LookRotation(Vector3.back), new Vector2(.61f, .61f), .65f);
        Physics.SyncTransforms();
        Read();
        var piece = rig.GetComponentInChildren<RealtimeDecalMesh>();
        Require(piece != null && !mesh.isReadable, "The live projector did not reach the unreadable skinned receiver.");
        var generated = piece.GetComponent<MeshFilter>().sharedMesh;
        float initialTop = generated.bounds.max.y;
        bone.localPosition = Vector3.down * .34f;
        projector.Refresh();
        Read();
        Require(piece.GetComponent<Renderer>().enabled && generated.bounds.max.y < initialTop - .025f,
            "A bone moved but the live geometry did not change before this render.");
        Look(new Vector3(0f, 0f, 3f), Vector3.zero, .7f);
        Destroy(projector.gameObject);
        Destroy(rig);
        Destroy(mesh);
    }

    private IEnumerator RecordExisting()
    {
        yield return RecordUnreadableMesh();
        yield return RecordSurfaceHits();
        yield return RecordReplacement();
        yield return RecordDepth();
        yield return RecordBlood();
    }

    private IEnumerator RecordUnreadableMesh()
    {
        var left = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var right = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        left.transform.position = Vector3.left * .56f;
        right.transform.position = Vector3.right * .56f;
        right.transform.localScale = new Vector3(-.91f, .9f, 1.12f);
        var mesh = Instantiate(left.GetComponent<MeshFilter>().sharedMesh);
        mesh.UploadMeshData(true);
        Require(!mesh.isReadable, "The sphere fixture must have Read/Write off.");
        foreach (var sphere in new[] { left, right })
        {
            sphere.GetComponent<MeshFilter>().sharedMesh = mesh;
            sphere.GetComponent<Renderer>().sharedMaterial = Lit(new Color(.64f, .72f, .79f));
        }
        Physics.SyncTransforms();
        GameObject mark = null, mirror = null;
        for (int i = 0; i < 120; i++)
        {
            if (i == 18) mark = DecalSystem.Project(Hit(left, left.transform.position), Decal("blood4.png"), size: .56f, lifetime: 0f);
            if (i == 31) mirror = DecalSystem.Project(Hit(right, right.transform.position), Decal("blood2.png"), size: .49f, lifetime: 0f);
            if (i > 44)
            {
                float t = Mathf.Clamp01((i - 44) / 62f);
                left.transform.rotation = Quaternion.Euler(0f, t * -34f, 0f);
                right.transform.rotation = Quaternion.Euler(0f, t * 29f, 12f * t);
            }
            Look(new Vector3(Mathf.Sin(i * .013f) * .37f, .25f, 3.5f), Vector3.zero, .66f);
            SaveFrame();
            yield return null;
        }
        Require(Marked(left, mark) && Marked(right, mirror), "The unreadable or mirrored sphere missed its decal.");
        Destroy(left);
        Destroy(right);
        yield return null;
    }

    private IEnumerator RecordSurfaceHits()
    {
        var types = new[] { Surface.Wood, Surface.Metal, Surface.Concrete, Surface.Glass };
        var colors = new[] { new Color(.65f, .44f, .25f), new Color(.69f, .75f, .79f),
            new Color(.75f, .72f, .66f), new Color(.50f, .78f, .86f) };
        var panels = new GameObject[types.Length];
        for (int i = 0; i < panels.Length; i++)
            panels[i] = Panel(types[i].ToString(), new Vector3((i - 1.5f) * .45f, 0f, 0f),
                new Vector3(.41f, .58f, .08f), Unlit(colors[i]));
        Physics.SyncTransforms();
        for (int i = 0; i < 150; i++)
        {
            for (int j = 0; j < panels.Length; j++)
            {
                if (i != 16 + j * 14 && i != 80 + j * 7) continue;
                Vector3 point = panels[j].transform.position + new Vector3(i < 80 ? -.055f : .055f, i < 80 ? .055f : -.035f, 0f);
                var hit = Hit(panels[j], point);
                DecalSystem.CreateBulletHole(hit.collider, hit.point, hit.normal, surface: types[j]);
            }
            Look(new Vector3(-.28f + i * .0045f, .23f, 3.1f), Vector3.zero, .58f);
            SaveFrame();
            yield return null;
        }
        foreach (var panel in panels)
        {
            Require(panel.GetComponentInChildren<DecalPiece>() != null, "Missing surface-specific decal on " + panel.name);
            Destroy(panel);
        }
        yield return null;
    }

    private IEnumerator RecordReplacement()
    {
        var surface = Unlit(new Color(.68f, .75f, .78f));
        var left = Panel("Left receiver", Vector3.left * .404f, new Vector3(.8f, .81f, .09f), surface);
        var right = Panel("Right receiver", Vector3.right * .404f, new Vector3(.8f, .81f, .09f), surface);
        Physics.SyncTransforms();
        GameObject old = null, newest = null;
        for (int i = 0; i < 120; i++)
        {
            if (i == 14) old = DecalSystem.Project(Hit(left, Vector3.left * .095f), Decal("blood1.png"), size: .66f, lifetime: 0f);
            if (i == 26)
            {
                var hit = Hit(right, new Vector3(.19f, -.025f, 0f));
                DecalSystem.CreateBulletHole(hit.collider, hit.point, hit.normal, surface: Surface.Metal);
            }
            if (i == 63) newest = DecalSystem.Project(Hit(right, Vector3.right * .06f), Decal("blood8.png"), size: .69f, lifetime: 0f);
            Look(new Vector3(-.82f + i * .012f, .16f, 3.25f), Vector3.zero, .60f);
            SaveFrame();
            yield return null;
        }
        Require(old == null && Marked(left, newest) && Marked(right, newest) &&
            right.GetComponentsInChildren<DecalPiece>().Length >= 2, "The grouped cross-object replacement did not preserve the bullet mark.");
        Destroy(left);
        Destroy(right);
        yield return null;
    }

    private IEnumerator RecordDepth()
    {
        var surface = Unlit(new Color(.42f, .49f, .59f));
        var left = Panel("Impact plane", new Vector3(-.62f, 0f, 0f), new Vector3(.59f, .83f, .09f), surface);
        var mid = Panel("0.16 m behind", new Vector3(0f, 0f, -.16f), new Vector3(.59f, .83f, .09f), surface);
        var far = Panel("0.46 m behind", new Vector3(.62f, 0f, -.46f), new Vector3(.59f, .83f, .09f), surface);
        var mask = Unlit(Color.white);
        mask.SetTexture("_BaseMap", Pattern());
        Physics.SyncTransforms();
        var hit = Hit(left, left.transform.position);
        var center = new Vector3(0f, 0f, hit.point.z);
        var receiver = left.GetComponent<Collider>();
        GameObject marks = null;
        for (int i = 0; i < 150; i++)
        {
            if (i == 16)
            {
                marks = DecalSystem.Project(receiver, center, hit.normal, mask, new Vector2(1.77f, .50f), lifetime: 0f, depth: .50f);
                Require(Marked(left, marks) && Marked(mid, marks) && !Marked(far, marks), "The shallow decal reached the far layer.");
            }
            if (i == 73) Destroy(marks);
            if (i == 74)
            {
                marks = DecalSystem.Project(receiver, center, hit.normal, mask, new Vector2(1.77f, .50f), lifetime: 0f, depth: 1.10f);
                Require(Marked(left, marks) && Marked(mid, marks) && Marked(far, marks), "The deeper decal missed a receiver.");
            }
            Look(new Vector3(-.27f + i * .0085f, .47f, 3.25f), new Vector3(0f, 0f, -.16f), .66f);
            SaveFrame();
            yield return null;
        }
        Destroy(left);
        Destroy(mid);
        Destroy(far);
        yield return null;
    }

    private IEnumerator RecordBlood()
    {
        var back = Panel("Blood splatter receiver", new Vector3(0f, 0f, -.45f), new Vector3(1.72f, .91f, .08f),
            Unlit(new Color(.66f, .73f, .76f)));
        var flesh = Panel("Human hitbox", new Vector3(-.36f, .10f, 0f), new Vector3(.29f, .34f, .10f),
            Unlit(new Color(.71f, .58f, .47f)));
        var alien = Panel("Alien hitbox", new Vector3(.36f, .10f, 0f), new Vector3(.29f, .34f, .10f),
            Unlit(new Color(.54f, .65f, .38f)));
        flesh.AddComponent<BulletTestNpc>().blood = Color.red;
        var species = alien.AddComponent<BulletTestNpc>();
        species.species = "Xen-AntlionSpecies";
        species.blood = new Color(.66f, 1f, .07f);
        Physics.SyncTransforms();
        for (int i = 0; i < 120; i++)
        {
            if (i == 19 || i == 50)
            {
                var panel = i == 19 ? flesh : alien;
                var hit = Hit(panel, panel.transform.position);
                DecalSystem.CreateBulletHole(hit, new Vector3(i == 19 ? -.34f : .34f, -.43f, -1f));
            }
            Look(new Vector3(1.12f - i * .010f, .57f, 3.5f), new Vector3(0f, 0f, -.28f), .66f);
            SaveFrame();
            yield return null;
        }
        Require(flesh.GetComponentInChildren<DecalPiece>() != null && alien.GetComponentInChildren<DecalPiece>() != null &&
            back.GetComponentsInChildren<DecalPiece>().Length >= 2, "The NPC or rear blood stamps were missing.");
        Destroy(back);
        Destroy(flesh);
        Destroy(alien);
        yield return null;
    }

    private static bool Marked(GameObject panel, GameObject owner)
    {
        if (owner == null) return false;
        foreach (var piece in panel.GetComponentsInChildren<DecalPiece>())
            if (piece.Owner.gameObject == owner) return true;
        return false;
    }

    private static RaycastHit Hit(GameObject panel, Vector3 position)
    {
        Require(panel.GetComponent<Collider>().Raycast(new Ray(position + Vector3.forward * 3f, Vector3.back), out var hit, 6f),
            "Capture ray missed " + panel.name);
        return hit;
    }

    private static Texture2D Decal(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(BulletDecals.TextureRoot + name);
    private static Material Lit(Color color) => new(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
    private static Material Unlit(Color color) => new(Shader.Find("Universal Render Pipeline/Unlit")) { color = color };

    private Texture2D Pattern()
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
        var rows = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            bool warm = x > size / 2;
            float band = ((x + y * 2) % 29) < 4 ? .65f : 1f;
            Color color = warm ? new Color(1f, .83f, .24f) : new Color(.18f, .83f, 1f);
            rows[y * size + x] = new Color(color.r * band, color.g * band, color.b * band, 1f);
        }
        texture.SetPixels32(rows);
        texture.Apply(false, true);
        return texture;
    }

    private GameObject Panel(string name, Vector3 center, Vector3 size, Material material = null)
    {
        var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = name;
        panel.transform.position = center;
        panel.transform.localScale = size;
        panel.GetComponent<Renderer>().sharedMaterial = material != null ? material : backing;
        return panel;
    }

    private void Look(Vector3 position, Vector3 center, float size)
    {
        view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(center - position));
        view.orthographicSize = size;
    }

    private void Read()
    {
        RenderPipeline.SubmitRenderRequest(view, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
        RenderTexture.active = previous;
    }

    private Color Sample(Vector3 position)
    {
        Vector3 uv = view.WorldToViewportPoint(position);
        return pixels.GetPixel(Mathf.Clamp((int)(uv.x * Width), 0, Width - 1), Mathf.Clamp((int)(uv.y * Height), 0, Height - 1));
    }

    private void SaveFrame()
    {
        Read();
        File.WriteAllBytes(Path.Combine(Folder, $"frame-{frame++:D5}.jpg"), pixels.EncodeToJPG(92));
    }

    private static bool IsRed(Color color) => color.r > .75f && color.g < .25f && color.b < .25f;
    private static bool IsGreen(Color color) => color.g > .75f && color.r < .25f && color.b < .25f;

    private void OnLog(string message, string stack, LogType type)
    {
        if (type is LogType.Exception or LogType.Assert)
            File.WriteAllText(RealtimeProjectorCaptureSetup.Result, "FAIL " + message + "\n" + stack);
    }

    private static void Require(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }
}
#endif
