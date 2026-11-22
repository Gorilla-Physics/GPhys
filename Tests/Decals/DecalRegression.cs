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
using System.Collections;
using System.IO;
using System.Linq;
using GPhys.Types;
using GPhys.Types.Patches;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using SurfaceType = GPhys.Types.ImpactSoundManager.SurfaceType;

internal static class DecalFixtureAssets
{
    internal static T PrecacheAsset<T>(string name) where T : UnityEngine.Object => Resources.Load<T>(name);
}

[DefaultExecutionOrder(100)]
public sealed class DecalRegression : MonoBehaviour
{
    public Mesh importedSphere;
    public Material decalMaterial;
    public Material surfaceMaterial;
    private const float Radius = .5f;
    private string resultPath;
    private string currentCase;
    private int passed;

    void Start()
    {
        string[] args = Environment.GetCommandLineArgs();
        int argument = Array.IndexOf(args, "-decalTestResult");
        resultPath = args[argument + 1];
        Application.logMessageReceived += LogFailure;
        StartCoroutine(Run());
    }

    void LogFailure(string condition, string trace, LogType type)
    {
        if (type is not (LogType.Exception or LogType.Error or LogType.Assert)) return;
        File.WriteAllText(resultPath, $"FAIL {currentCase}: {condition}\n{trace}");
        Application.Quit(1);
    }

    IEnumerator Run()
    {
        currentCase = "imported sphere GPU readback";
        Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "The player needs a graphics device.");
        Require(!importedSphere.isReadable, "The imported sphere must have Read/Write off in the player.");
        var imported = Sphere(importedSphere, Vector3.zero);
        yield return null;
        var hit = Hit(imported, Vector3.forward);
        var importedDecal = DecalSystem.Project(hit, decalMaterial, .62f, lifetime: 0f);
        Require(importedDecal != null, "The GPU-backed projection did not queue.");
        if (SystemInfo.supportsAsyncGPUReadback)
            Require(Piece(importedDecal) == null, "The imported sphere did not take the asynchronous GPU path.");

        imported.transform.position += new Vector3(1, 2, 0);
        for (int waiting = 0; waiting < 180 && Piece(importedDecal) == null; waiting++) yield return null;
        VerifySphere(imported, importedDecal, .62f);
        VerifyVisible(imported.transform.position);
        var cached = DecalSystem.Project(Hit(imported, Vector3.forward), decalMaterial, .62f, lifetime: 0f);
        Require(Piece(cached) != null, "A repeat hit should use the geometry already read back.");
        Pass();

        currentCase = "GPU positions, lightmap UVs and 32-bit submesh indices";
        var packed = PackedPlane();
        yield return null;
        var packedDecal = DecalSystem.Project(Hit(packed, Vector3.forward), decalMaterial, .6f, lifetime: 0f);
        for (int waiting = 0; waiting < 180 && Piece(packedDecal) == null; waiting++) yield return null;
        VerifyPlane(packedDecal, .6f);
        Mesh packedProjection = Piece(packedDecal).Mesh;
        var lightmapUVs = packedProjection.uv2;
        Require(lightmapUVs.Length == packedProjection.vertexCount, "Projection dropped the GPU-only lightmap UVs.");
        var projectedPositions = packedProjection.vertices;
        for (int i = 0; i < lightmapUVs.Length; i++)
        {
            Vector2 expected = Vector2.one * .5f + (Vector2)projectedPositions[i] / 4f;
            Require(Vector2.Distance(lightmapUVs[i], expected) < .001f, "Clipped vertices sampled the wrong lightmap position.");
        }
        Pass();

