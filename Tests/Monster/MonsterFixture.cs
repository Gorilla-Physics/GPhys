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

using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using GPhys.Types.Gore;
using GPhys.Types.Monster;
using UnityEngine;

public class MonsterFixture : MonoBehaviour
{
    public Mesh body, face;
    public Shader lit, unlit;
    public Material[] variantKeepers;
    public Object[] baked;
    public AudioClip[] clips;
    public string bakeReport;

    private static readonly string[] BoneNames =
    {
        "body_new", "head_new", "shoulder.L_new", "upper_arm.L_new", "forearm.L_new", "hand.L_new", "palm.01.L_new",
        "f_index.01.L_new", "f_index.02.L_new", "f_index.03.L_new", "thumb.01.L_new", "thumb.02.L_new", "thumb.03.L_new",
        "palm.02.L_new", "f_middle.01.L_new", "f_middle.02.L_new", "f_middle.03.L_new", "shoulder.R_new", "upper_arm.R_new",
        "forearm.R_new", "hand.R_new", "palm.01.R_new", "f_index.01.R_new", "f_index.02.R_new", "f_index.03.R_new",
        "thumb.01.R_new", "thumb.02.R_new", "thumb.03.R_new", "palm.02.R_new", "f_middle.01.R_new", "f_middle.02.R_new",
        "f_middle.03.R_new"
    };

    private readonly StringBuilder log = new();
    private string outDir;
    private Camera cam;

    private void Log(string s)
    {
        log.AppendLine(s);
        Debug.Log(s);
    }

    private void Finish(string verdict)
    {
        Log(verdict);
        File.WriteAllText(Path.Combine(outDir, "result.txt"), verdict + "\n" + log);
        Application.Quit(verdict.StartsWith("PASS") ? 0 : 1);
    }

