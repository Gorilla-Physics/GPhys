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
using System.IO;
using GPhys.Abstracts;
using GPhys.Types.Objects;
using GPhys.Types.Studio;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private const byte StudioPoseV1 = 1, CrabPoseV1 = 2, BarnaclePoseV1 = 3, StudioPoseV2 = 4, CrabPoseV2 = 5, BarnaclePoseV2 = 6;
        private const int MaxOverlays = 16;
        private const float PoseTimeout = .35f;

        private static byte UnitByte(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255);

        private static byte[] CaptureNpcPose(GNPC npc)
        {
            if (npc.IsDead || npc is not (GActor or Headcrab or Barnacle)) return null;
            using var stream = new MemoryStream(256);
            using var w = new BinaryWriter(stream);
            if (npc is GActor actor)
            {
                var body = actor.Body;
                if (!body || !body.Animator || body.Animator.Sequence < 0) return null;
                var anim = body.Animator;
                w.Write(StudioPoseV2);
                w.Write(actor.NetworkAppearance);
                w.Write((ushort)anim.Sequence);
                w.Write((ushort)Mathf.RoundToInt(Mathf.Clamp01(anim.Cycle) * 65535));
                w.Write(anim.Paused ? 0f : anim.PlaybackRate * anim.StrideRate);
                w.Write((ushort)anim.PoseParameters.Length);
                foreach (float control in anim.PoseParameters) w.Write(UnitByte(control));
                int count = Mathf.Min(MaxOverlays, anim.Layers.Count);
                w.Write((byte)count);
                for (int i = 0; i < count; i++)
                {
                    var layer = anim.Layers[i];
                    w.Write((ushort)layer.sequence);
                    w.Write(UnitByte(layer.cycle));
                    w.Write(UnitByte(layer.Weight));
                }
                w.Write((byte)anim.transitions.Count);
                foreach (var t in anim.transitions)
                {
                    w.Write((ushort)t.sequence);
                    w.Write(UnitByte(t.cycle));
                    w.Write(t.rate);
                    w.Write(anim.AnimationTime - t.start);
                    w.Write(t.fade);
                }
                var legs = anim.LegBones;
                w.Write((byte)legs.Length);
                foreach (var bone in legs)
                {
                    var q = bone.localRotation;
                    w.Write((short)(q.x * 32767)); w.Write((short)(q.y * 32767));
                    w.Write((short)(q.z * 32767)); w.Write((short)(q.w * 32767));
                }
                var skins = body.Rig.Renderers;
                w.Write((ushort)skins.Length);
                foreach (var skin in skins) w.Write(skin && skin.enabled && skin.gameObject.activeInHierarchy);

                var lip = body.Lip;
                w.Write((ushort)lip.Mixed.Length);
                foreach (float value in lip.Mixed) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(value * 512), -32768, 32767));
                Vector3? gaze = lip.gazeTarget ? lip.gazeTarget.position : lip.GazePoint;
                w.Write(gaze.HasValue);
                if (gaze.HasValue) WritePoseVector(w, gaze.Value - actor.transform.position);

                int shapes = 0;
                foreach (var skin in skins)
                    if (skin && skin.sharedMesh) shapes += skin.sharedMesh.blendShapeCount;
                if (shapes + stream.Length > 3000) shapes = 0;
                w.Write((ushort)shapes);
                if (shapes > 0)
                    foreach (var skin in skins)
                        if (skin && skin.sharedMesh)
                            for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
                                w.Write(UnitByte(skin.GetBlendShapeWeight(i) * .01f));
            }
            else
            {
                if (npc is Headcrab crab)
                {
                    w.Write(CrabPoseV2);
                    w.Write(crab.NetworkBurrowed);
                }
                else if (npc is Barnacle barnacle)
                {
                    w.Write(BarnaclePoseV2);
                    WritePoseVector(w, barnacle.m_vecTip + barnacle.m_vecTipDrawOffset - npc.transform.position);
                    w.Write(barnacle.m_flAltitude);
                }
                var animator = npc.GetComponentInChildren<Animator>();
                if (!animator || !animator.runtimeAnimatorController || !animator.isActiveAndEnabled) return null;
                var state = animator.GetCurrentAnimatorStateInfo(0);
                w.Write(state.fullPathHash);
                w.Write(state.loop ? Mathf.Repeat(state.normalizedTime, 1) : Mathf.Clamp01(state.normalizedTime));
                w.Write(animator.speed);
            }
            return stream.ToArray();
        }

        private static void WritePoseVector(BinaryWriter w, Vector3 v)
        {
            w.Write(v.x); w.Write(v.y); w.Write(v.z);
        }

        private static Vector3 ReadPoseVector(BinaryReader r) =>
            new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        private static void ReceiveNpcPose(GNPC npc, byte[] bytes)
        {
            if (npc.IsDead || !npc.IsNetworkReplica || bytes.Length == 0) return;
            using var stream = new MemoryStream(bytes, false);
            using var r = new BinaryReader(stream);
            byte type = r.ReadByte();
            if ((type == StudioPoseV1 || type == StudioPoseV2) && npc is GActor actor)
            {
                ReceiveStudioPose(actor, r, type == StudioPoseV2);
                return;
            }
            if (npc is Headcrab crab && ((type == CrabPoseV1 && bytes.Length == 11) ||
                (type == CrabPoseV2 && bytes.Length == 14)))
                crab.NetworkBurrowed = r.ReadBoolean();
            else if (npc is Barnacle barnacle && ((type == BarnaclePoseV1 && bytes.Length == 26) ||
                (type == BarnaclePoseV2 && bytes.Length == 29)))
            {
                var tip = ReadPoseVector(r);
                float altitude = r.ReadSingle();
                if (!(tip.sqrMagnitude <= 10000 && altitude >= 0 && altitude <= 10000)) return;
                barnacle.ReplicaTip = npc.transform.position + tip;
                barnacle.ReplicaAltitude = altitude;
                barnacle.ReplicaUntil = Time.unscaledTime + PoseTimeout;
            }
            else return;

            var animator = npc.GetComponentInChildren<Animator>();
            int hash = r.ReadInt32();
            float cycle = type == CrabPoseV2 || type == BarnaclePoseV2 ? r.ReadSingle() : r.ReadByte() / 255f;
            if (!(cycle >= 0 && cycle <= 1)) return;
            float speed = r.ReadSingle();
            if (!animator || !animator.isActiveAndEnabled || !animator.HasState(0, hash) || !(speed >= 0 && speed <= 10)) return;
            animator.speed = speed;
            var current = animator.GetCurrentAnimatorStateInfo(0);
            if (current.fullPathHash != hash || animator.IsInTransition(0) || Mathf.Abs((current.loop ? Mathf.Repeat(current.normalizedTime, 1) :
                Mathf.Clamp01(current.normalizedTime)) - cycle) > .0001f)
                animator.Play(hash, 0, cycle);
        }

        private static Quaternion ReadLegRotation(BinaryReader r) =>
            new Quaternion(r.ReadInt16()/32767f, r.ReadInt16()/32767f, r.ReadInt16()/32767f, r.ReadInt16()/32767f);

        private static void ReceiveStudioPose(GActor actor, BinaryReader r, bool hasTransitions)
        {
            var stream = r.BaseStream;
            if (stream.Length < 17) return;
            int tokenLength = r.ReadByte();
            if (tokenLength > 80 || stream.Length < 17 + tokenLength) return;
            string appearance = System.Text.Encoding.UTF8.GetString(r.ReadBytes(tokenLength));
            if (appearance.Length != 0 && !ValidVoiceToken(appearance)) return;
            int sequence = r.ReadUInt16();
            float cycle = hasTransitions ? r.ReadUInt16() / 65535f : r.ReadByte() / 255f;
            float rate = r.ReadSingle();
            int parameters = r.ReadUInt16();
            long controls = stream.Position;
            stream.Position += parameters;
            if (!(rate >= 0 && rate <= 16) || stream.Length - stream.Position < 6) return;
            int layers = r.ReadByte();
            long layerStart = stream.Position;
            stream.Position += layers * 4;
            if (layers > MaxOverlays || stream.Length - stream.Position < 5) return;
            int fades = hasTransitions ? r.ReadByte() : 0;
            long fadeStart = stream.Position;
            if (fades > 4 || stream.Length - fadeStart < 15 * fades + 5) return;
            stream.Position += 15 * fades;
            int legs = hasTransitions ? r.ReadByte() : 0;
            long legStart = stream.Position;
            if (legs > 24 || stream.Length - legStart < legs * 8 + 5) return;
            for (int i = 0; i < legs; i++)
            {
                var q = ReadLegRotation(r);
                if (Mathf.Abs(Quaternion.Dot(q, q) - 1f) > .01f) return;
            }
            int renderers = r.ReadUInt16();
            stream.Position += renderers;
            if (stream.Length - stream.Position < 3) return;
            int flexes = r.ReadUInt16();
            stream.Position += flexes * 2;
            if (stream.Position >= stream.Length) return;
            bool looking = r.ReadBoolean();
            if (stream.Length - stream.Position < (looking ? 14 : 2)) return;
            Vector3? gaze = looking ? ReadPoseVector(r) : null;
            int shapes = r.ReadUInt16();
            long shapeStart = stream.Position;
            if (stream.Length - shapeStart != shapes) return;
            if (gaze.HasValue && !(gaze.Value.sqrMagnitude <= 1000000)) return;

            actor.ReceiveAppearance(appearance);
            var body = actor.Body;
            if (!body || !body.Animator) return;
            var anim = body.Animator;
            var skins = body.Rig.Renderers;
            var lip = body.Lip;
            if (hasTransitions && legs != anim.LegBones.Length) return;
            if (sequence >= anim.Library.Sequences.Length || parameters != anim.PoseParameters.Length ||
                renderers != skins.Length || flexes != lip.Mixed.Length) return;
            stream.Position = layerStart;
            for (int i = 0; i < layers; i++)
            {
                if (r.ReadUInt16() >= anim.Library.Sequences.Length) return;
                stream.Position += 2;
            }

            if (hasTransitions) r.ReadByte();
            for (int i = 0; i < fades; i++)
            {
                if (r.ReadUInt16() >= anim.Library.Sequences.Length) return;
                r.ReadByte();
                float speed = r.ReadSingle(), age = r.ReadSingle(), duration = r.ReadSingle();
                if (!(speed >= 0 && speed <= 16 && age >= 0 && age <= duration && duration > 0 && duration <= 60)) return;
            }

            stream.Position = controls;
            for (int i = 0; i < anim.PoseParameters.Length; i++) anim.PoseParameters[i] = r.ReadByte() / 255f;
            anim.SetSequence(sequence);
            anim.Cycle = cycle;
            anim.ReplicaRate = rate;
            r.ReadByte();
            var overlays = anim.ReplicaLayers;
            while (overlays.Count < layers) overlays.Add(new StudioAnimator.Layer());
            if (overlays.Count > layers) overlays.RemoveRange(layers, overlays.Count - layers);
            foreach (var layer in overlays)
            {
                layer.sequence = r.ReadUInt16();
                layer.cycle = r.ReadByte() / 255f;
                layer.Weight = r.ReadByte() / 255f;
            }
            if (hasTransitions)
            {
                anim.transitions.Clear();
                stream.Position = fadeStart;
                for (int i = 0; i < fades; i++)
                    anim.transitions.Add(new StudioAnimator.Transition
                    {
                        sequence = r.ReadUInt16(), cycle = r.ReadByte() / 255f, rate = r.ReadSingle(),
                        start = anim.AnimationTime - r.ReadSingle(), fade = r.ReadSingle()
                    });
                stream.Position = legStart;
                if (anim.ReplicaLegs == null || anim.ReplicaLegs.Length != legs)
                    anim.ReplicaLegs = new Quaternion[legs];
                for (int i = 0; i < legs; i++)
                    anim.ReplicaLegs[i] = ReadLegRotation(r).normalized;
            }
            else anim.ReplicaLegs = null;
            r.ReadUInt16();
            foreach (var skin in skins)
            {
                bool visible = r.ReadBoolean();
                if (skin && skin.enabled != visible) skin.enabled = visible;
            }
            r.ReadUInt16();
            if (lip.ReplicaMix == null || lip.ReplicaMix.Length != lip.Mixed.Length)
                lip.ReplicaMix = new float[lip.Mixed.Length];
            for (int i = 0; i < lip.ReplicaMix.Length; i++) lip.ReplicaMix[i] = r.ReadInt16() / 512f;
            lip.ReplicaGaze = actor.transform.position + gaze;
            if (lip.ReplicaShapes == null || lip.ReplicaShapes.Length != shapes)
                lip.ReplicaShapes = new byte[shapes];
            stream.Position = shapeStart;
            r.Read(lip.ReplicaShapes, 0, shapes);
            anim.ReplicaUntil = lip.ReplicaUntil = Time.unscaledTime + PoseTimeout;
        }
    }
}