        currentCase = "procedural sphere Harmony snapshot";
        var harmony = new Harmony("gphys.decal.test");
        harmony.CreateClassProcessor(typeof(DecalMeshUploadPatch)).Patch();
        Mesh sphereTemplate = ReadableSphere();
        Mesh runtime = Instantiate(sphereTemplate);
        var procedural = Sphere(runtime, Vector3.right * 8f);
        runtime.UploadMeshData(true);
        Require(!runtime.isReadable, "The patch must let Unity discard the CPU copy.");
        var runtimeDecal = DecalSystem.Project(Hit(procedural, Vector3.forward), decalMaterial, .57f, lifetime: 0f);
        Require(Piece(runtimeDecal) != null, "A procedural snapshot must be available on the first hit.");
        VerifySphere(procedural, runtimeDecal, .57f);
        Pass();

        currentCase = "mirrored renderer and lifetime";
        var mirrored = Sphere(runtime, Vector3.right * 12f);
        mirrored.transform.localScale = new Vector3(-1.4f, .75f, 1.15f);
        var mirroredDecal = DecalSystem.Project(Hit(mirrored, Vector3.forward), decalMaterial, .42f, lifetime: .07f);
        Require(Piece(mirroredDecal) != null, "A mirrored sphere must keep the visible faces.");
        VerifyVisible(mirrored.transform.position);
        yield return new WaitForSeconds(.12f);
        Require(mirroredDecal == null, "An expired decal kept its owner alive.");
        Require(mirrored.GetComponentInChildren<DecalPiece>() == null, "An expired decal left its mesh attached.");
        Pass();

        currentCase = "non-uniformly scaled animated sphere with an unreadable source";
        var skin = SkinSphere(Vector3.right * 16f, out var bone);
        yield return null;
        var skinnedDecal = DecalSystem.Project(Hit(skin, Vector3.forward), decalMaterial, .38f, lifetime: 0f);
        var piece = skin.GetComponentsInChildren<DecalPiece>().SingleOrDefault(mark => mark.Owner.gameObject == skinnedDecal);
        Require(piece != null, "Could not project onto the sphere's baked pose.");
        Vector3 point = piece.Mesh.vertices[0];
        Require(Mathf.Abs(point.magnitude - Radius) < .014f, "The baked decal must be in renderer-local space on a scaled rig.");
        bone.localPosition += Vector3.up * .3f;
        yield return null;
        yield return null;
        VerifyVisible(skin.transform.TransformPoint(bone.localPosition));
        Require(Vector3.Distance(piece.Mesh.vertices[0] - point, Vector3.up * .3f) < .001f,
            "The clipped triangles did not follow the animated sphere.");
        Pass();

        currentCase = "skinned decal follows a pose changed before rendering";
        yield return null;
        var refreshedHit = skin.transform.TransformPoint(bone.localPosition + Vector3.forward * Radius);
        var laterDecal = DecalSystem.Project(bone.GetComponent<Collider>(), refreshedHit, Vector3.forward,
            decalMaterial, Vector2.one * .32f, lifetime: 0f);
        Require(laterDecal != null && skin.GetComponentsInChildren<DecalPiece>().Any(mark => mark.Owner.gameObject == laterDecal),
            "Could not stamp the current sphere pose.");
        Vector3 beforeRender = piece.Mesh.vertices[0];
        var lateMotion = Vector3.right * .28f;
        bone.localPosition += lateMotion;
        RenderCenter(skin.transform.position + Vector3.up * 100f);
        Require(piece.Mesh.vertices[0].Equals(beforeRender), "An offscreen pass refreshed the decal.");
        VerifyVisible(skin.transform.TransformPoint(bone.localPosition));
        Require(Vector3.Distance(piece.Mesh.vertices[0] - beforeRender, lateMotion) < .001f,
            "Rendering used an earlier bone pose from the same frame.");
        Pass();

        currentCase = "skinned decal reuses the pose across render passes";
        Vector3 firstPass = piece.Mesh.vertices[0];
        bone.localPosition += lateMotion;
        for (int pass = 0; pass < 5; pass++)
            RenderCenter(skin.transform.TransformPoint(bone.localPosition));
        Require(piece.Mesh.vertices[0].Equals(firstPass), "Extra cameras refreshed the same rig more than once in a frame.");
        yield return null;
        VerifyVisible(skin.transform.TransformPoint(bone.localPosition));
        Require(Vector3.Distance(piece.Mesh.vertices[0] - firstPass, lateMotion) < .001f,
            "The decal did not pick up the new pose on the next rendered frame.");
        Pass();