    private IEnumerator Start()
    {
        outDir = Path.Combine(Application.dataPath, "..", "shots");
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-monsterOut") outDir = args[i + 1];
        Directory.CreateDirectory(outDir);
        Application.logMessageReceived += (msg, stack, type) => { if (type is LogType.Exception or LogType.Error) Log("ERROR " + msg + " " + stack); };

        MonsterHost.LitShader = () => lit;
        MonsterHost.UnlitShader = () => unlit;
        MonsterHost.Log = Log;
        MonsterHost.LoadBaked = _ => baked;
        var byName = new Dictionary<string, AudioClip>();
        foreach (var c in clips) if (c) byName[c.name] = c;
        AudioClip Clip(string name) => byName.TryGetValue(name, out var c) ? c : null;
        MonsterHost.LoadClip = Clip;
        MonsterHost.ClipNames = () => byName.Keys.Where(k => k.StartsWith("monster_"));
        GoreHost.LoadClip = Clip;
        GoreHost.ClipNames = () => byName.Keys.Where(k => k.StartsWith("gore_"));

        RenderSettings.ambientLight = new Color(.32f, .33f, .38f);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.15f;
        sun.color = new Color(1f, .95f, .88f);
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(42, -35, 0);
        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = .45f;
        fill.color = new Color(.6f, .7f, 1f);
        fill.transform.rotation = Quaternion.Euler(20, 150, 0);
        Box("Floor", new Vector3(0, -.1f, 0), new Vector3(14, .2f, 14), new Color(.3f, .32f, .28f));
        Box("Wall", new Vector3(0, 2.5f, 2.2f), new Vector3(14, 5, .2f), new Color(.42f, .4f, .38f));
        cam = new GameObject("Camera").AddComponent<Camera>();
        cam.fieldOfView = 45;
        cam.nearClipPlane = .02f;
        cam.backgroundColor = new Color(.22f, .24f, .28f);
        cam.clearFlags = CameraClearFlags.SolidColor;

        var normal = BuildRig("Ordinary gorilla", new Vector3(-.75f, 0f, 0f), 1f, out var normalSmr, out _, out _, out _);
        normalSmr.sharedMaterial = new Material(lit) { color = new Color(.35f, .2f, .12f) };
        var monster = BuildRig("Monster", new Vector3(.3f, 0f, 0f), 1.4f, out var smr, out var faceRenderer, out var head, out var handR);
        yield return null;

        var grip = new GameObject("Grip").transform;
        grip.SetParent(handR, false);
        grip.rotation = Quaternion.LookRotation(handR.position - monster.Find("forearm.R_new").position, monster.forward);
        grip.position = handR.position;

        float t0 = Time.realtimeSinceStartup;
        var look = MonsterLook.Apply(monster.gameObject, smr, faceRenderer, head, grip);
        while (look.Model == null && Time.realtimeSinceStartup - t0 < 10f) yield return null;
        var model = look.Model;
        if (model == null)
        {
            Finish("FAIL the baked monster did not go on the rig; baked: " + string.Join(", ", baked.Where(o => o).Select(o => o.GetType().Name + " " + o.name)));
            yield break;
        }
        yield return null;
        yield return null;
        Log($"Baked model on after {Time.realtimeSinceStartup - t0:F2} s: {bakeReport}");
        var albedo = model.Material.mainTexture as Texture2D;
        Log($"Albedo {(albedo ? $"{albedo.width}px {albedo.format}, readable {albedo.isReadable}" : "missing")}");
        if (!albedo || albedo.filterMode != FilterMode.Point || albedo.mipmapCount != 1)
        { Finish("FAIL the atlas must use point filtering without mipmaps"); yield break; }
        int tris = Enumerable.Range(0, model.Mesh.subMeshCount).Sum(i => (int)model.Mesh.GetIndexCount(i) / 3);
        if (model.Mesh.subMeshCount != 4 || tris <= 0) { Finish("FAIL the baked mesh is missing material roles"); yield break; }
        var weights = model.Mesh.boneWeights;
        int badWeights = 0;
        foreach (var w in weights) if (Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) > .01f) badWeights++;
        if (badWeights > 0) { Finish($"FAIL {badWeights} vertices have weights that do not add up"); yield break; }
        if (!smr.forceRenderingOff || faceRenderer.forceRenderingOff == false) { Finish("FAIL the gorilla body or face is still drawn"); yield break; }
        var skin = FindSkin(monster, smr);
        if (!skin || skin.sharedMesh != model.Mesh) { Finish("FAIL the monster skin is not on the rig"); yield break; }
        if (!look.Face || look.Eyes.Length != 1 || !look.Saw) { Finish("FAIL the face, optics or saw is missing"); yield break; }
        var trimmed = monster.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(r => r.name == "Monster gorilla body");
        if (!trimmed || trimmed.sharedMesh == body || trimmed.sharedMesh.GetIndexCount(0) >= body.GetIndexCount(0))
        { Finish("FAIL the right forearm was not removed from the body copy"); yield break; }
        Log($"Mesh {model.Mesh.vertexCount} vertices, {tris} triangles; {model.Eyes.Length} optics");
        {
            var fb = face.bounds;
            var faceToMesh = monster.worldToLocalMatrix * faceRenderer.transform.localToWorldMatrix;
            Log($"Gorilla face centre in body-mesh space {faceToMesh.MultiplyPoint3x4(fb.center)}, size {fb.size}");
        }
        float bladeLength = Vector3.Distance(look.Saw.BladeStart, look.Saw.BladeEnd);
        Log($"Blade {bladeLength:F2} m long, radius {look.Saw.BladeRadius:F3} m");
        if (Mathf.Abs(bladeLength - .26f * monster.lossyScale.x) > .005f) { Finish("FAIL the blade is the wrong size"); yield break; }

        foreach (var name in new[] { "monster_saw_start", "monster_saw_idle", "monster_saw_revup", "monster_saw_run", "monster_saw_revdown",
                     "monster_saw_stop", "monster_saw_cut" })
        {
            var clip = MonsterAudio.Clip(name);
            if (!clip || clip.length < .5f) { Finish("FAIL sound " + name + " did not load"); yield break; }
            Log($"  {name}: {clip.length:F2} s, {clip.channels} ch, {clip.frequency} Hz");
        }
        var seen = new System.Collections.Generic.HashSet<string>();
        for (int i = 0; i < 40; i++) { var c = MonsterAudio.Pick("monster_step"); if (c) seen.Add(c.name); }
        Log($"Footsteps: {seen.Count} variants ({string.Join(", ", seen)})");
        if (seen.Count < 4) { Finish("FAIL footsteps do not vary"); yield break; }
        foreach (var group in new[] { "gore_splat", "gore_limb_rip", "gore_bone_snap", "gore_spurt" })
        {
            var clip = GoreAudio.Clip(group);
            if (!clip) { Finish("FAIL gore sound " + group + " did not load"); yield break; }
        }
        Log($"Sounds: {byName.Count} clips ({byName.Keys.Count(k => k.StartsWith("gore_"))} gore)");

