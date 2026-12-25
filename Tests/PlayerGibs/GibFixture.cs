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
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using GPhys.Types;
using GPhys.Types.Gore;
using GPhys.Types.Objects;
using UnityEngine;
using Random = UnityEngine.Random;

public sealed class GibFixture : MonoBehaviour
{
    public Mesh body;
    public Shader lit, particle, decal;
    public Texture2D[] bloodTextures;
    public Shader bloodShader;

    private static readonly string[] BoneNames =
    {
        "body_new", "head_new", "shoulder.L_new", "upper_arm.L_new", "forearm.L_new", "hand.L_new", "palm.01.L_new",
        "f_index.01.L_new", "f_index.02.L_new", "f_index.03.L_new", "thumb.01.L_new", "thumb.02.L_new", "thumb.03.L_new",
        "palm.02.L_new", "f_middle.01.L_new", "f_middle.02.L_new", "f_middle.03.L_new", "shoulder.R_new", "upper_arm.R_new",
        "forearm.R_new", "hand.R_new", "palm.01.R_new", "f_index.01.R_new", "f_index.02.R_new", "f_index.03.R_new",
        "thumb.01.R_new", "thumb.02.R_new", "thumb.03.R_new", "palm.02.R_new", "f_middle.01.R_new", "f_middle.02.R_new",
        "f_middle.03.R_new"
    };

    private string outDir;
    private Camera cam;
    private readonly StringBuilder report = new();
    private Material[] decalMats;
    private int decals;
    private readonly Dictionary<GameObject, Rigidbody> props = new();

    private void Log(string s) { report.AppendLine(s); Debug.Log("[GibFixture] " + s); }

    private IEnumerator Start()
    {
        var args = Environment.GetCommandLineArgs();
        outDir = Path.Combine(Application.dataPath, "..", "shots");
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-gibOut") outDir = args[i + 1];
        Directory.CreateDirectory(outDir);
        Application.logMessageReceived += (msg, stack, type) => { if (type is LogType.Exception or LogType.Error) Log("ERROR " + msg + " " + stack); };

        GoreHost.LitShader = () => lit;
        GoreHost.ParticleShader = () => particle;
        GoreHost.ProjectDecal = Decal;
        GoreHost.AttachGibProp = (root, body) =>
        {
            var prop = root.AddComponent<PhysicObject>();
            prop.rb = body;
            prop.GibDebris = true;
            props.Add(root, body);
        };
        GoreHost.BloodMaterial = v => { if (decalMats == null) BuildDecals(); return decalMats[v % decalMats.Length]; };
        GoreHost.BloodVariants = bloodTextures.Length;
        GoreHost.Log = Log;

        RenderSettings.ambientLight = new Color(.45f, .45f, .5f);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.2f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50, -30, 0);
        Box("Floor", new Vector3(0, -.1f, 0), new Vector3(14, .2f, 14), new Color(.42f, .5f, .36f));
        Box("Wall", new Vector3(0, 2.5f, 1.6f), new Vector3(14, 5, .2f), new Color(.62f, .55f, .45f));
        Box("Crate", new Vector3(-1.3f, .3f, .4f), new Vector3(.6f, .6f, .6f), new Color(.55f, .38f, .2f));
        cam = new GameObject("Camera").AddComponent<Camera>();
        cam.fieldOfView = 55;
        cam.nearClipPlane = .02f;
        cam.backgroundColor = new Color(.5f, .7f, .9f);
        cam.clearFlags = CameraClearFlags.SolidColor;

