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
using System.IO;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private static readonly Dictionary<string, NpcBodyPose> npcBodies = new();
        private static readonly List<string> expiredBodies = new();

        internal static void TrackNpcBody(GNPC npc, GameObject root)
        {
            if (!npc.TryGetComponent<NetworkedObject>(out var state) ||
                !SpawnedObjectAndIDs.TryGetValue(npc.gameObject, out var id) || !IsLegacySpawnId(id)) return;
            if (!state.isMine && string.IsNullOrEmpty(state.OwnerId)) return;
            var pose = root.AddComponent<NpcBodyPose>();
            pose.Init(state.isMine ? null : state.OwnerId, npc.transform.position);
            npcBodies[id] = pose;
        }

        private static void AppendNpcBodies(List<string> entries, string sender)
        {
            if (npcBodies.Count == 0) return;
            expiredBodies.Clear();
            int size = 0;
            foreach (var entry in entries) size += entry.Length + 4;
            foreach (var pair in npcBodies)
            {
                var pose = pair.Value;
                if (!pose || pose.Expired) { expiredBodies.Add(pair.Key); continue; }
                if (pose.Owner != null || string.IsNullOrEmpty(sender)) continue;
                string payload = pose.Capture();
                if (payload == null) continue;
                string update = $"npcbody;{pair.Key};{sender};{payload}";
                if (size + update.Length + 4 > 262144) break;
                entries.Add(update);
                size += update.Length + 4;
            }
            foreach (var id in expiredBodies) npcBodies.Remove(id);
        }

        private static void ReceiveNpcBody(string id, string sender, string data)
        {
            if (!IsLegacySpawnId(id) || !npcBodies.TryGetValue(id, out var pose) || !pose ||
                pose.Expired || pose.Owner != sender || data.Length > 4096) return;
            try { pose.Receive(Convert.FromBase64String(data)); }
            catch (FormatException) { return; }
        }
    }

    internal sealed class NpcBodyPose : MonoBehaviour
    {
        internal string Owner { get; private set; }
        internal bool Expired => Time.unscaledTime >= expires;
        private float expires, last;
        private int deathFrame;
        private Vector3 origin;
        private Transform[] bones;
        private SkinnedMeshRenderer[] skins;
        private int shapeCount;
        private Rigidbody[] bodies;
        private RigidbodyInterpolation[] interpolation;
        private CollisionDetectionMode[] collisionModes;
        private Vector3[] positions;
        private Quaternion[] rotations;
        private bool following;

        internal void Init(string owner, Vector3 deathPosition)
        {
            Owner = owner;
            origin = deathPosition;
            expires = Time.unscaledTime + 5f;
            deathFrame = Time.frameCount;
        }

        private bool BindSkeleton()
        {
            if (bones != null) return true;
            if (Time.frameCount == deathFrame) return false;
            var selected = new HashSet<Transform> { transform };
            var dynamicBodies = new List<Rigidbody>();
            foreach (var rb in GetComponentsInChildren<Rigidbody>(true))
            {
                if (!rb.isKinematic) dynamicBodies.Add(rb);
                selected.Add(rb.transform);
            }
            skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var skin in skins)
            {
                if (skin.sharedMesh) shapeCount += skin.sharedMesh.blendShapeCount;
                foreach (var bone in skin.bones)
                    if (bone) selected.Add(bone);
            }
            var ordered = new List<Transform>();
            foreach (var bone in GetComponentsInChildren<Transform>(true))
                if (selected.Contains(bone)) ordered.Add(bone);
            bones = ordered.ToArray();
            if (12 + bones.Length * 14 + shapeCount > 3072) shapeCount = 0;
            bodies = dynamicBodies.ToArray();
            interpolation = new RigidbodyInterpolation[bodies.Length];
            collisionModes = new CollisionDetectionMode[bodies.Length];
            positions = new Vector3[bones.Length];
            rotations = new Quaternion[bones.Length];
            return true;
        }

        internal string Capture()
        {
            if (!BindSkeleton() || bones.Length > 200) return null;
            using var stream = new MemoryStream(12 + 14 * bones.Length);
            using var w = new BinaryWriter(stream);
            w.Write(origin.x); w.Write(origin.y); w.Write(origin.z);
            foreach (var bone in bones)
            {
                if (!bone) return null;
                Vector3 p = (bone.position - origin) * 1000;
                if (!(p.sqrMagnitude < 32000f * 32000f)) return null;
                w.Write((short)Mathf.RoundToInt(p.x)); w.Write((short)Mathf.RoundToInt(p.y)); w.Write((short)Mathf.RoundToInt(p.z));
                Quaternion q = bone.rotation;
                w.Write((short)(q.x * 32767)); w.Write((short)(q.y * 32767));
                w.Write((short)(q.z * 32767)); w.Write((short)(q.w * 32767));
            }
            if (shapeCount > 0)
                foreach (var skin in skins)
                    if (skin && skin.sharedMesh)
                        for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
                            w.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(skin.GetBlendShapeWeight(i) * .01f) * 255));
            return Convert.ToBase64String(stream.ToArray());
        }

        internal void Receive(byte[] packet)
        {
            if (!BindSkeleton() || packet.Length != 12 + 14 * bones.Length + shapeCount) return;
            using var r = new BinaryReader(new MemoryStream(packet, false));
            Vector3 anchor = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            if (!((anchor - origin).sqrMagnitude < 25f)) return;
            for (int i = 0; i < bones.Length; i++)
            {
                positions[i] = anchor + new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * .001f;
                var q = new Quaternion(r.ReadInt16()/32767f, r.ReadInt16()/32767f, r.ReadInt16()/32767f, r.ReadInt16()/32767f);
                if (Mathf.Abs(Quaternion.Dot(q,q) - 1f) > .01f) return;
                rotations[i] = q.normalized;
            }
            if (shapeCount > 0)
                foreach (var skin in skins)
                    if (skin && skin.sharedMesh)
                        for (int i = 0; i < skin.sharedMesh.blendShapeCount && r.BaseStream.Position < packet.Length; i++)
                            skin.SetBlendShapeWeight(i, r.ReadByte() * (100f / 255));
            if (!following)
            {
                for (int i = 0; i < bodies.Length; i++)
                {
                    var rb = bodies[i];
                    if (!rb) continue;
                    interpolation[i] = rb.interpolation;
                    collisionModes[i] = rb.collisionDetectionMode;
                    rb.interpolation = RigidbodyInterpolation.None;
                    rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                    rb.isKinematic = true;
                }
            }
            following = true;
            last = Time.unscaledTime;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i]) bones[i].SetPositionAndRotation(positions[i], rotations[i]);
        }

        private void Update()
        {
            if (following && Time.unscaledTime - last > .35f) Release();
            if (Expired) Destroy(this);
        }

        private void OnDisable() => Release();

        private void Release()
        {
            if (!following) return;
            for (int i = 0; i < bodies.Length; i++)
            {
                var rb = bodies[i];
                if (!rb) continue;
                rb.isKinematic = false;
                rb.collisionDetectionMode = collisionModes[i];
                rb.interpolation = interpolation[i];
            }
            following = false;
        }
    }
}