        var chain = look.Saw.transform.Find("Saw pieces/Bar/Chain").GetComponent<MeshFilter>();
        var chainRenderer = chain.GetComponent<MeshRenderer>();
        var chainMesh = chain.sharedMesh;
        var prop = new MaterialPropertyBlock();
        int textureOffset = Shader.PropertyToID("_MainTex_ST");
        if (look.Saw.Deployed || look.Saw.BladeRadius <= 0f) { Finish("FAIL the stowed blade state is invalid"); yield break; }
        look.Saw.StartEngine(false);
        look.Saw.Running = true;
        if (look.Saw.Deployed) { Finish("FAIL cutting is enabled before deployment"); yield break; }
        float limit = Time.realtimeSinceStartup + 3f;
        while (!look.Saw.Deployed && Time.realtimeSinceStartup < limit) yield return null;
        chainRenderer.GetPropertyBlock(prop);
        float before = prop.GetVector(textureOffset).z;
        yield return new WaitForSeconds(.07f);
        chainRenderer.GetPropertyBlock(prop);
        if (!look.Saw.Deployed || chain.sharedMesh != chainMesh || Mathf.Approximately(before, prop.GetVector(textureOffset).z))
        { Finish("FAIL running did not deploy and scroll the baked chain"); yield break; }
        var handPose = handR.localRotation;
        var headPose = head.localRotation;
        var bladeInHand = handR.InverseTransformPoint(look.Saw.BladeEnd);
        var eyeInHead = head.InverseTransformPoint(look.Eyes[0].position);
        var originalBladeEnd = look.Saw.BladeEnd;
        handR.localRotation = handPose * Quaternion.Euler(18f, 45f, 26f);
        head.localRotation = headPose * Quaternion.Euler(-12f, 35f, 8f);
        yield return null;
        if (look.Saw.transform.parent != handR ||
            Vector3.Distance(look.Saw.BladeEnd, originalBladeEnd) < .02f ||
            Vector3.Distance(look.Saw.BladeEnd, handR.TransformPoint(bladeInHand)) > .001f ||
            Vector3.Distance(look.Eyes[0].position, head.TransformPoint(eyeInHead)) > .001f ||
            skin.bones[model.SawBone] != handR || skin.bones[model.HeadBone] != head)
        { Finish("FAIL the saw, eye, or baked skin detached from the live rig pose"); yield break; }
        handR.localRotation = handPose;
        head.localRotation = headPose;
        Log("Baked skin, saw and eye stayed on the live hand and head during pose changes.");

        var extended = look.Saw.BladeEnd;
        look.Saw.Running = false;
        if (look.Saw.Deployed) { Finish("FAIL cutting is still enabled when stopping"); yield break; }
        yield return new WaitForSeconds(.7f);
        if (Vector3.Distance(extended, look.Saw.BladeEnd) < .06f) { Finish("FAIL the blade did not retract"); yield break; }
        AudioListener.volume = 0f;

