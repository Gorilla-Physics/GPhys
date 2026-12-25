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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class HLVRWeaponsLiveFixture
{
    const string TuneKey = "HLVRWeaponsLiveFixture.Tune";

    internal static readonly (string name, Func<Transform, HLVRWeaponBase> make)[] TunerGuns =
    {
        ("Pistol", h => Equip<Pistol>("Pistol_P", h)), ("SMG", h => Equip<SMG>("SMG_P", h)), ("AR2", h => Equip<AR2>("AR2_P", h)),
        ("Shotgun", h => Equip<Shotgun>("Shotgun_P", h)), ("Revolver", h => Equip<Revolver>("Revolver_P", h)),
        ("Crossbow", h => Equip<Crossbow>("Crossbow_P", h)), ("RocketLauncher", h => Equip<RocketLauncher>("RocketLauncher_P", h)),
    };

    public static void Tune()
    {
        SessionState.SetBool(TuneKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void ListenTune()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(TuneKey, false)) return;
            SessionState.SetBool(TuneKey, false);
            try { HoldTuner.Start(); }
            catch (Exception e) { Debug.LogException(e); }
        };
    }

    internal static class HoldTuner
    {
        internal enum Hand { Off, Support, Slide, Ammo }

        internal static Transform rightHand, leftBone, upper, fore;
        internal static HLVRWeaponBase gun;
        internal static int gunIndex;
        internal static Hand hand = Hand.Support;
        internal static float slide = .5f;
        internal static HLVRAmmoItem item;
        internal static Camera view;
        internal static float yaw = 200f, pitch = 15f, distance = .55f;
        internal static string file;
        static Hand lastHand = Hand.Off;
        static readonly Dictionary<Transform, (Vector3, Quaternion)> armRest = new Dictionary<Transform, (Vector3, Quaternion)>();

        internal static void Start()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-holdTuning") + 1;
            file = at > 0 && at < args.Length ? args[at] : Path.GetFullPath("HoldTuning.txt");
            untunedSeat = false;
            BuildWorld();
            camera.enabled = false;
            var rigAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GorillaTag/Prefabs/Gorilla Player Networked.prefab");
            var rig = Object.Instantiate(rigAsset, new Vector3(4f, 0f, 0f), Quaternion.identity);
            foreach (var b in rig.GetComponentsInChildren<Behaviour>(true)) if (b && !(b is Camera)) b.enabled = false;
            foreach (var c in rig.GetComponentsInChildren<Collider>(true)) if (c) c.enabled = false;
            foreach (var rb in rig.GetComponentsInChildren<Rigidbody>(true)) if (rb) rb.isKinematic = true;
            foreach (var cam in rig.GetComponentsInChildren<Camera>(true)) if (cam) cam.enabled = false;
            rig.AddComponent<FingerDriver>();
            rig.AddComponent<LateAction>();
            LateAction.Act = Pose;
            var all = rig.GetComponentsInChildren<Transform>(true);
            rightHand = all.First(t => t.name == "CenterHand" && t.parent && t.parent.name == "hand.R");
            leftBone = all.First(t => t.name == "CenterHand" && t.parent && t.parent.name == "hand.L").parent;
            fore = all.FirstOrDefault(t => t.name == "forearm.L" && t.parent && t.parent.name == "upper_arm.L");
            upper = fore ? fore.parent : null;
            foreach (var t in new[] { upper, fore, leftBone }) if (t) armRest[t] = (t.localPosition, t.localRotation);

            view = new GameObject("Tuner View").AddComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.42f, .5f, .58f);
            view.fieldOfView = 40f;
            view.nearClipPlane = .01f;
            view.depth = 10;

            Load();
            Spawn(0);
            HoldTunerWindow.Open();
            var scene = SceneView.lastActiveSceneView;
            if (scene) scene.LookAt(rightHand.position, Quaternion.Euler(15f, 200f, 0f), .4f);
        }

        internal static string Name => TunerGuns[gunIndex].name;

        internal static HLVRWeaponBase.HoldTuning Current
        {
            get
            {
                if (!HLVRWeaponBase.Tuning.TryGetValue(Name, out var t) && gun) HLVRWeaponBase.Tuning[Name] = t = gun.DefaultTuning;
                return t;
            }
        }

        internal static void Spawn(int index)
        {
            DropItem();
            if (gun)
            {
                if (lastHand == Hand.Slide) gun.OnRackLetGo();
                gun.GetComponent<GPhysHoldable>()?.OnDeselect();
                Object.Destroy(gun.gameObject);
            }
            lastHand = Hand.Off;
            gunIndex = index;
            gun = TunerGuns[index].make(rightHand);
            HLVRAmmo.FillAll();
            _ = Current;
        }

        internal static void ResetGun()
        {
            HLVRWeaponBase.Tuning.Remove(Name);
            _ = Current;
        }

        static void DropItem()
        {
            if (!item) return;
            item.Drop(Vector3.zero, Vector3.zero);
            Object.Destroy(item.gameObject);
            item = null;
        }

        static void Pose()
        {
            if (!gun) return;
            HLVRWeaponBase.ReseatAll();
            if (lastHand != hand)
            {
                if (lastHand == Hand.Slide) gun.OnRackLetGo();
                if (lastHand == Hand.Ammo) DropItem();
                if (hand == Hand.Slide && gun.HasRack && !gun.RackIsForegrip) gun.OnRackGrabbed();
                if (hand == Hand.Off) foreach (var kv in armRest) { kv.Key.localPosition = kv.Value.Item1; kv.Key.localRotation = kv.Value.Item2; }
                lastHand = hand;
            }
            switch (hand)
            {
                case Hand.Support:
                    PlaceHand(upper, fore, leftBone, gun.SupportHandPose(true, 1f));
                    HandPoser.Request(true, gun.SupportCurl);
                    break;
                case Hand.Slide:
                    if (gun.HasRack && !gun.RackIsForegrip)
                    {
                        gun.DriveRack(slide);
                        PlaceHand(upper, fore, leftBone, gun.RackHandPose(true, 1f));
                        HandPoser.Request(true, gun.RackCurl);
                    }
                    else
                    {
                        PlaceHand(upper, fore, leftBone, gun.SupportHandPose(true, 1f));
                        HandPoser.Request(true, gun.SupportCurl);
                    }
                    break;
                case Hand.Ammo:
                    if (!item)
                    {
                        HLVRAmmo.FillAll();
                        item = gun.TakeFromPocket();
                        if (item) item.Hold(leftBone, gun.ItemInHand(true, 1f));
                    }
                    if (item)
                    {
                        var local = gun.ItemInHand(true, 1f);
                        item.transform.localPosition = local.position;
                        item.transform.localRotation = local.rotation;
                    }
                    PlaceHand(upper, fore, leftBone, gun.InsertHandPose(true, 1f));
                    HandPoser.Request(true, gun.InsertCurl);
                    break;
            }
            if (view)
            {
                Vector3 target = rightHand.position + gun.AimForward * .12f;
                view.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
                view.transform.position = target - view.transform.forward * distance;
            }
        }

        static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        static string F3(Vector3 v) => $"{F(v.x)},{F(v.y)},{F(v.z)}";

        static Vector3 P3(string s)
        {
            var p = s.Split(',');
            return new Vector3(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture));
        }

        static string Rest(HandRest r) =>
            $"style={r.style} at={(r.at ?? "-")} offsetCm={F3(r.offset * 100f)} turnDeg={F3(r.turn)} curl={F(r.curl.thumb)},{F(r.curl.index)},{F(r.curl.middle)}";

        internal static void Save()
        {
            var sb = new StringBuilder("# GPhys hold tuning: gun = right hand nudge (cm forward,up,right; deg pitch up,yaw right,roll left); support / rack / insert = left hand\n");
            foreach (var (name, _) in TunerGuns)
            {
                if (!HLVRWeaponBase.Tuning.TryGetValue(name, out var t)) continue;
                sb.AppendLine($"{name} gun moveCm={F3(t.gunMove)} turnDeg={F3(t.gunTurn)}");
                sb.AppendLine($"{name} support {Rest(t.support)}");
                sb.AppendLine($"{name} rack {Rest(t.rack)}");
                sb.AppendLine($"{name} insert {Rest(t.insert)}");
            }
            File.WriteAllText(file, sb.ToString());
            Debug.Log("[hold tuner] saved " + file);
        }

        static void Load()
        {
            if (!File.Exists(file)) return;
            var defaults = new Dictionary<string, HLVRWeaponBase.HoldTuning>();
            foreach (var raw in File.ReadAllLines(file))
            {
                if (raw.StartsWith("#") || string.IsNullOrWhiteSpace(raw)) continue;
                var p = raw.Split(' ');
                var kv = p.Skip(2).Select(x => x.Split('=')).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
                if (!HLVRWeaponBase.Tuning.TryGetValue(p[0], out var t)) HLVRWeaponBase.Tuning[p[0]] = t = new HLVRWeaponBase.HoldTuning();
                if (p[1] == "gun") { t.gunMove = P3(kv["moveCm"]); t.gunTurn = P3(kv["turnDeg"]); continue; }
                var c = P3(kv["curl"]);
                var rest = new HandRest((GripStyle)Enum.Parse(typeof(GripStyle), kv["style"]), kv["at"] == "-" ? null : kv["at"], P3(kv["offsetCm"]) * .01f,
                    new FingerCurl(c.x, c.y, c.z), P3(kv["turnDeg"]));
                if (p[1] == "support") t.support = rest; else if (p[1] == "rack") t.rack = rest; else if (p[1] == "insert") t.insert = rest;
            }
            Debug.Log("[hold tuner] loaded " + file);
        }
    }
}