        var root = new GameObject("Gorilla Player").transform;
        var meshGo = new GameObject("gorilla");
        meshGo.transform.SetParent(root, false);
        var bones = new Transform[body.bindposes.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            var m = body.bindposes[i].inverse;
            var b = new GameObject(i < BoneNames.Length ? BoneNames[i] : "bone" + i).transform;
            b.SetParent(root, false);
            b.localPosition = m.GetColumn(3);
            b.localRotation = m.rotation;
            b.localScale = m.lossyScale;
            bones[i] = b;
        }
        var smr = meshGo.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = body;
        smr.bones = bones;
        smr.rootBone = bones[0];
        var fur = new Material(lit) { color = new Color(.36f, .22f, .14f) };
        var chest = new Material(lit) { color = new Color(.62f, .46f, .34f) };
        smr.sharedMaterials = body.subMeshCount > 1 ? new[] { fur, chest } : new[] { fur };
        smr.updateWhenOffscreen = true;
        yield return null;
        var bounds = smr.bounds;
        float height = bounds.size.y;
        float scale = height > 0.001f ? .9f / height : 1f;
        root.localScale = Vector3.one * scale;
        yield return null;
        bounds = smr.bounds;
        root.position += new Vector3(0, .45f - bounds.min.y, 0);
        yield return null;
        bounds = smr.bounds;
        Log($"Body {body.name}: {body.vertexCount} verts, {body.subMeshCount} submeshes, {body.bindposes.Length} bones, height {bounds.size.y:F2} m");

        var gib = root.gameObject.AddComponent<GibBody>();
        gib.Source = smr;
        gib.RigRoot = root;
        gib.Owner = "fixture";
        bool cosmeticsReady = false;
        gib.CosmeticsReady = () => cosmeticsReady;
        if (gib.Activate() || gib.BeginProxy(Vector3.zero, false) || gib.Die(Vector3.zero, null, true) || smr.forceRenderingOff)
        {
            Finish("FAIL gib rig activated before cosmetics were ready");
            yield break;
        }
        var hat = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(hat.GetComponent<Collider>());
        hat.name = "Loaded test cosmetic";
        hat.transform.SetParent(bones[1], false);
        hat.transform.localScale = Vector3.one * .1f;
        cosmeticsReady = true;
        if (!gib.Activate() || !gib.Overlay.forceMatrixRecalculationPerRender)
        {
            Finish("FAIL the dressed rig did not activate with the mesh fixer");
            yield break;
        }
        var fixedPosition = gib.Overlay.transform.position;
        yield return null;
        yield return null;
        if (gib.Overlay.transform.position != fixedPosition)
        {
            Finish("FAIL the renderer fixer moved the rig");
            yield break;
        }
        var floor = GameObject.Find("Floor").GetComponent<Collider>();
        int contacts = 0;
        GoreHost.ProjectContactDecal = (receiver, point, normal, size, tint, alien) =>
        {
            contacts++;
            return Decal(receiver, point, normal, size, tint);
        };
        for (int i = 0; i < 6; i++)
            GoreFX.QueueContact(floor, new Vector3(4f + .2f * i, 0f, -2f), Vector3.up, .1f);
        if (contacts != 0) { Finish("FAIL a contact projected a decal synchronously"); yield break; }
        GoreFX.FlushContacts();
        if (contacts != 2) { Finish("FAIL the contact decal budget was not enforced"); yield break; }
        Log("Cosmetic gate, renderer position and contact effect budget passed.");
        bool gripPassed = false;
        yield return TestTearGrip(gib, GibPart.UpperArmL, GibCut.ArmL, result => gripPassed = result);
        if (!gripPassed) { Finish("FAIL full-arm grip or contact handoff"); yield break; }
        yield return TestTearGrip(gib, GibPart.ForearmR, GibCut.ForearmR, result => gripPassed = result);
        if (!gripPassed) { Finish("FAIL forearm grip or contact handoff"); yield break; }
        Log("Both VR grips tear the intended limb and carry the gib from the original contact until released.");
        Log($"Gib rig active, parts mask {gib.PartsLeft:x}");
        var focus = bounds.center;

        Aim(focus + new Vector3(.9f, .25f, -1.5f), focus);
        yield return Shot("00_intact");

