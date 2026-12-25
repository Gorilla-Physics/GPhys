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

// Turns the repaired gun, its textures and its sounds into PortalGun_P and the two gun sized portals. Editor only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class ImportPortalGun
{
    const string Root = "Assets/BundledAssets/GPhys/";
    internal const string Models = Root + "Models/PortalGun", Materials = Root + "Materials/PortalGun", Sounds = Root + "Audio/PortalGun", Prefabs = Root + "Prefabs/";
    // portal's own size, then a bit more because it looked tiny on a gorilla.
    const float Bigger = 1.25f, HU = .02f * Bigger;
    // from fit_grip.py. where the bar crosses the right palm in real metres, and how far it leans over so both fingers reach round it.
    // that only rolls the gun, the barrel still goes where the hand points.
    const float Lean = 15f;
    static readonly Vector3 Fist = new Vector3(.043f, .074f, 0f), HandSize = new Vector3(1.094f, 1.094f, .837f);
    internal static Vector3 InHand(bool left) => new Vector3((left ? -Fist.x : Fist.x) / HandSize.x, Fist.y / HandSize.y, 0f);
    internal static readonly Vector3 Handle = At(new[] { .04f, 1.65f, 3.76f });
    static Vector3 At(float[] p) => new Vector3(-p[0], p[1], p[2]) * HU;
    static readonly string[] Clips = { "draw", "idle", "fire1", "fizzle", "holster", "idletolow", "lowtoidle", "lowidle", "pickup", "release" };

    [Serializable] class Point { public string bone; public float[] gun; }
    [Serializable] class Points { public Point muzzle, light, claw1, claw2, claw3; }

    public static void Build(string from)
    {
        foreach (string folder in new[] { Models, Materials, Sounds }) Directory.CreateDirectory(folder);
        File.Copy(Path.Combine(from, "out/PortalGun.fbx"), Models + "/PortalGun.fbx", true);
        foreach (var (map, name) in new[] { ("v_portalgun", "v_portalgun"), ("v_portalgun_glass", "v_portalgun_glass"), ("w_portalgun", "portalgun_under_skin") })
            File.Copy(Path.Combine(from, "tex", map + ".png"), $"{Materials}/{name}.png", true);
        foreach (string wav in Directory.GetFiles(Path.Combine(from, "portal1/sound/weapons/portalgun"), "*.wav")) File.Copy(wav, Sounds + "/" + Path.GetFileName(wav), true);
        MakeDot(Materials + "/portalgun_dot.png");
        AssetDatabase.Refresh();

        Texture2D Map(string map)
        {
            var import = (TextureImporter)AssetImporter.GetAtPath($"{Materials}/{map}.png");
            import.maxTextureSize = 1024;
            import.alphaIsTransparency = map == "portalgun_dot";
            import.textureCompression = TextureImporterCompression.CompressedHQ;
            import.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"{Materials}/{map}.png");
        }
        Material Make(string name, string shader, string map, float smooth = 0f)
        {
            var made = new Material(Shader.Find("Universal Render Pipeline/" + shader)) { name = name };
            made.SetTexture("_BaseMap", Map(map));
            made.SetColor("_BaseColor", Color.white);
            if (shader == "Lit") made.SetFloat("_Smoothness", smooth);
            return made;
        }
        var shell = Keep(Make("portalgun", "Lit", "v_portalgun", .5f), Materials + "/portalgun.mat");
        var glass = Keep(Make("portalgun_glass", "Unlit", "v_portalgun_glass"), Materials + "/portalgun_glass.mat");
        var under = Keep(Make("portalgun_under", "Lit", "portalgun_under_skin", .4f), Materials + "/portalgun_under.mat");
        var light = Make("portalgun_glow", "Particles/Unlit", "portalgun_dot");
        light.SetFloat("_Surface", 1f);
        light.SetFloat("_Blend", 2f);
        light.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        light.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        light.SetFloat("_ZWrite", 0f);
        light.SetFloat("_Cull", 0f);
        light.SetOverrideTag("RenderType", "Transparent");
        light.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        light.renderQueue = 3000;
        var glow = Keep(light, Materials + "/portalgun_glow.mat");
        var ballSkin = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "portalgun_ball" };
        var ball = Keep(ballSkin, Materials + "/portalgun_ball.mat");

        var controller = Import(shell, glass, under);

        var root = new GameObject("PortalGun_P");
        Transform Child(string name, Transform parent, Vector3 at = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }
        var model = Child("Model", root.transform);
        var gun = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Models + "/PortalGun.fbx"));
        PrefabUtility.UnpackPrefabInstance(gun, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        gun.name = "PortalGun";
        gun.transform.SetParent(model, false);
        // blender's forward comes in backwards.
        gun.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * gun.transform.localRotation;
        var animator = gun.GetComponent<Animator>() ? gun.GetComponent<Animator>() : gun.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        // the points were measured with it idling, so pose it like that first.
        AssetDatabase.LoadAllAssetsAtPath(Models + "/PortalGun.fbx").OfType<AnimationClip>().First(c => c.name == "idle").SampleAnimation(gun, 0f);

        var skin = gun.GetComponentsInChildren<SkinnedMeshRenderer>().Single();
        skin.name = "Body";
        skin.updateWhenOffscreen = true;
        // the fbx leaves a scale on this, and feeling for the surface with the other hand needs it gone.
        skin.transform.SetParent(model, false);
        skin.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        skin.transform.localScale = Vector3.one;
        if (skin.sharedMaterials.Length != 3 || new[] { shell, glass, under }.Except(skin.sharedMaterials).Any())
            throw new Exception("gun materials came in as " + string.Join(", ", skin.sharedMaterials.Select(m => m ? m.name : "nothing")));

        var bones = gun.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        var points = JsonUtility.FromJson<Points>(File.ReadAllText(Path.Combine(from, "out/points.json")));
        Transform Pin(string name, Point p)
        {
            var t = Child(name, root.transform, At(p.gun));
            t.SetParent(bones[p.bone], true);
            return t;
        }
        var muzzle = Pin("muzzle", points.muzzle);
        Pin("claw1", points.claw1);
        Pin("claw2", points.claw2);
        Pin("claw3", points.claw3);

        // same grip in both. the gun flips the lean over for the left.
        Child("grip", root.transform, Handle).localRotation = Quaternion.AngleAxis(-Lean, Vector3.forward);
        foreach (bool left in new[] { false, true })
        {
            var turn = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            Vector3 swung = turn * Handle;
            var hold = Child(left ? "HoldPointLeft" : "HoldPoint", root.transform,
                InHand(left) - new Vector3(swung.x / HandSize.x, swung.y / HandSize.y, swung.z / HandSize.z));
            hold.localRotation = turn;
        }

        var beams = Child("Beams", root.transform).gameObject.AddComponent<LineRenderer>();
        beams.sharedMaterial = glow;
        beams.useWorldSpace = true;
        beams.positionCount = 6;
        beams.widthMultiplier = .016f;
        beams.enabled = false;

        var flash = Particles(Child("Flash", muzzle), glow, 14, .12f, .02f, .09f, .6f, 25f);
        flash.transform.rotation = Quaternion.identity;

        var shot = Child("Shot", root.transform);
        var trail = shot.gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = glow;
        trail.time = .16f;
        trail.startWidth = .11f;
        trail.endWidth = 0f;
        trail.minVertexDistance = .05f;
        var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        UnityEngine.Object.DestroyImmediate(core.GetComponent<Collider>());
        core.name = "Ball";
        core.transform.SetParent(shot, false);
        core.transform.localScale = Vector3.one * .07f;
        core.GetComponent<Renderer>().sharedMaterial = ball;
        core.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Particles(Child("Burst", shot), glow, 40, .55f, .02f, .07f, 2.6f, 70f);
        shot.gameObject.SetActive(false);

        PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "PortalGun_P.prefab");
        UnityEngine.Object.DestroyImmediate(root);

        Hole("Portal_P", "PortalGunBlue_P");
        Hole("Orange_Portal_P", "PortalGunOrange_P");
        AssetDatabase.SaveAssets();
        Debug.Log("portal gun prefabs built");
    }

    static AnimatorController Import(Material shell, Material glass, Material under)
    {
        string path = Models + "/PortalGun.fbx";
        var import = (ModelImporter)AssetImporter.GetAtPath(path);
        import.animationType = ModelImporterAnimationType.Generic;
        import.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        import.importCameras = import.importLights = false;
        import.globalScale = Bigger;
        import.isReadable = true;   // the other hand feels for the surface
        import.animationCompression = ModelImporterAnimationCompression.Off;
        import.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        var clips = import.defaultClipAnimations;
        foreach (var clip in clips)
        {
            clip.name = clip.takeName.Split('|').Last();
            clip.loopTime = clip.name is "idle" or "lowidle";
        }
        import.clipAnimations = clips.Where(c => Clips.Contains(c.name)).ToArray();
        foreach (var (name, material) in new[] { ("portalgun", shell), ("portalgun_glass", glass), ("portalgun_under", under) })
            import.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
        import.SaveAndReimport();

        var made = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name);
        string at = Models + "/PortalGun.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(at);
        if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(at);
        var machine = controller.layers[0].stateMachine;
        foreach (var old in machine.states) machine.RemoveState(old.state);
        foreach (string name in Clips)
        {
            if (!made.TryGetValue(name, out var clip)) throw new Exception($"no {name} in the fbx, it has " + string.Join(", ", made.Keys));
            var state = machine.AddState(name);
            state.motion = clip;
            state.writeDefaultValues = false;
            if (name == "draw") machine.defaultState = state;
        }
        EditorUtility.SetDirty(controller);
        return controller;
    }

    static ParticleSystem Particles(Transform on, Material skin, short count, float life, float small, float big, float speed, float angle)
    {
        var made = on.gameObject.AddComponent<ParticleSystem>();
        var main = made.main;
        main.playOnAwake = main.loop = false;
        main.duration = life;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * .5f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(small, big);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .3f, speed);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 64;
        var emission = made.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
        var shape = made.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = .02f;
        var fade = made.sizeOverLifetime;
        fade.enabled = true;
        fade.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        made.GetComponent<ParticleSystemRenderer>().sharedMaterial = skin;
        return made;
    }

    // the toolgun's portals at the size the gun shoots them. 64 by 112 units.
    static void Hole(string from, string to)
    {
        var made = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + from + ".prefab"));
        made.name = to;
        var inner = made.transform.GetChild(0);
        var rim = made.GetComponentsInChildren<Transform>(true).First(t => t.name == "Rim").GetComponent<Renderer>();
        Vector3 now = rim.bounds.size, scale = inner.localScale;
        inner.localScale = new Vector3(scale.x * 1.22f / now.x, scale.y, scale.z * 2.14f / now.y);
        PrefabUtility.SaveAsPrefabAsset(made, Prefabs + to + ".prefab");
        UnityEngine.Object.DestroyImmediate(made);
    }

    static void MakeDot(string path)
    {
        if (File.Exists(path)) return;
        const int n = 64;
        var dot = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 32f, a = Mathf.Clamp01(1f - r);
                dot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        File.WriteAllBytes(path, dot.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(dot);
    }

    // same asset, new contents, so nothing pointing at it breaks when it's built again.
    static T Keep<T>(T made, string path) where T : UnityEngine.Object
    {
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!old)
        {
            AssetDatabase.CreateAsset(made, path);
            return made;
        }
        EditorUtility.CopySerialized(made, old);
        old.name = Path.GetFileNameWithoutExtension(path);
        EditorUtility.SetDirty(old);
        return old;
    }
}