public sealed class HoldTunerWindow : EditorWindow
{
    Vector2 scroll;
    string status = "";

    internal static void Open()
    {
        var w = GetWindow<HoldTunerWindow>(false, "GPhys Hold Tuner", true);
        w.minSize = new Vector2(400, 640);
        w.Show();
    }

    void Update() { if (EditorApplication.isPlaying) Repaint(); }

    static float Row(string label, float value, float range, float step)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(label, GUILayout.Width(110));
        if (GUILayout.Button("-", GUILayout.Width(22))) value -= step;
        value = EditorGUILayout.Slider(value, -range, range);
        if (GUILayout.Button("+", GUILayout.Width(22))) value += step;
        EditorGUILayout.EndHorizontal();
        return Mathf.Clamp(value, -range, range);
    }

    static Vector3 Rows(string[] labels, Vector3 v, float range, float step)
    {
        v.x = Row(labels[0], v.x, range, step);
        v.y = Row(labels[1], v.y, range, step);
        v.z = Row(labels[2], v.z, range, step);
        return v;
    }

    static readonly string[] MoveLabels = { "Forward cm", "Up cm", "Right cm" };
    static readonly string[] TurnLabels = { "Pitch up deg", "Yaw right deg", "Roll left deg" };

    HandRest RestEditor(string title, HandRest rest, HLVRWeaponBase gun, string defaultAt)
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        rest.style = (GripStyle)EditorGUILayout.EnumPopup("Hand shape", rest.style);
        var names = new List<string> { "(default: " + defaultAt + ")" };
        names.AddRange(gun.GetComponentsInChildren<Transform>(true).Select(t => t.name)
            .Where(n => !n.StartsWith("ValveBiped") && n != gun.name).Distinct().OrderBy(n => n));
        int at = rest.at == null ? 0 : Mathf.Max(0, names.IndexOf(rest.at));
        at = EditorGUILayout.Popup("Attached to", at, names.ToArray());
        rest.at = at == 0 ? null : names[at];
        rest.offset = Rows(MoveLabels, rest.offset * 100f, 20f, .25f) * .01f;
        rest.turn = Rows(TurnLabels, rest.turn, 90f, 2f);
        EditorGUILayout.LabelField("Finger curl (0 open, 1 closed)");
        rest.curl.thumb = EditorGUILayout.Slider("  Thumb", rest.curl.thumb, 0f, 1f);
        rest.curl.index = EditorGUILayout.Slider("  Index", rest.curl.index, 0f, 1f);
        rest.curl.middle = EditorGUILayout.Slider("  Middle + rest", rest.curl.middle, 0f, 1f);
        return rest;
    }

    void OnGUI()
    {
        if (!EditorApplication.isPlaying || !HLVRWeaponsLiveFixture.HoldTuner.gun)
        {
            EditorGUILayout.HelpBox("Start the tuner with Tests/HLVRWeaponsLive/HoldTuner.ps1 (it enters play mode with the rig).", MessageType.Info);
            return;
        }
        var gun = HLVRWeaponsLiveFixture.HoldTuner.gun;
        scroll = EditorGUILayout.BeginScrollView(scroll);

        var names = HLVRWeaponsLiveFixture.TunerGuns.Select(g => g.name).ToArray();
        int pick = EditorGUILayout.Popup("Gun", HLVRWeaponsLiveFixture.HoldTuner.gunIndex, names);
        if (pick != HLVRWeaponsLiveFixture.HoldTuner.gunIndex) { HLVRWeaponsLiveFixture.HoldTuner.Spawn(pick); GUIUtility.ExitGUI(); }
        HLVRWeaponsLiveFixture.HoldTuner.hand = (HLVRWeaponsLiveFixture.HoldTuner.Hand)GUILayout.Toolbar((int)HLVRWeaponsLiveFixture.HoldTuner.hand,
            new[] { "Left off", "Rest", "Slide", "Ammo" });
        var mode = HLVRWeaponsLiveFixture.HoldTuner.hand;
        if (mode == HLVRWeaponsLiveFixture.HoldTuner.Hand.Slide)
        {
            if (gun.HasRack && !gun.RackIsForegrip)
                HLVRWeaponsLiveFixture.HoldTuner.slide = EditorGUILayout.Slider("Slide pulled", HLVRWeaponsLiveFixture.HoldTuner.slide, 0f, 1f);
            else EditorGUILayout.HelpBox(gun.RackIsForegrip ? "The pump is the rest point: tune it under Rest." : "This gun has no slide or handle.", MessageType.None);
        }

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("View (Game tab; the Scene tab works too)", EditorStyles.miniBoldLabel);
        HLVRWeaponsLiveFixture.HoldTuner.yaw = EditorGUILayout.Slider("  Orbit", HLVRWeaponsLiveFixture.HoldTuner.yaw, 0f, 360f);
        HLVRWeaponsLiveFixture.HoldTuner.pitch = EditorGUILayout.Slider("  Tilt", HLVRWeaponsLiveFixture.HoldTuner.pitch, -80f, 80f);
        HLVRWeaponsLiveFixture.HoldTuner.distance = EditorGUILayout.Slider("  Distance", HLVRWeaponsLiveFixture.HoldTuner.distance, .15f, 1.5f);

        var t = HLVRWeaponsLiveFixture.HoldTuner.Current;
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Gun in the right hand (turns about the grip)", EditorStyles.boldLabel);
        t.gunMove = Rows(MoveLabels, t.gunMove, 10f, .25f);
        t.gunTurn = Rows(TurnLabels, t.gunTurn, 60f, 1f);

        if (mode == HLVRWeaponsLiveFixture.HoldTuner.Hand.Support || mode == HLVRWeaponsLiveFixture.HoldTuner.Hand.Off ||
            mode == HLVRWeaponsLiveFixture.HoldTuner.Hand.Slide && !(gun.HasRack && !gun.RackIsForegrip))
            t.support = RestEditor("Left hand: rest point" + (gun.SupportOnlyAtRest ? " (the only place it attaches)" : ""), t.support, gun, "grip");
        if (mode == HLVRWeaponsLiveFixture.HoldTuner.Hand.Slide && gun.HasRack && !gun.RackIsForegrip)
            t.rack = RestEditor("Left hand: on the slide / handle", t.rack, gun, "slide grab point");
        if (mode == HLVRWeaponsLiveFixture.HoldTuner.Hand.Ammo)
            t.insert = RestEditor("Left hand: ammo going in", t.insert, gun, "ammo socket");

        EditorGUILayout.Space(10);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Reset this gun to the code")) { HLVRWeaponsLiveFixture.HoldTuner.ResetGun(); status = "reset " + HLVRWeaponsLiveFixture.HoldTuner.Name; }
        if (GUILayout.Button("Save")) { HLVRWeaponsLiveFixture.HoldTuner.Save(); status = "saved " + DateTime.Now.ToLongTimeString(); }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.HelpBox("Save writes " + HLVRWeaponsLiveFixture.HoldTuner.file + ". When you're happy, Save and tell Claude to bake it in.", MessageType.None);
        if (status.Length > 0) EditorGUILayout.LabelField(status);
        EditorGUILayout.EndScrollView();
    }
}