        var focus = smr.bounds.center;
        float h = smr.bounds.size.y;
        var mid = (focus + normalSmr.bounds.center) * .5f;
        var front = Vector3.ProjectOnPlane(look.Face.forward, Vector3.up).normalized;
        var side = Vector3.Cross(Vector3.up, front);
        var wall = GameObject.Find("Wall").transform;
        wall.position = new Vector3(focus.x, 2.5f, focus.z) - front * 2.4f;
        wall.rotation = Quaternion.LookRotation(front);
        Aim(mid + (front * 3.2f + side * .2f + Vector3.up * .15f) * h * .9f, mid);
        yield return Shot("01_front_with_ordinary_gorilla");
        Aim(focus + (front * 1.9f + side * 1.6f + Vector3.up * .35f) * h * .75f, focus);
        yield return Shot("02_three_quarter");
        Aim(focus + (-front * 2.4f - side * 1.3f + Vector3.up * .5f) * h * .75f, focus);
        yield return Shot("03_back");
        var faceAt = look.Face.position;
        Aim(faceAt + look.Face.forward * .55f * h * .55f + Vector3.up * .02f, faceAt);
        yield return Shot("04_face");
        Aim(faceAt + (look.Face.forward * .8f + look.Face.right * .55f) * h * .5f, faceAt);
        yield return Shot("05_face_side");
        Aim(faceAt + (look.Face.forward * .5f - look.Face.right * .75f + Vector3.up * .2f) * h * .55f, faceAt);
        yield return Shot("05b_face_other_side");
        var chestAt = monster.TransformPoint(new Vector3(0f, -.03f, .09f));
        Aim(chestAt + (front * .55f + side * .18f + Vector3.up * .08f) * h * .6f, chestAt);
        yield return Shot("05d_chest");
        Transform Find(string n) { foreach (var t in monster.GetComponentsInChildren<Transform>()) if (t.name == n) return t; return null; }
        var handL = Find("hand.L_new");
        Aim(handL.position + (front * .6f - side * .9f + Vector3.up * .1f) * h * .3f, handL.position - Vector3.up * .05f);
        yield return Shot("05c_claws");
        void Turn(string from, string sideTag, Vector3 axis, float degrees)
        {
            var pivot = Find(from).position;
            string[] chain = from.StartsWith("upper") ? new[] { "upper_arm", "forearm", "hand", "palm", "f_", "thumb" } : new[] { "forearm", "hand", "palm", "f_", "thumb" };
            foreach (var t in monster.GetComponentsInChildren<Transform>())
            {
                if (!t.name.EndsWith(sideTag + "_new")) continue;
                foreach (var c in chain) if (t.name.StartsWith(c)) { t.RotateAround(pivot, axis, degrees); break; }
            }
        }
        Turn("upper_arm.L_new", ".L", monster.right, -55f);
        Turn("upper_arm.L_new", ".L", monster.forward, -15f);
        Turn("forearm.L_new", ".L", monster.right, -25f);
        Turn("upper_arm.R_new", ".R", monster.right, -35f);
        Turn("forearm.R_new", ".R", monster.right, -30f);
        yield return null;
        Aim(focus + (front * 2.4f + side * 1.2f + Vector3.up * .3f) * h * .75f, focus);
        yield return Shot("11_posed");
        var sawAt = (look.Saw.BladeStart + look.Saw.transform.position) * .5f;
        Aim(sawAt + (look.Saw.transform.right * 1.1f + look.Saw.transform.up * .45f - look.Saw.transform.forward * .2f) * .7f, sawAt + look.Saw.transform.forward * .15f);
        yield return Shot("06_saw_right");
        Aim(sawAt + (-look.Saw.transform.right * 1.1f + look.Saw.transform.up * .55f + look.Saw.transform.forward * .1f) * .7f, sawAt + look.Saw.transform.forward * .15f);
        yield return Shot("07_saw_left");
        var tip = look.Saw.BladeEnd;
        Aim(tip + look.Saw.transform.right * .25f + look.Saw.transform.up * .08f, tip - look.Saw.transform.forward * .12f);
        yield return Shot("08_chain_close");
        Aim(handR.position + (front * 1.3f + side * .9f + Vector3.up * .5f) * h * .5f, handR.position);
        yield return Shot("09_saw_in_hand");