        var pullPoint = new GameObject("Test pull point").transform;
        var hand = bones[5];
        Vector3 initialHand = hand.position;
        Quaternion initialRotation = hand.rotation;
        pullPoint.position = initialHand + Vector3.up * .01f;
        if (!gib.PrePull(GibCut.ArmL, pullPoint, .27f, 70f) ||
            Vector3.Distance(gib.Overlay.bones[5].position, initialHand) > .001f)
        {
            Finish("FAIL pre-pull moved the limb at the moment of contact");
            yield break;
        }

        var offset = new Vector3(-.13f, .02f, 0f);
        pullPoint.position += offset;
        pullPoint.rotation = Quaternion.Euler(45f, 0f, 0f);
        yield return null;
        yield return null;
        var visualHand = gib.Overlay.bones[5];
        if (Vector3.Distance(visualHand.position, initialHand + offset) > .001f ||
            Quaternion.Angle(visualHand.rotation, initialRotation) > .1f ||
            Vector3.Distance(hand.position, initialHand) > .001f || gib.CutMask != 0)
        {
            Finish("FAIL pre-pull did not keep its world offset and live bone rotation");
            yield break;
        }
        yield return Shot("00_pre_pull");
        if (!gib.GiveUp() || gib.IsPrePulling || gib.Overlay.bones[5] != hand || gib.CutMask != 0 || props.Count != 0)
        {
            Finish("FAIL giving up left the rig in a pulled pose or spawned a gib");
            yield break;
        }

        pullPoint.position = initialHand + Vector3.up * .01f;
        if (!gib.PrePull(GibCut.ArmL, pullPoint, .27f, 70f)) { Finish("FAIL second pre-pull failed"); yield break; }
        pullPoint.position += Vector3.left * .42f;
        yield return null;
        yield return null;
        var arm = GibRegistry.Pieces.Count == 1 ? GibRegistry.Pieces[0] : null;
        if (!arm || gib.IsPrePulling || !arm.Root || arm.Root.isKinematic || arm.transform.IsChildOf(pullPoint) ||
            Vector3.Distance(arm.Part(GibPart.HandL).position, initialHand) < .15f)
        {
            Finish("FAIL the distance threshold did not release a physical gib from the pulled pose");
            yield break;
        }
        var detachedPosition = arm.transform.position;
        pullPoint.position += Vector3.right * 10f;
        yield return null;
        if (arm.transform.position != detachedPosition) { Finish("FAIL the gib followed the pull point after tearing"); yield break; }
        Log("Pre-pull starts in place, follows without twisting, gives up cleanly and breaks free by distance.");
        Log($"ArmL: piece {(arm ? arm.Data.VertexCount : 0)} verts, body now {gib.Overlay.sharedMesh.vertexCount} verts, mask {gib.PartsLeft:x}");
        Aim(focus + new Vector3(-.2f, .2f, -1.1f), focus + new Vector3(-.35f, .05f, 0));
        yield return Wait(.12f);
        Log($"After arm rip: {GoreFX.ActiveStrands} strands, {GoreFX.ActiveSpurts} spurts, {GoreFX.ActiveChunks} chunks");
        yield return Shot("01_arm_cheese_pull");
        yield return Wait(.35f);
        yield return Shot("02_arm_strands");
        yield return Wait(.9f);
        Aim(focus + new Vector3(.8f, .3f, -1.6f), focus + new Vector3(-.3f, -.2f, 0));
        yield return Shot("03_arm_aftermath");
        var shoulder = bones[2].position;
        Aim(shoulder + new Vector3(-.35f, .12f, .05f), shoulder);
        yield return Shot("03b_shoulder_stump");

