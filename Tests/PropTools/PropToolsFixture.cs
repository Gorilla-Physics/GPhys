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
using GPhys.Types;
using GPhys.Types.Objects;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class PropToolsFixture
{
    public static void Begin()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(nameof(PropToolsFixture), true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(nameof(PropToolsFixture), false))
                EditorApplication.delayCall += Run;
        };
    }

    private static void Run()
    {
        try
        {
            SessionState.SetBool(nameof(PropToolsFixture), false);
            Physics.simulationMode = SimulationMode.Script;
            PropRidingFixture.Run();
            TestToolGunInputAndScreen();
            TestPropJoints();
            TestGrappling();
            File.WriteAllText("prop-tools-result.txt", "PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            File.WriteAllText("prop-tools-result.txt", error.ToString());
            EditorApplication.Exit(1);
        }
    }

    private static Rigidbody Prop(Vector3 position)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.transform.position = position;
        return obj.AddComponent<Rigidbody>();
    }

    private static void TestPropJoints()
    {
        var first = Prop(Vector3.up * 4f);
        var second = Prop(first.position + Vector3.right * 2f);
        var third = Prop(second.position + Vector3.right * 2f);
        var anchor = Vector3.right * .5f;
        PropJoint.Connect(first, second, anchor, second.position, false, null);
        var weld = second.GetComponent<FixedJoint>();
        Require(weld && weld.connectedBody == first && weld.connectedAnchor == anchor, "Weld must join the selected props");
        third.isKinematic = true;
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/BundledAssets/GPhys/Icons/Cable/RopeMat.mat");
        PropJoint.Connect(second, third, anchor, third.position, true, material);
        var spring = second.GetComponent<SpringJoint>();
        var cable = second.GetComponentInChildren<Rope>();
        Require(spring && spring.connectedBody == third && spring.anchor == anchor && cable && material &&
            cable.StartPoint == third.transform && cable.EndPoint == second.transform && cable.EndLocalOffset == anchor &&
            Mathf.Approximately(cable.RopeLength, spring.maxDistance), "Rope must follow both anchors with the selected slack");
        Debug.Log("PASS weld and rope anchors on ordinary props");
    }

    private static void TestGrappling()
    {
        var player = Prop(new Vector3(0, 4, -22));
        var movable = Prop(new Vector3(0, 4, -16));
        player.mass = 80f;
        movable.mass = 4f;
        player.useGravity = movable.useGravity = false;
        var tether = new Grapple();
        Require(tether.Attach(movable.GetComponent<Collider>(), movable.transform.position, player.transform.position, movable),
            "The grapple must attach to a movable anchor");
        for (int i = 0; i < 40; i++)
        {
            Require(tether.Step(player, player.position, 2.5f, 1f / 60f), "The moving anchor must stay attached");
            Physics.Simulate(1f / 60f);
        }
        Require(movable.position.z < -17f && player.position.z > -22f &&
            (tether.AnchorPoint - movable.transform.position).sqrMagnitude < .01f,
            "A light prop must move toward the player, and the anchor must follow it");
        tether.Release();
        Require(!tether.Step(player, player.position, 0, 1f / 60f), "Releasing must stop the tether");
        Debug.Log("PASS grappling, reeling, moving anchors and reciprocal light-prop motion");
    }

    private static void TestToolGunInputAndScreen()
    {
        var input = new ToolGunControls();
        Require(input.Read(true, false, false, 0f, 0f) == default, "Selecting a Tool Gun must be safe");
        Require(input.Read(true, true, false, 0f, .9f) == (1, 0, false), "Cycle must suppress simultaneous fire");
        Require(input.Read(true, true, false, 0f, .67f) == default, "Holding a mode button must not repeat");
        input.Read(true, false, false, .08f, .1f);
        Require(input.Read(true, false, true, 0f, 0f).Mode == -1 && ToolGunControls.Wrap(-1, 12) == 11,
            "Previous mode must wrap in one tap");
        Require(input.Read(true, false, false, -.8f, .9f) == (0, -1, true), "Stick and trigger must work at full travel");
        Require(input.Read(true, false, false, -.52f, .63f) == default, "Stick and trigger need release hysteresis");
        input.Read(false, false, false, 0f, .9f);
        Require(input.Read(true, false, false, 0f, .9f) == default &&
            !input.Read(true, false, false, 0f, .9f).Fire, "Closing the menu must not fire a trigger held in it");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/ToolGun_P.prefab");
        var tool = Object.Instantiate(prefab);
        var status = tool.GetComponentInChildren<TextMeshProUGUI>();
        Require(status && status.font, "The authored Tool Gun screen and font must be available");
        var mode = ToolGunControls.CreateModeLabel(status);
        mode.text = "NPC Possession";
        status.text = "Aim and fire to take control";
        mode.ForceMeshUpdate();
        status.ForceMeshUpdate();
        Require(mode.text != status.text && mode.textInfo.characterCount == mode.text.Length &&
            !mode.isTextOverflowing && Vector3.Dot(mode.transform.position - status.transform.position, mode.transform.up) > 0f,
            "The current mode must fit above the status on the real Tool Gun screen");
        Object.DestroyImmediate(tool);
        Debug.Log("PASS Tool Gun mode and trigger edges, menu focus, and prefab screen layout");
    }

    private static void Require(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }
}
#endif