        currentCase = "skinned projection stays on the visible layer";
        VerifyOverlappingSkin();
        Pass();

        currentCase = "skinned decal finds the surface beyond the collider depth";
        VerifySkinColliderOffset();
        Pass();

        currentCase = "NPC shot follows the shot ray from a sibling hitbox";
        yield return VerifySkinShotDirection();
        Pass();

        currentCase = "skinned depth bias on small imported triangles";
        VerifyScaledSkinDepthBias();
        Pass();

        currentCase = "static batch receiver coordinates";
        var batch = new GameObject("Static batch fixture");
        batch.transform.position = new Vector3(20f, 1.4f, -2f);
        var batchedSphere = Sphere(Instantiate(sphereTemplate), batch.transform.position + Vector3.right * 2f);
        var otherSphere = Sphere(Instantiate(sphereTemplate), batch.transform.position - Vector3.right * 2f);
        batchedSphere.transform.SetParent(batch.transform, true);
        otherSphere.transform.SetParent(batch.transform, true);
        StaticBatchingUtility.Combine(batch);
        Require(batchedSphere.GetComponent<MeshRenderer>().isPartOfStaticBatch, "The fixture failed to batch.");
        var batchedMark = DecalSystem.Project(Hit(batchedSphere, Vector3.forward), decalMaterial, .58f, lifetime: 0f);
        for (int waiting = 0; waiting < 180 && Piece(batchedMark) == null; waiting++) yield return null;
        VerifySphere(batchedSphere, batchedMark, .58f);
        VerifyVisible(batchedSphere.transform.position);
        Pass();

        currentCase = "terrain heightfield and box receivers";
        VerifyTerrain();
        var box = new GameObject("Bare box", typeof(BoxCollider));
        box.transform.position = Vector3.right * 34f;
        var boxMark = DecalSystem.Project(Hit(box, Vector3.forward), decalMaterial, .6f, lifetime: 0f);
        VerifyPlane(boxMark, .6f);
        Pass();

        currentCase = "bullet and blood entry points";
        var target = Sphere(runtime, Vector3.right * 38f);
        var art = new GameObject("Bullet hole prefab fixture");
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.transform.SetParent(art.transform, false);
        quad.transform.localScale = Vector3.one * .1f;
        quad.GetComponent<MeshRenderer>().sharedMaterial = decalMaterial;
        art.SetActive(false);
        DecalSystem.bulletHolePrefab = art;
        GPBDecal.BloodMaterial = decalMaterial;
        var impact = Hit(target, Vector3.forward);
        DecalSystem.CreateBulletHole(impact);
        GPBDecal.SpawnBloodDecal(impact.point, impact.normal);
        Require(target.GetComponentsInChildren<DecalPiece>().Length == 2, "The impact APIs did not create projected marks.");
        Pass();

        currentCase = "bullet surface and NPC decal selection";
        VerifyBulletDecalSelection();
        Pass();

        currentCase = "blood trace skips the NPC and finds the closest surface";
        VerifyBloodReceiver();
        Pass();

        currentCase = "active decal cap and released meshes";
        DecalSystem.MaxActiveDecals = 1;
        var fresh = DecalSystem.Project(Hit(procedural, Vector3.forward), decalMaterial, .5f, lifetime: 0f);
        yield return null;
        yield return null;
        Require(importedDecal == null && runtimeDecal == null && skinnedDecal == null && Piece(fresh) != null,
            "The decal cap did not evict the oldest marks.");
        Destroy(fresh);
        yield return null;
        yield return null;
        Require(procedural.GetComponentInChildren<DecalPiece>() == null, "Destroying a decal stranded its generated mesh.");
        harmony.UnpatchSelf();
        Pass();