        pullPoint.SetPositionAndRotation(bones[1].position, Quaternion.identity);
        if (!gib.PrePull(GibCut.Head, pullPoint, .27f, 70f)) { Finish("FAIL head pre-pull failed"); yield break; }
        pullPoint.rotation = Quaternion.Euler(0f, 95f, 0f);
        yield return null;
        yield return null;
        var head = GibRegistry.Pieces.Count == 2 ? GibRegistry.Pieces[1] : null;
        if (!head || !head.GetComponent<Ragdoll>() ||
            !props.TryGetValue(head.gameObject, out var pickupBody) || pickupBody != head.Root ||
            !head.Part(GibPart.Head).Find(hat.name) || props.Count != 2 || gib.IsPrePulling)
        {
            Finish("FAIL twisting did not release a gib with its cosmetic, mesh fixer and root-only physics registration");
            yield break;
        }
        Destroy(pullPoint.gameObject);
        Log("The twist threshold tears the gib with its cosmetic attached.");
        Log($"Head: piece {(head ? head.Data.VertexCount : 0)} verts, mask {gib.PartsLeft:x}");
        Aim(focus + new Vector3(.5f, .6f, -1.1f), focus + new Vector3(0, .3f, 0));
        yield return Wait(.15f);
        yield return Shot("04_head_rip");
        yield return Wait(1.2f);

        var upper = gib.ApplyCut(GibCut.Waist, new Vector3(.3f, 2.4f, -1.8f), 33);
        Log($"Waist: piece {(upper ? upper.Data.VertexCount : 0)} verts, mask {gib.PartsLeft:x}");
        Aim(focus + new Vector3(.9f, .1f, -1.2f), focus);
        yield return Wait(.1f);
        yield return Shot("05_rip_in_half");
        yield return Wait(.25f);
        yield return Shot("06_rip_in_half_strands");
        yield return Wait(.4f);

        var corpse = gib.Die(Vector3.zero, null, true);
        smr.enabled = false;
        Log($"Corpse: {(corpse ? corpse.Data.VertexCount : 0)} verts");
        foreach (var piece in GibRegistry.Pieces)
        {
            foreach (var collider in piece.GetComponentsInChildren<Collider>(true))
            {
                if (collider.includeLayers.value == Physics.AllLayers && collider.excludeLayers.value == 0) continue;
                Finish("FAIL a gib collider excluded collision layers");
                yield break;
            }
        }
        Log("All gib colliders include every physics layer.");
        yield return Wait(3f);
        Aim(new Vector3(1.6f, 2.0f, -2.2f), new Vector3(-.2f, .1f, .2f));
        yield return Shot("07_aftermath");