        look.Undress();
        yield return null;
        yield return null;
        if (smr.forceRenderingOff || faceRenderer.forceRenderingOff || FindSkin(monster, smr)) { Finish("FAIL undressing did not restore the gorilla"); yield break; }
        Aim(focus + (front * 2.6f + side * .4f + Vector3.up * .2f) * h * .75f, focus);
        yield return Shot("10_undressed");
        var ghost = BuildRig("Ghost fixture", new Vector3(0f, 0f, -2f), 1f, out var ghostSkin,
            out var ghostFace, out _, out _);
        var ghostBody = ghost.gameObject.AddComponent<GibBody>();
        ghostBody.Source = ghostSkin;
        ghostBody.Face = ghostFace;
        ghostBody.RigRoot = ghost;
        ghostBody.Owner = "ghost-fixture";
        ghostBody.CosmeticsReady = () => ghost.gameObject.activeInHierarchy;
        bool lethal = false;
        int remainingVertices = 0;
        GibPiece corpse = null;
        ghostBody.OnLethalCut = _ =>
        {
            lethal = true;
            remainingVertices = ghostBody.Overlay.sharedMesh.vertexCount;
            corpse = ghostBody.Die(Vector3.zero, null, true, 74);
            ghost.gameObject.SetActive(false);
        };
        var arm = ghostBody.ApplyCut(GibCut.ForearmR, Vector3.right, 72);
        if (!arm || lethal || GibParts.Has(ghostBody.IntactParts, GibPart.ForearmR))
        { Finish("FAIL the ghost lost no forearm or died from a nonlethal cut"); yield break; }
        var headPiece = ghostBody.ApplyCut(GibCut.Head, Vector3.up, 73);
        if (!headPiece || !lethal || !corpse || !corpse.Corpse || corpse.Data.VertexCount != remainingVertices ||
            ghost.gameObject.activeSelf)
        { Finish("FAIL the lethal ghost cut did not leave the remaining mesh as a corpse"); yield break; }

        ghostBody.Deactivate();
        ghost.position += Vector3.right * 6f;
        ghost.gameObject.SetActive(true);
        yield return null;
        if (!arm || !headPiece || !corpse || corpse.transform.IsChildOf(ghost) ||
            ghostBody.Active || ghostBody.Holding || ghostSkin.forceRenderingOff || ghostFace.forceRenderingOff)
        { Finish("FAIL resetting the ghost affected its old gibs or did not restore its visuals"); yield break; }
        Log("Ghost forearm cut, lethal cut, remaining corpse and lobby reset passed.");
        Finish("PASS chainsaw monster look, saw, sounds, undress and ghost gibs");
    }

    private static SkinnedMeshRenderer FindSkin(Transform root, SkinnedMeshRenderer original)
    {
        foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r != original && r.name == "Monster skin") return r;
        return null;
    }

    private Transform BuildRig(string name, Vector3 at, float scale, out SkinnedMeshRenderer smr, out Renderer faceRenderer, out Transform head, out Transform handR)
    {
        var root = new GameObject(name).transform;
        var meshGo = new GameObject("gorilla_new");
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
        smr = meshGo.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = body;
        smr.bones = bones;
        smr.rootBone = bones[0];
        smr.updateWhenOffscreen = true;
        smr.sharedMaterials = new Material[body.subMeshCount];
        var plain = new Material(lit) { color = new Color(.3f, .3f, .3f) };
        var mats = new Material[body.subMeshCount];
        for (int i = 0; i < mats.Length; i++) mats[i] = plain;
        smr.sharedMaterials = mats;
        head = bones[1];
        handR = bones[20];
        var faceGo = new GameObject("gorillaface");
        faceGo.transform.SetParent(head, false);
        faceGo.transform.localPosition = -head.localPosition;
        faceGo.AddComponent<MeshFilter>().sharedMesh = face;
        faceRenderer = faceGo.AddComponent<MeshRenderer>();
        faceRenderer.sharedMaterial = new Material(lit) { color = new Color(.85f, .75f, .6f) };

        var bounds = body.bounds;
        float s = (bounds.size.y > .001f ? .9f / bounds.size.y : 1f) * scale;
        root.localScale = Vector3.one * s;
        root.position = at;
        root.position += new Vector3(0f, -(root.TransformPoint(bounds.min).y), 0f);
        return root;
    }

    private void Box(string name, Vector3 pos, Vector3 size, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.position = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = new Material(lit) { color = color };
    }

    private void Aim(Vector3 from, Vector3 at)
    {
        cam.transform.position = from;
        cam.transform.rotation = Quaternion.LookRotation(at - from, Vector3.up);
    }

    private IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        Destroy(rt);
        Destroy(tex);
        Log("Shot " + name);
    }
}
