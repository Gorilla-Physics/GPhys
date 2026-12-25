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
using System.Reflection;
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEngine;
using UnityEngine.AI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public sealed partial class PossessionVideo : MonoBehaviour
{
    private const string Key = "GPhys.PossessionVideo";
    private static readonly string[] Prefabs = { "PitDrone_P", "HGrunt_P", "Strider_P", "Gunship_P", "Barney_P", "Scientist_P" };
    private static readonly string[] Display = { "Pit Drone", "HECU Soldier", "Strider", "Gunship", "Barney Calhoun", "Scientist" };
    private Camera view, observer;
    private GTPlayer player;
    private Transform left, right;
    private RenderTexture output, inset;
    private Texture2D frame;
    private int frameNumber;
    private string results = "";
    private int subtitleIndex;

#if UNITY_EDITOR
    public static void Begin()
    {
        File.WriteAllText("Capture/captions.srt", "");
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Register()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            new GameObject(nameof(PossessionVideo)).AddComponent<PossessionVideo>();
        };
    }

    private IEnumerator Start()
    {
        bool cameraAudit = SessionState.GetBool(Key + ".CameraAudit", false);
        SessionState.SetBool(Key + ".CameraAudit", false);
        var record = cameraAudit ? RecordCameraAudit() : Record();
        while (true)
        {
            object step;
            try
            {
                if (!record.MoveNext()) break;
                step = record.Current;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.Exit(1);
                yield break;
            }
            yield return step;
        }
        EditorApplication.Exit(0);
    }

    private IEnumerator Record()
    {
        Time.captureFramerate = 30;
        ConfigureStage();
        var controls = CheckGroundControls();
        while (controls.MoveNext()) yield return controls.Current;
        var proxy = CheckProxyGroundControls();
        while (proxy.MoveNext()) yield return proxy.Current;
        var bundle = AssetBundle.LoadFromFile(File.ReadAllText("bundle-path.txt").Trim());
        Require(bundle, "The gphys bundle could not be loaded.");
        var roster = CheckRoster(bundle);
        while (roster.MoveNext()) yield return roster.Current;
        foreach (var item in Prefabs.Select((name, index) => (name, index)))
        {
            string path = bundle.GetAllAssetNames().FirstOrDefault(asset => asset.EndsWith("/" + item.name + ".prefab", StringComparison.OrdinalIgnoreCase));
            Require(path != null, "Missing prefab " + item.name);
            var model = Instantiate(bundle.LoadAsset<GameObject>(path));
            model.name = item.name;
            if (item.index == 2 || item.index == 3) model.transform.position = Vector3.up * (item.index == 3 ? 5.5f : 14.5f);
            var actor = item.index == 3 ? model.AddComponent<GunShip>() : model.AddComponent<GNPC>();
            if (item.index != 3 && model.TryGetComponent<NavMeshAgent>(out var walker))
            {
                walker.enabled = true;
                Require(walker.Warp(new Vector3(0f, -.05f + walker.baseOffset, 0f)), "The prefab could not bind to the test floor: " + item.name);
            }
            actor.CurrentHealth = 65 + item.index * 15;
            actor.maxHealth = 200;
            actor.PossessedCameraDistance = item.index == 2 ? 19f : item.index == 3 ? 15f : 2.8f;
            var actualRig = new NpcPossessionRig(model.transform, model.GetComponentInChildren<Animator>(true));
            if (item.index is 0 or 1 or 4 or 5)
                Require(actualRig.Left != null && actualRig.Right != null, item.name + " did not resolve both arms.");
            if (actualRig.Head == null)
            {
                var bounds = model.GetComponentsInChildren<Renderer>().Select(renderer => renderer.bounds).ToArray();
                if (bounds.Length > 0)
                {
                    var total = bounds[0];
                    foreach (var extent in bounds) total.Encapsulate(extent);
                    actor.Height = Mathf.Max(.25f, total.max.y - model.transform.position.y - total.size.y * .23f);
                    if (!actualRig.View && (item.index is 2 or 3))
                    {
                        var socket = new GameObject("PossessionView").transform;
                        socket.SetParent(model.transform);
                        socket.localPosition = new Vector3(0f, actor.Height, total.extents.z * .8f);
                    }
                }
            }

            HEVSuit.IsDesktop = true;
            Require(NpcPossession.TryBegin(actor), "Possession did not start for " + item.name);
            var control = NpcPossession.Active;
            Require(player.disableMovement && !GlobalEffects.ScreenEffects.Instance.Skin.activeSelf, "Player movement or visibility stayed enabled.");
            Require(!HEVSuit.Instance.currentHoldable, "Player weapon stayed selected.");
            Require(VRGUI.Instance.Health == actor.CurrentHealth, "NPC health did not reach the HUD.");

            int first = frameNumber;
            Set(control, "thirdPerson", true);
            Set(control, "yaw", -30f);
            Set(control, "pitch", item.index == 2 ? 19f : item.index == 3 ? 10f : 17f);
            yield return null;
            for (int i = 0; i < 44; i++)
            {
                Set(control, "yaw", -30f + i * .9f);
                yield return null;
                Capture();
            }
            Vector3 toCamera = (view.transform.position - actor.EyePosition()).normalized;
            Require(control.CanContinuePrimaryAttack &&
                Vector3.Dot(control.PrimaryAimDirection, view.transform.forward) > .999f,
                "A running burst would not follow live PC aim.");
            Require(Vector3.Dot(control.ViewDirection, view.transform.forward) > .999f &&
                Vector3.Dot(control.ViewDirection, toCamera) < -.7f,
                "Third-person aim followed camera position instead of view direction.");
            Caption(first, frameNumber, Display[item.index] + "  |  PC third person");

            first = frameNumber;
            Set(control, "thirdPerson", false);
            Set(control, "pitch", 7f);
            for (int i = 0; i < 25; i++)
            {
                Set(control, "yaw", 15f - i * .9f);
                yield return null;
                Capture();
            }
            Caption(first, frameNumber, Display[item.index] + "  |  PC first person");
            control.Release();
            Require(!NpcPossession.Active && HEVSuit.Instance.currentHoldable, "Desktop release did not restore the weapon.");

            first = frameNumber;
            HEVSuit.IsDesktop = false;
            Require(NpcPossession.TryBegin(actor), "Simulated VR possession did not start.");
            var vrControl = NpcPossession.Active;
            Set(vrControl, "thirdPerson", true);
            Vector3 start = actor.transform.position;
            actor.CurrentHealth -= 24;

            if (item.index == 0)
            {
                const float headHeight = 1.65f;
                var retracted = new Vector3(.25f, 1.41f, .15f);
                var extended = new Vector3(.25f, 1.41f, .62f);
                right.localPosition = retracted;
                view.transform.localRotation = Quaternion.identity;
                yield return null;
                yield return null;
                var hand = actualRig.Right;
                var from = hand.Position;
                hand.Drive(extended - Vector3.up * headHeight, Quaternion.identity, view.transform.position, Quaternion.identity);
                var to = hand.Position;
                Require(Vector3.Distance(from, to) > .05f, "Controller motion did not move the wrist.");
                var pad = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pad.name = "Melee test target";
                pad.transform.position = Vector3.Lerp(from, to, .8f);
                pad.transform.localScale = Vector3.one * .12f;
                var target = pad.AddComponent<GNPC>();
                pad.GetComponent<Renderer>().material.color = new Color(1f, .48f, .11f);
                Physics.SyncTransforms();
                for (int i = 0; i < 16; i++) { yield return null; Capture(actor); }
                right.localPosition = extended;
                yield return null;
                yield return null;
                Require(target.MeleeHits == 1, "The Pit Drone swing did not connect exactly once.");
                results += "PASS Pit Drone: tracked wrist movement reached the target and registered exactly one melee hit.\n";
                pad.GetComponent<Renderer>().material.color = Color.green;
                for (int i = 0; i < 14; i++) { yield return null; Capture(actor); }
                Caption(first, frameNumber, "Pit Drone  |  Simulated VR claw hit  |  Side view inset");
                first = frameNumber;
                Destroy(pad);
            }
            float highestClimb = 0f;
            for (int i = 0; i < 78; i++)
            {
                ControllerInputPoller.Move = i > 20 && i < 44 ? new Vector2(.28f, .45f) : Vector2.zero;
                ControllerInputPoller.AirMove = item.index == 3 && i > 20 && i < 44 ? Vector2.up : Vector2.zero;
                view.transform.localRotation = Quaternion.Euler(actualRig.Left != null ? 16f : 6f, Mathf.Sin(i * .055f) * 22f, 0f);
                left.localPosition = new Vector3(-.25f, 1.37f + Mathf.Sin(i * .15f) * .12f, .44f);
                right.localPosition = new Vector3(.24f, 1.38f, .39f + Mathf.Sin(i * .27f) * .24f);
                yield return null;
                if (ControllerInputPoller.AirMove.y > 0f)
                    highestClimb = Mathf.Max(highestClimb, actor.transform.position.y - start.y);
                Capture(actualRig.Left != null ? actor : null);
            }
            Require(Vector3.Distance(start, actor.transform.position) > .1f, "Simulated VR locomotion did not move " + item.name);
            if (item.index == 3) Require(highestClimb > .35f, $"Gunship only climbed {highestClimb:F2} m while the right stick was held.");
            Require(VRGUI.Instance.Health == actor.CurrentHealth, "Damage did not update the possessed HUD.");
            Caption(first, frameNumber, Display[item.index] + "  |  Simulated VR first person  |  NPC health " + actor.CurrentHealth);

            Transform aimer = actualRig.Right == null ? view.transform : right;
            aimer.rotation = Quaternion.Euler(12f, 55f, 0f);
            yield return null;
            Vector3 firstAim = vrControl.PrimaryAimDirection;
            aimer.rotation = Quaternion.Euler(33f, -38f, 0f);
            yield return null;
            yield return null;
            Require(Vector3.Dot(vrControl.PrimaryAimDirection, aimer.forward) > .999f &&
                Vector3.Dot(firstAim, vrControl.PrimaryAimDirection) < .7f,
                "A running burst would not follow live VR aim.");
            right.localRotation = Quaternion.identity;

            GPhys.Plugin.Instance.menuEnabled = true;
            yield return null;
            yield return null;
            Require(NpcPossession.Active, "Opening the menu released control.");
            Require(!vrControl.CanContinuePrimaryAttack, "A running burst could continue through the menu.");
            GPhys.Plugin.Instance.menuEnabled = false;
            actor.Kill();
            Require(!vrControl.CanContinuePrimaryAttack, "A running burst could continue after possession ended.");
            Require(!NpcPossession.Active && !player.disableMovement && GlobalEffects.ScreenEffects.Instance.Skin.activeSelf &&
                    VRGUI.Instance.Health == 100 && HEVSuit.Instance.currentHoldable, "Death did not restore player, HUD, and weapon.");
            results += $"PASS {Display[item.index]}: PC views, simulated VR movement, HUD, menu gate, death release. Arm rig: {actualRig.Left != null && actualRig.Right != null}\n";
            Destroy(model);
            ControllerInputPoller.Move = Vector2.zero;
            view.transform.localRotation = Quaternion.identity;
            yield return null;
        }
        File.WriteAllText("Capture/result.txt", results);
    }

    private IEnumerator CheckRoster(AssetBundle bundle)
    {
        var missing = new System.Collections.Generic.List<string>();
        int count = 0;
        var assets = bundle.GetAllAssetNames();
        HEVSuit.IsDesktop = false;
        foreach (var row in File.ReadAllLines("possession-roster.tsv"))
        {
            var columns = row.Split('\t');
            string label = columns[0];
            var candidates = columns[2].Split('|').Select(asset => Path.GetFileNameWithoutExtension(asset)).ToArray();
            var paths = assets.Where(asset => candidates.Contains(Path.GetFileNameWithoutExtension(asset), StringComparer.OrdinalIgnoreCase))
                .OrderByDescending(asset => asset.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase));
            var prefab = paths.Select(path => bundle.LoadAsset<GameObject>(path)).FirstOrDefault(asset => asset);
            if (!prefab)
            {
                missing.Add(label + " (" + columns[2] + ")");
                continue;
            }

            var model = Instantiate(prefab);
            var actor = model.AddComponent<GNPC>();
            if (columns[1] == "AGrunt")
            {
                var alien = new NpcPossessionRig(model.transform, model.GetComponentInChildren<Animator>(true));
                Require(alien.Left != null && alien.Right != null, "Alien Grunt did not bind both arms.");
                var before = alien.Left.Position;
                alien.Left.Drive(new Vector3(-.18f, -.18f, .45f), Quaternion.identity, alien.Head.position, Quaternion.identity);
                Require(Vector3.Distance(alien.Left.Position, before) > .025f, "Alien Grunt claw did not follow the controller.");
                results += "PASS Alien Grunt left claw and right hand bind to the shipped rig.\n";
            }
            Require(NpcPossession.TryBegin(actor), "Could not enter " + label);
            Require(!player.headCollider.enabled && !player.bodyCollider.enabled && !player.playerRigidBody.detectCollisions,
                "Player collision remained enabled in " + label);
            yield return null;
            yield return null;
            Require(NpcPossession.Controls(actor), "Control ended early in " + label);
            var eye = view.transform.position;
            Require(float.IsFinite(eye.x) && float.IsFinite(eye.y) && float.IsFinite(eye.z), "Invalid eye pose for " + label);
            actor.Kill();
            Require(!NpcPossession.Active && !player.disableMovement, "Control was not released for " + label);
            Require(player.headCollider.enabled && player.bodyCollider.enabled && player.playerRigidBody.detectCollisions,
                "Player collision was not restored in " + label);
            Destroy(model);
            prefab = null;
            yield return null;
            if (++count % 12 == 0) yield return Resources.UnloadUnusedAssets();
        }

        results += $"PASS {count} shipped spawn-menu prefabs entered and exited simulated VR possession.\n";
        if (missing.Count > 0) results += "Unavailable in the installed bundle: " + string.Join(", ", missing) + "\n";
        Require(count + missing.Count == 88, "The fixture did not traverse the complete built-in NPC roster.");
    }

    private IEnumerator CheckGroundControls()
    {
        var npc = new GameObject("NavMesh test NPC").AddComponent<GNPC>();
        var agent = npc.gameObject.AddComponent<NavMeshAgent>();
        agent.speed = 2f;
        Require(NavMesh.SamplePosition(new Vector3(-4f, -.05f, .5f), out var surface, 1f, NavMesh.AllAreas),
            "No NavMesh was baked over the test floor.");
        var start = surface.position;
        Require(agent.Warp(start), "Could not place the test NPC on the baked NavMesh.");
        npc.TestControls = true;
        HEVSuit.IsDesktop = false;
        Require(NpcPossession.TryBegin(npc), "Could not possess the NavMesh test NPC.");
        yield return null;
        yield return null;
        Require(Vector3.Distance(view.transform.position, npc.EyePosition()) < .025f, "The camera was offset by the player's head collider.");
        Vector3 trackedStart = view.transform.localPosition;
        Quaternion trackedRotation = view.transform.localRotation;
        view.transform.localPosition = trackedStart + new Vector3(.65f, -.31f, .45f);
        view.transform.localRotation = Quaternion.Euler(18f, 71f, -9f);
        yield return null;
        yield return null;
        Require(Vector3.Distance(view.transform.position, npc.EyePosition()) < .001f,
            "Physical walking and crouching separated the camera from the possessed head.");
        Require(Quaternion.Angle(view.transform.localRotation, Quaternion.Euler(18f, 71f, -9f)) < .01f &&
            (npc.transform.position - start).sqrMagnitude < .0001f,
            "Head tracking changed rotation or moved the NPC when the player walked in room scale.");

        // Simulate a late XR tracking sample without requiring a connected headset.
        view.transform.localPosition += new Vector3(-.3f, .22f, .16f);
        Vector3 handOffset = right.position - view.transform.position;
        NpcPossession.Active.SendMessage("FollowTrackedView");
        Require(Vector3.Distance(view.transform.position, npc.EyePosition()) < .001f &&
            Vector3.Distance(right.position - view.transform.position, handOffset) < .001f,
            "A late tracking update detached the view or moved the hand relative to the headset.");

        view.transform.SetLocalPositionAndRotation(trackedStart, trackedRotation);
        yield return null;
        const string roomScaleResult = "PASS room-scale walking and late headset tracking keep the VR camera attached to the NPC head.";
        Debug.Log(roomScaleResult);
        results += roomScaleResult + "\n";
        ControllerInputPoller.Move = Vector2.up;
        for (int i = 0; i < 14; i++) yield return null;
        float walk = Vector3.Distance(start, npc.transform.position);
        Require(!agent.isStopped && Mathf.Abs(agent.speed - 2f) < .01f && agent.velocity.magnitude > 1.7f,
            $"Walking moved the NPC without reporting native gait velocity: speed {agent.speed:F2}, velocity {agent.velocity.magnitude:F2}.");
        var last = npc.transform.position;
        GPhys.Plugin.RightStick = true;
        for (int i = 0; i < 14; i++) yield return null;
        Require(agent.speed > 3f && agent.velocity.magnitude > 2.8f,
            $"Sprint did not reach the NavMeshAgent: speed {agent.speed:F2}, velocity {agent.velocity.magnitude:F2}.");
        Require(walk > .15f && Vector3.Distance(last, npc.transform.position) > walk * 1.25f, "Walk or held-stick sprint did not move the NavMesh agent.");
        Require(agent.isOnNavMesh && Mathf.Abs(npc.transform.position.y - start.y) < .07f,
            $"The NPC drifted off the NavMesh floor from {start.y:F2} to {npc.transform.position.y:F2}.");
        GPhys.Plugin.LeftStick = true;
        ControllerInputPoller.RightPrimary = true;
        ControllerInputPoller.Trigger = ControllerInputPoller.LeftTrigger = 1f;
        for (int i = 0; i < 3; i++) yield return null;
        Require(npc.Jumps == 1 && npc.Reloads == 1 && npc.PrimaryAttacks == 1 && npc.SecondaryAttacks == 1,
            "The VR action buttons did not reach the NPC exactly once.");
        GPhys.Plugin.LeftStick = GPhys.Plugin.RightStick = ControllerInputPoller.RightPrimary = false;
        ControllerInputPoller.Trigger = ControllerInputPoller.LeftTrigger = 0f;
        ControllerInputPoller.Move = Vector2.zero;
        for (int i = 0; i < 14; i++) yield return null;
        Require(agent.velocity.sqrMagnitude < .01f, "Releasing the stick left a stale agent velocity.");
        NpcPossession.Active.Release();
        Require(Mathf.Abs(agent.speed - 2f) < .01f, "Releasing possession left the sprint speed on the AI agent.");
        Destroy(npc.gameObject);
        results += "PASS NavMesh walk, sprint and floor height, tracked eye offset, and VR action bindings.\n";
    }

    private IEnumerator CheckProxyGroundControls()
    {
        var npc = new GameObject("Rigidbody NPC").AddComponent<GNPC>();
        var body = npc.gameObject.AddComponent<Rigidbody>();
        body.useGravity = false;
        var proxy = new GameObject("Separate navigation proxy").AddComponent<NavMeshAgent>();
        npc.TestProxy = proxy;
        Require(NavMesh.SamplePosition(new Vector3(-4f, -.05f, .5f), out var surface, 1f, NavMesh.AllAreas),
            "Could not find the proxy test floor.");
        body.position = surface.position;
        Require(proxy.Warp(surface.position), "Could not place the navigation proxy.");
        HEVSuit.IsDesktop = false;
        Require(NpcPossession.TryBegin(npc), "Could not possess an NPC with a separate navigation proxy.");
        ControllerInputPoller.Move = Vector2.up;
        for (int i = 0; i < 20; i++) yield return null;
        Require(proxy.velocity.magnitude > .5f && body.linearVelocity.magnitude > .5f &&
            Vector3.Distance(body.position, surface.position) > .25f && Mathf.Abs(body.position.y - surface.position.y) < .07f,
            $"Proxy gait did not reach the rigidbody. Agent velocity {proxy.velocity}, body velocity {body.linearVelocity}, body position {body.position}.");
        ControllerInputPoller.Move = Vector2.zero;
        NpcPossession.Active.Release();
        Destroy(proxy.gameObject);
        Destroy(npc.gameObject);
        results += "PASS a separate NavMeshAgent drives a grounded rigidbody without moving it off the floor.\n";
    }

    private void ConfigureStage()
    {
        player = new GameObject("Fixture player").AddComponent<GTPlayer>();
        GTPlayer.Instance = player;
        player.transform.position = new Vector3(0, .04f, -14f);
        player.playerRigidBody = player.gameObject.AddComponent<Rigidbody>();
        player.playerRigidBody.isKinematic = true;
        player.bodyCollider = player.gameObject.AddComponent<CapsuleCollider>();
        player.turnParent = new GameObject("Tracked origin").transform;
        player.turnParent.SetParent(player.transform, false);
        view = new GameObject("Tracked camera").AddComponent<Camera>();
        view.gameObject.AddComponent<AudioListener>();
        player.mainCamera = view;
        view.tag = "MainCamera";
        view.transform.SetParent(player.turnParent, false);
        view.transform.localPosition = Vector3.up * 1.65f;
        var colliderHead = new GameObject("Head collider").transform;
        colliderHead.SetParent(player.turnParent, false);
        colliderHead.localPosition = Vector3.up * 1.42f;
        player.headCollider = colliderHead.gameObject.AddComponent<SphereCollider>();
        ((SphereCollider)player.headCollider).radius = .10f;
        left = new GameObject("Simulated left controller").transform;
        right = new GameObject("Simulated right controller").transform;
        left.SetParent(player.turnParent, false);
        right.SetParent(player.turnParent, false);
        player.BindHands(left, right);
        HEVSuit.Instance = player.gameObject.AddComponent<HEVSuit>();
        HEVSuit.Instance.currentHoldable = player.gameObject.AddComponent<GPhysHoldable>();
        GTHealth.Instance = player.gameObject.AddComponent<GTHealth>();
        VRGUI.Instance = player.gameObject.AddComponent<VRGUI>();
        GlobalEffects.ScreenEffects.Instance = player.gameObject.AddComponent<GlobalEffects.ScreenEffects>();
        GlobalEffects.ScreenEffects.Instance.Skin = new GameObject("Fixture skin");

        view.fieldOfView = 63f;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = new Color(.31f, .43f, .51f);
        RenderSettings.ambientLight = new Color(.67f, .69f, .74f);
        var sun = new GameObject("Key light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.25f;
        sun.transform.rotation = Quaternion.Euler(42f, 152f, 0f);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Capture floor";
        floor.transform.SetPositionAndRotation(new Vector3(0,-.3f,4), Quaternion.identity);
        floor.transform.localScale = new Vector3(55f,.5f,55f);
        var build = new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = Vector3.one, transform = floor.transform.localToWorldMatrix };
        var nav = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new System.Collections.Generic.List<NavMeshBuildSource> { build },
            new Bounds(floor.transform.position, new Vector3(56f, 5f, 56f)), Vector3.zero, Quaternion.identity);
        NavMesh.AddNavMeshData(nav);
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        floor.GetComponent<Renderer>().material = new Material(shader) { color = new Color(.31f,.36f,.37f) };
        for (int i = -5; i <= 5; i++)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "Capture marker " + i;
            marker.transform.position = new Vector3(i * 2.7f, .6f, 8f);
            marker.transform.localScale = new Vector3(.65f, 1.2f, .65f);
            marker.GetComponent<Renderer>().material = new Material(shader) { color = new Color(.83f,.55f,.16f) };
        }
        output = new RenderTexture(854, 480, 24);
        inset = new RenderTexture(280, 168, 24);
        observer = new GameObject("Fixture side camera").AddComponent<Camera>();
        observer.enabled = false;
        frame = new Texture2D(output.width, output.height, TextureFormat.RGB24, false);
    }

    private void Capture(GNPC insetActor = null)
    {
        view.targetTexture = output;
        view.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = output;
        frame.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0, false);
        if (insetActor)
        {
            observer.CopyFrom(view);
            var root = insetActor.transform;
            var target = root.position + Vector3.up * .85f;
            observer.transform.position = target + root.right * 1.9f + root.forward * 1.2f + Vector3.up * .24f;
            observer.transform.LookAt(target);
            observer.targetTexture = inset;
            observer.Render();
            RenderTexture.active = inset;
            frame.ReadPixels(new Rect(0, 0, inset.width, inset.height), output.width - inset.width - 12, output.height - inset.height - 12, false);
        }
        RenderTexture.active = previous;
        view.targetTexture = null;
        File.WriteAllBytes($"Capture/{frameNumber++:D5}.jpg", frame.EncodeToJPG(88));
    }

    private void Caption(int start, int end, string label)
    {
        string Timecode(int value) => TimeSpan.FromSeconds(value / 30d).ToString(@"hh\:mm\:ss\,fff");
        File.AppendAllText("Capture/captions.srt", $"{++subtitleIndex}\n{Timecode(start)} --> {Timecode(end)}\n{label}\n\n");
    }

    private static void Set(NpcPossession control, string field, object value) =>
        typeof(NpcPossession).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(control, value);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
#endif
}
