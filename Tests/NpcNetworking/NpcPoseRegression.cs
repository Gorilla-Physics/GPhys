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
using GPhys.Abstracts;
using GPhys.Types.Objects;
using GPhys.Types.Studio;
using UnityEditor.Animations;
using UnityEngine;

namespace GPhys.Abstracts
{
    public class GNPC : MonoBehaviour { public bool IsDead, IsNetworkReplica; }
}

namespace GPhys.Types.Objects
{
    public class Headcrab : GNPC { public bool NetworkBurrowed; }
    public class Barnacle : GNPC
    {
        public Vector3 m_vecTip, m_vecTipDrawOffset, ReplicaTip;
        public float m_flAltitude, ReplicaAltitude, ReplicaUntil;
    }
    public class GActor : GNPC
    {
        public string NetworkAppearance = "app-1-2";
        public void ReceiveAppearance(string value) => NetworkAppearance = value;
        public StudioAnimator Body => GetComponent<StudioAnimator>();
    }
}

namespace GPhys.Types.Studio
{
    public class StudioAnimator : MonoBehaviour
    {
        public StudioAnimator Animator => this;
        public StudioAnimator Library => this;
        public StudioAnimator Rig => this;
        public StudioAnimator Lip => this;
        public struct Transition { public int sequence; public float cycle, rate, start, fade; }
        public Transform[] LegBones => new[] { transform };
        public Quaternion[] ReplicaLegs;
        public float AnimationTime = 2;
        public List<Transition> transitions = new();
        public class Layer { public int sequence; public float cycle, Weight; }
        public List<Layer> Layers = new(), ReplicaLayers = new();
        public int[] Sequences = new int[8];
        public int Sequence;
        public void SetSequence(int value) => Sequence = value;
        public bool Paused;
        public float Cycle, PlaybackRate = 1, StrideRate = 1, ReplicaUntil, ReplicaRate;
        public float[] PoseParameters = new float[3], Mixed = new float[54], ReplicaMix;
        public byte[] ReplicaShapes;
        public Transform gazeTarget;
        public Vector3? GazePoint, ReplicaGaze;
        public SkinnedMeshRenderer[] Renderers => GetComponents<SkinnedMeshRenderer>();
    }
}

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        static bool ValidVoiceToken(string value) => value.StartsWith("app-");
        static bool IsLegacySpawnId(string id) => id == "id";
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        static byte[] Snapshot(GNPC actor)
        {
            string payload = EncodeObservables(new Dictionary<string, object> {
                ["npcPose"] = CaptureNpcPose(actor), ["flag"] = true, ["name"] = "a;b"
            });
            Check(TryGetObjectUpdateMetadata(new[] { "gphysobject:id|sender|" + payload }, out var id, out _, out var data)
                && id == "id", "metadata");
            var values = DecodeObservables(data);
            Check((bool)values["flag"] && (string)values["name"] == "a;b", "existing observables");
            return (byte[])values["npcPose"];
        }

        public static void TestSnapshots()
        {
            var owner = new GameObject("owner", typeof(StudioAnimator), typeof(SkinnedMeshRenderer)).AddComponent<GActor>();
            var remote = UnityEngine.Object.Instantiate(owner);
            remote.NetworkAppearance = "";
            var anim = owner.Body;
            owner.transform.rotation = Quaternion.Euler(5, 30, 45);
            anim.Sequence = 3;
            anim.transitions.Add(new StudioAnimator.Transition { sequence = 1, cycle = .4f, rate = 1, start = 1.875f, fade = .25f });
            remote.Body.AnimationTime = 4;
            anim.Cycle = .7f;
            anim.Layers.Add(new StudioAnimator.Layer { sequence = 5, Weight = .6f, cycle = .3f });
            anim.PoseParameters[2] = .4f;
            anim.Mixed[53] = -.75f;
            anim.GazePoint = Vector3.up;
            anim.Renderers[0].enabled = false;
            var packet = Snapshot(owner);
            ReceiveNpcPose(remote, packet);
            Check(remote.Body.Sequence == 0, "owner overwritten");
            remote.IsNetworkReplica = true;
            for (int length = 0; length < packet.Length; length++) ReceiveNpcPose(remote, packet[..length]);
            Check(remote.NetworkAppearance == "" && remote.Body.Sequence == 0, "truncated pose");
            ReceiveNpcPose(remote, packet);
            var pose = remote.Body;
            Check(remote.NetworkAppearance == owner.NetworkAppearance && pose.Sequence == 3 &&
                Mathf.Abs(pose.Cycle - .7f) < .005f && Mathf.Abs(pose.PoseParameters[2] - .4f) < .005f, "base pose");
            Check(pose.ReplicaLayers.Count == 1 && pose.ReplicaLayers[0].sequence == 5 &&
                !pose.Renderers[0].enabled && pose.ReplicaMix[53] == -.75f && pose.ReplicaGaze == Vector3.up, "gesture and face");
            Check(Quaternion.Angle(pose.ReplicaLegs[0], owner.transform.rotation) < .1f, "solved leg pose");
            Check(pose.transitions.Count == 1 && pose.transitions[0].start == 3.875f &&
                pose.transitions[0].sequence == 1, "fade timing");
            anim.transitions.Clear();
            anim.Mixed[53] = 0;
            anim.Layers.Clear();
            anim.GazePoint = null;
            ReceiveNpcPose(remote, Snapshot(owner));
            Check(pose.transitions.Count == 0 && pose.ReplicaMix[53] == 0 && pose.ReplicaLayers.Count == 0 && pose.ReplicaGaze == null, "neutral reset");
            var controller = AnimatorController.CreateAnimatorControllerAtPath("Assets/test.controller");
            controller.layers[0].stateMachine.AddState("Idle");
            T Make<T>() where T : GNPC
            {
                var obj = new GameObject("model", typeof(Animator));
                var animator = obj.GetComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.Update(0);
                return obj.AddComponent<T>();
            }
            var barnacle = Make<Barnacle>();
            barnacle.m_vecTip = Vector3.down * 4;
            barnacle.m_vecTipDrawOffset = Vector3.right;
            barnacle.m_flAltitude = 180;
            var copy = Make<Barnacle>();
            copy.IsNetworkReplica = true;
            ReceiveNpcPose(copy, Snapshot(barnacle));
            Check(copy.ReplicaTip == Vector3.down * 4 + Vector3.right && copy.ReplicaAltitude == 180, "tongue");
            var crab = Make<Headcrab>();
            crab.NetworkBurrowed = true;
            crab.GetComponent<Animator>().speed = .5f;
            var other = Make<Headcrab>();
            other.IsNetworkReplica = true;
            ReceiveNpcPose(other, Snapshot(crab));
            Check(other.NetworkBurrowed && other.GetComponent<Animator>().speed == .5f, "burrow and playback rate");
            Debug.Log("NPC_SNAPSHOTS_PASS");
        }
    }
}