        File.WriteAllText(resultPath, $"PASS {passed} decal cases ({SystemInfo.graphicsDeviceType})");
        Application.Quit(0);
    }

    private static void VerifyBulletDecalSelection()
    {
        var player = new GameObject("Surface table").AddComponent<GorillaLocomotion.GTPlayer>();
        player.materialData.AddRange(new[] { SurfaceType.Metal, SurfaceType.Wood, SurfaceType.Glass, SurfaceType.Concrete });
        var prop = new GameObject("Mixed-material prop").AddComponent<GPhys.Types.Objects.PhysicObject>();
        prop.surfaceType = SurfaceType.Wood;
        var face = new GameObject("Hit face", typeof(BoxCollider), typeof(FixtureSurfaceIndex));
        face.transform.SetParent(prop.transform);
        var hit = face.GetComponent<Collider>();
        var surface = face.GetComponent<FixtureSurfaceIndex>();

        foreach (var (index, folder) in new[] { (0, "metal"), (1, "wood"), (2, "glass"), (3, "concrete"), (70, "wood") })
        {
            surface.Index = index;
            var mark = BulletDecals.Select(hit, BulletDecals.GetSurface(hit), false);
            Require(mark.Folder == folder && mark.Prefix == "shot" && !mark.Tint.HasValue,
                $"Surface index {index} did not choose {folder}.");
        }

        surface.Index = 0;
        var npc = prop.gameObject.AddComponent<GPhys.Abstracts.GNPC>();
        npc.NpcClass = "Xen-Alien";
        npc.BloodColor = new Color(.3f, .8f, .2f);
        var flesh = BulletDecals.Select(hit, BulletDecals.GetSurface(hit), false);
        Require(flesh.Folder == "flesh" && flesh.Prefix == "blood" && flesh.Tint.HasValue &&
            flesh.Tint.Value.Equals((Color32)npc.BloodColor), "An NPC hit on a child collider should use its blood color.");
        npc.BloodColor = Color.clear;
        var human = BulletDecals.Select(hit, BulletDecals.GetSurface(hit), false);
        Require(human.Tint.HasValue && human.Tint.Value.Equals((Color32)Color.red), "Unspecified blood color should default to red.");

        npc.NpcClass = "Xen-AntlionSpecies";
        var antlion = BulletDecals.Select(hit, BulletDecals.GetSurface(hit), false);
        Require(antlion.Folder == "alienflesh" && antlion.Prefix == "shot" && !antlion.Tint.HasValue,
            "An antlion species should use its alienflesh texture's authored coloring.");

        npc.Deflect = true;
        Require(BulletDecals.Select(hit, SurfaceType.Flesh, true).Folder == null, "Deflection must suppress even explicit blood marks.");
        npc.Deflect = false;
        npc.CanBleed = false;
        Require(BulletDecals.Select(hit, SurfaceType.Flesh, false).Folder == null, "An NPC that cannot bleed received a mark.");
        npc.CanBleed = true;
        npc.BloodAlpha = 0f;
        Require(BulletDecals.Select(hit, SurfaceType.Flesh, false).Folder == null, "An invisible blood effect received a mark.");

        var remote = new GameObject("Remote rig").AddComponent<VRRig>();
        var rigCollider = new GameObject("Remote hitbox").AddComponent<BoxCollider>();
        rigCollider.transform.SetParent(remote.transform);
        Require(BulletDecals.Select(rigCollider, SurfaceType.Metal, false).Folder == "flesh",
            "Remote rig colliders should use flesh regardless of the surface index.");

        var tagger = player.gameObject.AddComponent<GorillaTagger>();
        tagger.offlineVRRig = new GameObject("Local avatar").AddComponent<VRRig>();
        var localBody = new GameObject("Local body probe").AddComponent<CapsuleCollider>();
        player.bodyCollider = localBody;
        Require(BulletDecals.FindPlayer(localBody, out var model) == player.transform && model == tagger.offlineVRRig,
            "A detached local hitbox should resolve the visible avatar and controller separately.");
    }

    private static void VerifyBloodReceiver()
    {
        Vector3 position = new Vector3(55f, 20f, 0f);
        Vector3 direction = new Vector3(.45f, 0f, 1f).normalized;
        var npc = new GameObject("Compound NPC").AddComponent<GPhys.Abstracts.GNPC>();
        npc.transform.position = position;
        npc.NpcClass = "Xen-AntlionSpecies";
        npc.BloodColor = Color.clear;
        Require(BulletDecals.GetBloodTint(npc).Equals((Color32)new Color(.71f, 1f, 0f)), "Classic antlion splatter should default to green.");
        npc.BloodColor = Color.yellow;
        Require(BulletDecals.GetBloodTint(npc).Equals((Color32)Color.yellow), "The back splatter should use the victim's blood color.");

        BoxCollider At(float depth)
        {
            var collider = new GameObject("Blood trace fixture").AddComponent<BoxCollider>();
            collider.transform.position = position + direction * depth;
            collider.size = Vector3.one * .12f;
            return collider;
        }

        // Use more hitboxes than the ray's scratch buffer to exercise the full-results fallback.
        for (int i = 0; i < 20; i++)
            At(.2f + .15f * i).transform.SetParent(npc.transform, true);
        var projectile = At(3.5f);
        At(3.7f).isTrigger = true;
        var near = At(4f);
        At(7f);
        At(-2f);
        Physics.SyncTransforms();

        Require(BulletDecals.TryFindBloodReceiver(position, direction, npc.transform, projectile.transform, out var hit) &&
            hit.collider == near, "The blood should pass every victim hitbox and land on the closest solid surface along the shot.");
        Require(!BulletDecals.TryFindBloodReceiver(position, Vector3.up, npc.transform, projectile.transform, out _),
            "A shot with no surface behind it should not create a second mark.");
    }

    private GameObject Sphere(Mesh mesh, Vector3 position)
    {
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.transform.position = position;
        sphere.GetComponent<MeshFilter>().sharedMesh = mesh;
        sphere.GetComponent<MeshRenderer>().sharedMaterial = surfaceMaterial;
        return sphere;
    }

    private GameObject PackedPlane()
    {
        var mesh = new Mesh { name = "Packed decal test mesh", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertexBufferParams(5, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float16, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2, stream: 1));
        ushort[] half = { 0, 0x4000, 0xc000 };
        mesh.SetVertexBufferData(new ushort[]
        {
            half[0], half[0], half[1], half[0],
            half[2], half[2], half[0], half[0],
            half[1], half[2], half[0], half[0],
            half[1], half[1], half[0], half[0],
            half[2], half[1], half[0], half[0]
        }, 0, 0, 20);
        mesh.SetVertexBufferData(new[] { Vector2.zero, Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, 0, 0, 5, stream: 1);
        mesh.subMeshCount = 2;
        mesh.SetIndices(new[] { 0 }, MeshTopology.Points, 0, false);
        mesh.SetIndices(new[] { 0, 1, 2, 0, 2, 3 }, MeshTopology.Triangles, 1, false, 1);
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(4, 4, 4));
        mesh.UploadMeshData(true);
        Require(!mesh.isReadable, "Packed mesh must be GPU-only.");
        var target = new GameObject("GPU-only Float16 receiver", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
        target.transform.position = Vector3.right * 5f;
        target.GetComponent<MeshFilter>().sharedMesh = mesh;
        target.GetComponent<MeshRenderer>().sharedMaterial = surfaceMaterial;
        var box = target.GetComponent<BoxCollider>();
        box.center = new Vector3(0, 0, -.1f);
        box.size = new Vector3(4, 4, .2f);
        return target;
    }

    private GameObject SkinSphere(Vector3 position, out Transform bone)
    {
        var template = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var mesh = Instantiate(template.GetComponent<MeshFilter>().sharedMesh);
        Destroy(template);
        var sphere = new GameObject("Skinned sphere", typeof(SkinnedMeshRenderer));
        sphere.transform.position = position;
        sphere.transform.localScale = new Vector3(1.6f, 1.3f, 1.45f);
        bone = new GameObject("Sphere joint").transform;
        bone.SetParent(sphere.transform, false);
        mesh.bindposes = new[] { Matrix4x4.identity };
        mesh.boneWeights = Enumerable.Repeat(new BoneWeight { boneIndex0 = 0, weight0 = 1 }, mesh.vertexCount).ToArray();
        mesh.UploadMeshData(true);
        Require(!mesh.isReadable, "The skinned receiver must have Read/Write off.");
        var renderer = sphere.GetComponent<SkinnedMeshRenderer>();
        renderer.rootBone = bone;
        renderer.bones = new[] { bone };
        renderer.sharedMesh = mesh;
        renderer.sharedMaterial = surfaceMaterial;
        renderer.updateWhenOffscreen = true;
        var body = bone.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        bone.gameObject.AddComponent<SphereCollider>().radius = Radius;
        return sphere;
    }

    private static RaycastHit Hit(GameObject obj, Vector3 side)
    {
        Physics.SyncTransforms();
        var ray = new Ray(obj.transform.position + side * 2f, -side);
        Require(obj.GetComponentInChildren<Collider>().Raycast(ray, out var hit, 3f), $"Could not hit {obj.name}.");
        return hit;
    }

    private void VerifyOverlappingSkin()
    {
        var target = new GameObject("Overlapping skinned panels", typeof(SkinnedMeshRenderer), typeof(BoxCollider));
        target.transform.position = new Vector3(16f, 3f, 0f);
        var frontBone = new GameObject("Front panel joint").transform;
        var backBone = new GameObject("Back panel joint").transform;
        frontBone.SetParent(target.transform, false);
        backBone.SetParent(target.transform, false);

        Vector3[] back = { new(-.5f, -.5f, 0f), new(.5f, -.5f, 0f), new(.5f, .5f, 0f), new(-.5f, .5f, 0f) };
        var mesh = new Mesh { name = "Overlapping skinned panels" };
        // Use separate vertices along the visible panel's diagonal, as on an imported UV seam.
        mesh.vertices = new[] { 0, 1, 2, 0, 2, 3 }.Select(i => back[i] + Vector3.forward * .06f).Concat(back).ToArray();
        mesh.triangles = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 6, 8, 9 };
        mesh.bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity };
        mesh.boneWeights = Enumerable.Range(0, mesh.vertexCount)
            .Select(i => new BoneWeight { boneIndex0 = i < 6 ? 0 : 1, weight0 = 1f }).ToArray();
        mesh.RecalculateNormals();
        mesh.UploadMeshData(true);

        var renderer = target.GetComponent<SkinnedMeshRenderer>();
        renderer.bones = new[] { frontBone, backBone };
        renderer.sharedMesh = mesh;
        renderer.sharedMaterial = surfaceMaterial;
        renderer.updateWhenOffscreen = true;
        var collider = target.GetComponent<BoxCollider>();
        collider.enabled = false;
        var center = target.transform.position + Vector3.forward * .06f;
        var owner = DecalSystem.Project(collider, center, Vector3.forward, decalMaterial, Vector2.one * .32f, depth: .18f);
        var mark = Piece(owner);
        Require(mark != null && mark.Mesh.triangles.Length >= 6 && mark.Mesh.vertices.All(v => v.z > .05f),
            "The decal should cross the visible seam and skip the panel behind it.");
        frontBone.localPosition = Vector3.right * 1.2f;
        VerifyVisible(center + frontBone.localPosition);
        Require(mark.Mesh.vertices.All(v => v.x > 1.03f), "Part of the decal stayed on the hidden panel.");
    }

    private void VerifySkinColliderOffset()
    {
        var sphere = SkinSphere(new Vector3(24f, 4f, 0f), out _);
        var box = sphere.AddComponent<BoxCollider>();
        box.size = new Vector3(.3f, .3f, .04f);
        Vector3 front = sphere.transform.TransformPoint(Vector3.forward * Radius);

        foreach (float offset in new[] { -.13f, .13f, .32f })
        {
            box.center = sphere.transform.InverseTransformPoint(front + Vector3.forward * offset) - Vector3.forward * .02f;
            Physics.SyncTransforms();
            Require(box.Raycast(new Ray(front + Vector3.forward, Vector3.back), out var hit, 2f), "Could not hit the proxy box.");
            var owner = DecalSystem.Project(hit, decalMaterial, .15f, lifetime: 0f);
            var mark = Piece(owner);
            if (offset > .24f)
            {
                Require(mark == null || mark.Skin == null, "The search reached an unrelated surface past the hitbox.");
                continue;
            }
            Require(mark != null && mark.Receiver == sphere.GetComponent<SkinnedMeshRenderer>(),
                $"A proxy offset of {offset} meters did not project onto the skin.");
            VerifyVisible(front);
            mark.gameObject.SetActive(false);
        }
    }

    private IEnumerator VerifySkinShotDirection()
    {
        var npc = new GameObject("NPC with sibling hitbox", typeof(GPhys.Abstracts.GNPC));
        npc.transform.position = new Vector3(27f, 4f, 0f);
        var sphere = SkinSphere(npc.transform.position, out var bone);
        sphere.transform.SetParent(npc.transform, true);
        var box = new GameObject("NPC hitbox", typeof(BoxCollider)).GetComponent<BoxCollider>();
        box.transform.SetParent(npc.transform, false);
        box.size = new Vector3(.2f, .2f, .04f);

        Vector3 front = sphere.transform.TransformPoint(Vector3.forward * Radius);
        Vector3 direction = new Vector3(.67f, 0f, -.742f).normalized;
        box.transform.position = front + direction * .19f - Vector3.forward * .02f;
        Physics.SyncTransforms();
        var ray = new Ray(front - direction, direction);
        Require(box.Raycast(ray, out var hit, 2f), "Could not hit the sibling collider.");
        GPBDecal.BloodMaterial = decalMaterial;
        DecalSystem.CreateBulletHole(hit, direction);
        var mark = sphere.GetComponentsInChildren<DecalPiece>().SingleOrDefault();
        Require(mark != null && mark.Skin != null, "The NPC shot stopped at the sibling collider.");
        VerifyVisible(front);

        bone.localPosition += Vector3.up * .3f;
        yield return null;
        VerifyVisible(front + sphere.transform.TransformVector(Vector3.up * .3f));
    }

    private static void VerifyScaledSkinDepthBias()
    {
        Vector3[] triangle = { Vector3.zero, Vector3.right * .001f, Vector3.up * .001f };
        var binding = new DecalSkinVertex(0, 1, 2, new Vector3(.5f, .25f, .25f));
        var localToWorld = Matrix4x4.Scale(new Vector3(100f, 140f, 80f));
        var worldToLocal = localToWorld.inverse;
        Vector3 world = localToWorld.MultiplyPoint3x4(binding.Evaluate(triangle, worldToLocal, worldToLocal.transpose));
        Require(Mathf.Abs(world.z - DecalProjection.SurfaceOffset) < 1e-6f,
            "A small imported triangle lost the decal's world-space depth offset.");
    }

    private Mesh ReadableSphere()
    {
        var template = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var mesh = template.GetComponent<MeshFilter>().sharedMesh;
        Destroy(template);
        return mesh;
    }

    private static void VerifyVisible(Vector3 center)
    {
        Color point = RenderCenter(center);
        Require(point.r > .7f && point.g < .2f && point.b < .2f,
            $"Expected the decal to be visible at the center pixel. Got {point}.");
    }

    private static Color RenderCenter(Vector3 center)
    {
        var cameraObject = new GameObject("Decal render check", typeof(Camera));
        var camera = cameraObject.GetComponent<Camera>();
        camera.transform.SetPositionAndRotation(center + Vector3.forward * 2f, Quaternion.LookRotation(Vector3.back));
        camera.orthographic = true;
        camera.orthographicSize = .4f;
        var target = RenderTexture.GetTemporary(64, 64, 24);
        var sampled = new Texture2D(1, 1, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            sampled.ReadPixels(new Rect(32, 32, 1, 1), 0, 0);
            return sampled.GetPixel(0, 0);
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Destroy(sampled);
            Destroy(cameraObject);
        }
    }

    private void VerifyTerrain()
    {
        var data = new TerrainData { heightmapResolution = 33, size = new Vector3(4f, 2f, 4f) };
        var heights = new float[33, 33];
        for (int z = 0; z < 33; z++)
        for (int x = 0; x < 33; x++)
            heights[z, x] = (x + z) * .004f + ((x ^ z) & 1) * .009f;
        data.SetHeights(0, 0, heights);
        var terrain = Terrain.CreateTerrainGameObject(data);
        terrain.transform.position = Vector3.right * 29f;
        Physics.SyncTransforms();
        var collider = terrain.GetComponent<TerrainCollider>();
        var ray = new Ray(terrain.transform.position + new Vector3(2.04f, 4f, 2.08f), Vector3.down);
        Require(collider.Raycast(ray, out var hit, 5f), "No terrain surface.");
        var piece = Piece(DecalSystem.Project(hit, decalMaterial, .38f, lifetime: 0f));
        Require(piece != null && piece.Mesh.vertexCount > 12, "No terrain decal geometry.");
        foreach (var vertex in piece.Mesh.vertices)
        {
            Vector3 world = piece.transform.TransformPoint(vertex) - hit.normal * DecalProjection.SurfaceOffset;
            var probe = new Ray(world + Vector3.up * .03f, Vector3.down);
            Require(collider.Raycast(probe, out var floor, .06f) && Mathf.Abs(floor.point.y - world.y) < .002f,
                "Terrain decal does not match the heightfield triangles.");
        }
    }

    private static DecalPiece Piece(GameObject owner) => owner == null ? null : owner.GetComponentInChildren<DecalPiece>();

    private static void VerifySphere(GameObject receiver, GameObject owner, float size)
    {
        var piece = Piece(owner);
        Require(piece != null && piece.transform.IsChildOf(receiver.transform), "No decal mesh was attached to the sphere.");
        var vertices = piece.Mesh.vertices;
        Require(vertices.Length > 20 && vertices.Min(v => v.z) < .46f && vertices.Max(v => v.z) > .49f,
            "The sphere decal was flat or held too little geometry.");
        Require(vertices.All(v => Mathf.Abs(v.x) <= size * .5f + .001f && Mathf.Abs(v.y) <= size * .5f + .001f &&
            Mathf.Abs((v - Vector3.forward * DecalProjection.SurfaceOffset).magnitude - Radius) < .014f),
            "Clipped vertices must sit on the tessellated sphere and inside the projection.");
        VerifyUvs(piece.Mesh);
    }

    private static void VerifyPlane(GameObject owner, float size)
    {
        var piece = Piece(owner);
        Require(piece != null, "Packed vertex data or base-vertex indices were decoded incorrectly.");
        Bounds bounds = piece.Mesh.bounds;
        Require(Mathf.Abs(bounds.size.x - size) < .002f && Mathf.Abs(bounds.size.y - size) < .002f &&
            bounds.size.z < .001f, "Triangles that cross the decal box must be clipped even with all corners outside.");
        VerifyUvs(piece.Mesh);
    }

    private static void VerifyUvs(Mesh mesh)
    {
        Vector2[] uv = mesh.uv;
        Require(uv.All(p => p.x is >= 0f and <= 1f && p.y is >= 0f and <= 1f) &&
            uv.Min(p => p.x) < .001f && uv.Max(p => p.x) > .999f &&
            uv.Min(p => p.y) < .001f && uv.Max(p => p.y) > .999f,
            "UVs must span the clipped projection bounds.");
    }

    private void Pass()
    {
        Debug.Log($"DECAL PASS {currentCase}");
        passed++;
    }

    private static void Require(bool result, string detail)
    {
        if (!result) throw new InvalidOperationException(detail);
    }
}