        foreach (var p in GibRegistry.Pieces)
        {
            if (!p || p.CapAnchors.Count == 0) continue;
            var w = p.CapAnchors[0];
            if (!w) continue;
            Aim(w.position + w.forward * .32f + Vector3.up * .12f, w.position);
            yield return Shot("08_wound_" + p.name.Replace(" ", "_"));
        }
        Log($"Pieces in world: {GibRegistry.Pieces.Count}, decals projected: {decals}");
        bool followupPassed = false;
        yield return TestCosmeticsAndSlices(gib, hat, result => followupPassed = result);
        if (!followupPassed) { Finish("FAIL cosmetic, blast, or plane-slice regression"); yield break; }
        Finish("PASS");
    }

    private IEnumerator TestCosmeticsAndSlices(GibBody gib, GameObject hat, Action<bool> reportResult)
    {
        foreach (var piece in new List<GibPiece>(GibRegistry.Pieces)) if (piece) Destroy(piece.gameObject);
        gib.EndDeathHold();
        gib.Source.enabled = true;
        yield return null;
        if (!gib.Activate()) { reportResult(false); yield break; }

        var badge = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(badge.GetComponent<Collider>());
        badge.name = "External equipped cosmetic";
        badge.layer = 2;
        badge.transform.position = gib.RigRoot.position + Vector3.forward * .08f;
        badge.transform.localScale = Vector3.one * .08f;
        var original = badge.GetComponent<MeshRenderer>();
        original.enabled = false;
        int tintId = Shader.PropertyToID("_Color");
        var properties = new MaterialPropertyBlock();
        properties.SetColor(tintId, Color.magenta);
        original.SetPropertyBlock(properties, 0);
        gib.EquippedCosmetics = () => new[] { ((Renderer)original, GibPart.Torso) };
        var proxy = gib.BeginProxy(Vector3.zero, false);
        if (!proxy) { Log("No knockdown proxy"); reportResult(false); yield break; }
        var badgeCopy = proxy.Root.transform.Find(badge.name)?.GetComponent<MeshRenderer>();
        badgeCopy?.GetPropertyBlock(properties, 0);
        if (!badgeCopy || !badgeCopy.enabled || badgeCopy.gameObject.layer != GoreHost.PieceLayer ||
            properties.GetColor(tintId) != Color.magenta || !proxy.GetComponent<Ragdoll>())
        {
            Log("The knocked-down proxy lost its external cosmetic or material properties.");
            reportResult(false);
            yield break;
        }
        gib.SetOverlayVisible(false);
        if (gib.Overlay.enabled && gib.Overlay.gameObject.activeInHierarchy || !proxy.gameObject.activeInHierarchy)
        {
            reportResult(false);
            yield break;
        }
        gib.SetOverlayVisible(true);
        gib.EndProxy();
        if (original.forceRenderingOff || original.enabled || !gib.Overlay.gameObject.activeInHierarchy)
        {
            Log("Standing up did not restore the cosmetic's original visibility.");
            reportResult(false);
            yield break;
        }
        yield return null;
        var corpse = gib.Die(Vector3.zero, null, true);
        if (!corpse || !corpse.Root.transform.Find(badge.name) || !corpse.Part(GibPart.Head).Find(hat.name))
        {
            Log("The corpse lost its head or torso cosmetics.");
            reportResult(false);
            yield break;
        }
        gib.EndDeathHold();
        Destroy(corpse.gameObject);
        gib.EquippedCosmetics = null;
        Destroy(badge);
        yield return null;
        Log("Knockdown, standing up, death, and copy-body visibility preserve equipped cosmetics.");

        foreach (var piece in new List<GibPiece>(GibRegistry.Pieces)) if (piece) Destroy(piece.gameObject);
        gib.Deactivate();
        yield return null;
        if (!gib.Activate()) { reportResult(false); yield break; }
        var band = ChopCosmetic(gib, "forearm.L", "Chop test arm band");
        var chest = ChopCosmetic(gib, "body", "Chop test chest badge");
        var armPiece = gib.ApplyCut(GibCut.ArmL, Vector3.left * 2f, 11);
        yield return null;
        var headPiece = gib.ApplyCut(GibCut.Head, Vector3.up * 2f, 12);
        yield return null;
        var choppedCorpse = gib.Die(Vector3.zero, null, true);
        bool armKept = HasCopy(armPiece, band.name), headKept = HasCopy(headPiece, hat.name), chestKept = HasCopy(choppedCorpse, chest.name);
        Log($"Chopped cosmetics: arm band on arm {armKept}, hat on head {headKept}, chest badge on corpse {chestKept}.");
        gib.EndDeathHold();
        foreach (var piece in new List<GibPiece>(GibRegistry.Pieces)) if (piece) Destroy(piece.gameObject);
        Destroy(band);
        Destroy(chest);
        yield return null;
        if (!armKept || !headKept || !chestKept)
        {
            Log("A chopped-up body lost cosmetics.");
            reportResult(false);
            yield break;
        }

        foreach (var piece in new List<GibPiece>(GibRegistry.Pieces)) if (piece) Destroy(piece.gameObject);
        yield return null;
        if (!gib.Activate()) { reportResult(false); yield break; }
        gib.ApplyCut(GibCut.ArmR, Vector3.right * .4f, 21);
        yield return null;
        int ropes = FindObjectsByType<GPhys.Types.Rope>(FindObjectsSortMode.None).Length;
        var bledOut = gib.Die(Vector3.zero, null, true);
        yield return null;
        bledOut.Born -= GoreFX.BleedSeconds + GoreFX.GreySeconds + 1f;
        yield return null;
        var fleshSlot = bledOut.Renderer.sharedMaterials[bledOut.Renderer.sharedMaterials.Length - 1];
        var chopped = bledOut.Blast(bledOut.transform.position, 2f, true);
        gib.EndDeathHold();
        if (ropes < 2 || fleshSlot != GoreAssets.AgedFlesh(GoreAssets.AgeSteps) || !chopped || chopped.Parts != GibParts.Bit(GibPart.Torso))
        {
            Log($"Tendon ropes {ropes}, flesh {fleshSlot.name}, blasted corpse {(chopped ? chopped.Parts.ToString("x") : "none")}.");
            reportResult(false);
            yield break;
        }
        foreach (var piece in new List<GibPiece>(GibRegistry.Pieces)) if (piece) Destroy(piece.gameObject);
        yield return null;
        Log("Chopped bodies keep cosmetics, tendons hold torn limbs, bled-out gibs grey, and blasts chop corpses.");

        Vector3 origin = gib.RigRoot.position + Vector3.forward;
        uint cuts = gib.Blast(origin, 4f, false, _ => true);
        if ((cuts & 15u) != 15u || gib.IntactParts != (GibParts.Bit(GibPart.Head) | GibParts.Bit(GibPart.Torso)) ||
            GibRegistry.Pieces.Count != 4 || gib.Blast(origin, 4f, false, _ => true) != 0u)
        {
            Log($"Surviving a blast cut mask {cuts:x} and left parts {gib.PartsLeft:x}.");
            reportResult(false);
            yield break;
        }
        foreach (var piece in new List<GibPiece>(GibRegistry.Pieces)) if (piece) Destroy(piece.gameObject);
        gib.Deactivate();
        yield return null;
        proxy = gib.BeginProxy(Vector3.zero, false);
        var forearm = proxy ? proxy.Part(GibPart.ForearmL) : null;
        if (!forearm) { reportResult(false); yield break; }
        var contact = forearm.GetComponent<Collider>().bounds.center;
        uint forearmCut = 1u << (int)GibCut.ForearmL;
        uint knockedCuts = gib.Blast(contact, .01f, false, point => (point - contact).sqrMagnitude < .000001f);
        gib.EndProxy();
        if ((knockedCuts & forearmCut) == 0 || (gib.CutMask & forearmCut) == 0 ||
            GibParts.Has(gib.IntactParts, GibPart.ForearmL))
        {
            Log("Standing up restored a limb that was severed while knocked down.");
            reportResult(false);
            yield break;
        }
        foreach (var piece in new List<GibPiece>(GibRegistry.Pieces)) if (piece) Destroy(piece.gameObject);
        gib.Deactivate();
        yield return null;
        proxy = gib.BeginProxy(Vector3.zero, false);
        if (!proxy || gib.Blast(origin, 4f, true, _ => true) != 31u || gib.Proxy == proxy ||
            gib.Proxy.Parts != GibParts.Bit(GibPart.Torso))
        {
            Log("A lethal blast did not scatter the knocked-down limbs and head.");
            reportResult(false);
            yield break;
        }
        gib.EndProxy();
        foreach (var piece in new List<GibPiece>(GibRegistry.Pieces)) if (piece) Destroy(piece.gameObject);
        yield return null;
        Log("Surviving blasts remove exposed limbs, and lethal blasts also scatter a knocked-down rig.");

        var plane = new Plane(Vector3.right, gib.Source.bounds.center);
        var slices = gib.Slice(plane, Vector3.right * 2f);
        if (slices.Count == 0 || !slices[0].GetComponent<Ragdoll>())
        {
            Log("A world-space plane through the body did not create physics pieces.");
            reportResult(false);
            yield break;
        }
        var bones = gib.Source.bones;
        var source = GoreMeshData.FromMesh(gib.Source.sharedMesh, bones);
        var aboveShoulders = new Plane(Vector3.up, gib.Source.bounds.max + Vector3.up);
        var separate = GibSlice.Separate(source, aboveShoulders, true, bones, 71);
        if (separate.Exists(piece => GibParts.Has(piece.Parts, GibPart.UpperArmL) &&
            GibParts.Has(piece.Parts, GibPart.UpperArmR)))
        {
            Log("The slice kept both arms joined after both shoulder connections were severed.");
            reportResult(false);
            yield break;
        }
        Log("The world-space slice produces ragdoll pieces and separates disconnected shoulder groups.");
        reportResult(true);
    }

    private IEnumerator TestTearGrip(GibBody gib, GibPart expectedPart, GibCut expectedCut, Action<bool> reportResult)
    {
        const float radius = .06f;
        bool leftArm = expectedCut == GibCut.ArmL;
        var bones = gib.Source.bones;
        var mesh = GoreMeshData.FromMesh(gib.Source.sharedMesh, bones);
        var vertices = new Vector3[mesh.VertexCount];
        mesh.Skin(bones, gib.Source.localToWorldMatrix, vertices, null, null);
        Vector3 start = default;
        bool found = false;
        foreach (var triangles in mesh.Submeshes)
        {
            for (int i = 0; i < triangles.Count && !found; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                if (mesh.BoneParts[mesh.Weights[a].boneIndex0] != expectedPart || mesh.BoneParts[mesh.Weights[b].boneIndex0] != expectedPart ||
                    mesh.BoneParts[mesh.Weights[c].boneIndex0] != expectedPart) continue;
                var normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).normalized;
                start = (vertices[a] + vertices[b] + vertices[c]) / 3f + normal * .012f;
                found = gib.TryGetArmGrab(leftArm, start, radius * PlayerPhysicsHand.RadiusScale, out int bone, out _) &&
                    mesh.BoneParts[bone] == expectedPart;
            }
            if (found) break;
        }
        if (!found) { reportResult(false); yield break; }

        var hand = new PlayerPhysicsHand(transform, "Fixture physics grip", Physics.DefaultRaycastLayers, Array.Empty<Collider>());
        var pose = new Pose(start, Quaternion.identity);
        Step(true);
        bool started = gib.IsPrePulling;
        Step(false);
        bool cancelled = !gib.IsPrePulling && !hand.IsHolding && gib.CutMask == 0;

        GibTear tear = default;
        GibCut actualCut = default;
        Rigidbody grabbedBody = null;
        Vector3 expectedLocalPoint = default, expectedCarrierOffset = default;
        gib.OnArmTear = (cut, result) =>
        {
            tear = result;
            actualCut = cut;
            grabbedBody = result.Piece.Part(result.Piece.Data.BoneParts[result.Bone]).GetComponent<Rigidbody>();
            expectedLocalPoint = Quaternion.Inverse(grabbedBody.rotation) * (result.Point - grabbedBody.position);
            expectedCarrierOffset = Quaternion.Inverse(pose.rotation) * (result.HandTarget - pose.position);
        };
        Step(true);
        pose.position += Vector3.forward * .42f;
        Step(true);
        yield return null;
        yield return null;

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var carry = (PlayerPropCarry)typeof(PlayerPhysicsHand).GetField("carry", flags).GetValue(hand);
        var localPoint = (Vector3)typeof(PlayerPropCarry).GetField("localPoint", flags).GetValue(carry);
        var carrierOffset = (Vector3)typeof(PlayerPropCarry).GetField("carrierOffset", flags).GetValue(carry);
        bool handedOff = actualCut == expectedCut && hand.IsHolding && !gib.IsPrePulling && grabbedBody &&
            PlayerPropCarry.IsLocallyHeld(grabbedBody) && Vector3.Distance(localPoint, expectedLocalPoint) < .0001f &&
            Vector3.Distance(carrierOffset, expectedCarrierOffset) < .0001f;
        Step(false);
        bool dropped = !hand.IsHolding && !PlayerPropCarry.IsLocallyHeld(grabbedBody);
        hand.Dispose();
        gib.OnArmTear = null;
        if (tear.Piece) Destroy(tear.Piece.gameObject);
        props.Clear();
        gib.Deactivate();
        yield return null;
        reportResult(started && cancelled && handedOff && dropped && gib.Activate());

        void Step(bool grip) => hand.Step(pose, radius, Vector3.zero, true, grip, false, gib, leftHand: !leftArm);
    }

    private void Finish(string verdict)
    {
        Log(verdict);
        File.WriteAllText(Path.Combine(outDir, "result.txt"), report.ToString());
        Application.Quit(verdict.StartsWith("PASS") ? 0 : 1);
    }

    private static IEnumerator Wait(float s)
    {
        float end = Time.time + s;
        while (Time.time < end) yield return null;
    }

    private void Aim(Vector3 from, Vector3 at)
    {
        cam.transform.position = from;
        cam.transform.LookAt(at);
    }

    private IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        var rt = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
        Destroy(tex);
    }

    private void Box(string name, Vector3 pos, Vector3 size, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = new Material(lit) { color = color };
    }

    private static GameObject ChopCosmetic(GibBody gib, string bone, string name)
    {
        var host = Array.Find(gib.Source.bones, b => b && string.Equals(GibParts.StripSuffix(b.name.ToLowerInvariant()), bone,
            StringComparison.OrdinalIgnoreCase));
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(host, false);
        go.transform.localScale = Vector3.one * .06f;
        return go;
    }

    private static bool HasCopy(GibPiece piece, string name) =>
        piece && Array.Exists(piece.GetComponentsInChildren<MeshRenderer>(true), r => r.name == name);

    private GameObject Decal(Collider receiver, Vector3 point, Vector3 normal, float size, Color32 tint)
    {
        if (!receiver)
        {
            if (!Physics.Raycast(point + normal * .1f, -normal, out var hit, .5f)) return null;
            receiver = hit.collider;
        }
        if (receiver.attachedRigidbody && receiver.attachedRigidbody.GetComponent<GibPiecePart>()) { }
        if (decalMats == null) BuildDecals();
        decals++;
        var go = new GameObject("Decal");
        if (receiver.attachedRigidbody) go.transform.SetParent(receiver.transform, true);
        go.transform.SetPositionAndRotation(point + normal * (.002f + (decals % 16) * .0004f),
            Quaternion.LookRotation(-normal) * Quaternion.Euler(0, 0, Random.Range(0f, 360f)));
        go.transform.localScale = Vector3.one * size;
        if (go.transform.parent) go.transform.localScale = Vector3.one * size / Mathf.Max(.001f, go.transform.parent.lossyScale.x);
        go.AddComponent<MeshFilter>().sharedMesh = Quad;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = decalMats[Random.Range(0, decalMats.Length)];
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", tint);
        mr.SetPropertyBlock(block);
        return go;
    }

    private static Mesh quad;
    private static Mesh Quad
    {
        get
        {
            if (quad) return quad;
            quad = new Mesh();
            quad.vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(.5f, .5f), new Vector3(-.5f, .5f) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.RecalculateNormals();
            return quad;
        }
    }

    private void BuildDecals()
    {
        decalMats = new Material[bloodTextures.Length];
        for (int i = 0; i < decalMats.Length; i++)
            decalMats[i] = new Material(bloodShader) { name = bloodTextures[i].name + " decal", mainTexture = bloodTextures[i] };
    }
}
