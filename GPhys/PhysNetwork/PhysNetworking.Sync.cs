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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Gore;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private const string SyncCommand = "gphysnet";
        private const int SyncVersion = 1, SyncBudget = 1100, MaxEpochJump = 64;
        private const float SyncKeyframe = 2f;
        private const byte GibRecord = 1, PropRecord = 2;
        private static readonly ConcurrentQueue<string[]> syncPackets = new();
        private static readonly byte[] syncBuffer = new byte[SyncBudget + 160];
        private static readonly Dictionary<uint, GibPiece> gibsByHash = new();
        private static readonly Dictionary<uint, GameObject> propsByHash = new();
        private static readonly List<(float Age, GibPiece Gib, NetPropSync Prop)> syncCandidates = new();
        private static readonly List<int> syncWritten = new();
        private static int propMapCount = -1, propMapFrame = -1;
        private static float nextOrphanCheck;
        private static bool syncWasActive;

        internal static bool SyncActive => NetworkSystem.Instance?.InRoom == true && ModdingLockedMeasures.isInModdedLobby;

        private static bool SyncReady => SyncActive && GibTransportReady;

        private static void InitSync()
        {
            PlayerPropCarry.RemoteOwned = RemoteOwnedBody;
            PlayerPropCarry.CanTake = CanTakeBody;
            PlayerPropCarry.Take = TakeBody;
        }

        internal static bool RemoteOwnedBody(Rigidbody body)
        {
            if (!body) return false;
            var piece = body.GetComponentInParent<GibPiece>();
            if (piece) return !piece.NetLocal;
            var net = body.GetComponentInParent<NetworkedObject>();
            return net && !net.isMine;
        }

        internal static bool CanTakeBody(Rigidbody body)
        {
            if (!body || !SyncReady) return false;
            var piece = body.GetComponentInParent<GibPiece>();
            if (piece) return piece.NetId != null && piece.NetOwner != null;
            var net = body.GetComponentInParent<NetworkedObject>();
            var sync = net ? SyncOf(net.gameObject) : null;
            return sync && sync.CanChangeHands && sync.Body == body && !sync.OwnerFrozen;
        }

        internal static bool TakeBody(Rigidbody body)
        {
            if (!body) return false;
            var piece = body.GetComponentInParent<GibPiece>();
            if (piece) return ClaimGib(piece);
            var net = body.GetComponentInParent<NetworkedObject>();
            return net && ClaimProp(net.gameObject);
        }

        internal static bool TakeForGrab(Rigidbody body)
        {
            if (!body) return false;
            if (!RemoteOwnedBody(body)) return !body.isKinematic;
            return CanTakeBody(body) && TakeBody(body) && !body.isKinematic;
        }

        internal static bool LostGrabbedBody(Rigidbody body) => !body || body.isKinematic || RemoteOwnedBody(body);

        internal static bool ClaimGib(GibPiece piece)
        {
            if (!piece || piece.NetId == null) return false;
            if (piece.NetLocal) return true;
            if (!SyncReady) return false;
            piece.NetEpoch++;
            piece.NetOwner = LocalNetworkId;
            piece.TakeLocal();
            SendSync("claim", "g;" + piece.NetEpoch.ToString(CultureInfo.InvariantCulture) + ";" + piece.NetId, false);
            return true;
        }

        internal static bool ClaimProp(GameObject obj)
        {
            var sync = SyncOf(obj);
            if (!sync) return false;
            if (sync.Net.isMine) return true;
            if (!SyncReady || !sync.CanChangeHands || sync.OwnerFrozen) return false;
            sync.Epoch++;
            sync.Owner = LocalNetworkId;
            sync.TakeLocal();
            SendSync("claim", "o;" + sync.Epoch.ToString(CultureInfo.InvariantCulture) + ";" + sync.Id, false);
            return true;
        }

        private static bool WinsClaim(int epoch, string claimant, int currentEpoch, string currentOwner) =>
            epoch > currentEpoch && epoch <= currentEpoch + MaxEpochJump ||
            epoch == currentEpoch && (currentOwner == null || string.CompareOrdinal(claimant, currentOwner) < 0);

        private static void ReceiveClaim(string sender, string data)
        {
            var f = data.Split(new[] { ';' }, 3);
            if (f.Length != 3 || f[2].Length is 0 or > 128 ||
                !int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int epoch) || epoch <= 0) return;
            if (f[0] == "g")
            {
                var piece = GibRegistry.FindNet(f[2]);
                if (!piece || piece.NetOwner == null || !WinsClaim(epoch, sender, piece.NetEpoch, piece.NetOwner)) return;
                bool wasLocal = piece.NetLocal;
                piece.NetOwner = sender;
                piece.NetEpoch = epoch;
                if (wasLocal || !piece.Kinematic) piece.FollowRemote();
            }
            else if (f[0] == "o")
            {
                GameObject obj = null;
                foreach (var entry in SpawnedObjectAndIDs)
                    if (entry.Key && entry.Value == f[2]) { obj = entry.Key; break; }
                var sync = SyncOf(obj);
                if (!sync || !sync.CanChangeHands || !WinsClaim(epoch, sender, sync.Epoch, sync.Owner)) return;
                bool wasLocal = sync.Net.isMine;
                sync.Owner = sender;
                sync.Epoch = epoch;
                if (wasLocal) sync.FollowRemote();
            }
        }

        private static void SendSync(string type, string data, bool snapshot, Action sent = null)
        {
            if (!SyncReady) return;
            string packet = FormatWeaponPacket(SyncCommand, weaponRoom, LocalNetworkId, type, data);
            if (!snapshot) server.SendMessage(packet);
            else if (!server.TrySendSnapshot(packet)) return;
            sent?.Invoke();
        }

        private static bool ReceiveSyncPacket(string[] packet)
        {
            if (packet[0] != SyncCommand) return false;
            if (packet.Length == 5 && packet[1].Length <= 128 && packet[2].Length is > 0 and <= 128 &&
                packet[3] is "pose" or "claim" && packet[4].Length <= 6000 && syncPackets.Count < 512)
                syncPackets.Enqueue(packet);
            return true;
        }

        private static void UpdateSyncNetworking()
        {
            if (!SyncActive)
            {
                if (syncWasActive) LocalizeAll();
                syncWasActive = false;
                while (syncPackets.TryDequeue(out _)) { }
                return;
            }
            syncWasActive = true;
            string me = LocalNetworkId;
            if (string.IsNullOrEmpty(me)) return;

            gibsByHash.Clear();
            bool gibMap = false;
            for (int i = 0; i < 256 && syncPackets.TryDequeue(out var packet); i++)
            {
                if (packet[1] != weaponRoom || packet[2] == me || FindRoomPlayer(packet[2]) == null) continue;
                try
                {
                    if (packet[3] == "claim") ReceiveClaim(packet[2], packet[4]);
                    else ReceivePoses(packet[2], packet[4], ref gibMap);
                }
                catch (Exception ex)
                {
                    Log.Warn($"[NETW] {packet[3]} from {packet[2]} failed: {ex.Message}");
                }
            }

            if (Time.unscaledTime >= nextOrphanCheck)
            {
                nextOrphanCheck = Time.unscaledTime + 1f;
                AdoptOrphans(me);
            }
            if (GibTransportReady) SendPoses(me);
        }

        private static void LocalizeAll()
        {
            foreach (var piece in GibRegistry.Pieces)
            {
                if (!piece || piece.NetOwner == null) continue;
                piece.NetOwner = null;
                piece.NetEpoch = 0;
                piece.TakeLocal();
            }
            foreach (var sync in NetPropSync.All)
            {
                if (!sync) continue;
                sync.Owner = null;
                sync.Epoch = 0;
            }
        }

        private static void AdoptOrphans(string me)
        {
            var members = NetworkSystem.Instance?.AllNetPlayers;
            if (members == null) return;
            string lowest = me;
            foreach (var member in members)
                if (!string.IsNullOrEmpty(member?.UserId) && string.CompareOrdinal(member.UserId, lowest) < 0) lowest = member.UserId;
            if (lowest != me) return;
            foreach (var piece in new List<GibPiece>(GibRegistry.Pieces))
                if (piece && piece.NetId != null && piece.NetOwner != null && piece.NetOwner != me && FindRoomPlayer(piece.NetOwner) == null)
                    ClaimGib(piece);
            foreach (var sync in new List<NetPropSync>(NetPropSync.All))
                if (sync && sync.CanChangeHands && sync.Owner != null && sync.Owner != me && FindRoomPlayer(sync.Owner) == null)
                    ClaimProp(sync.gameObject);
        }

        private static void ReceivePoses(string sender, string text, ref bool gibMap)
        {
            byte[] data;
            try { data = Convert.FromBase64String(text); }
            catch (FormatException) { return; }
            int p = 0;
            if (!SyncCodec.U8(data, ref p, out byte version) || version != SyncVersion) return;
            while (p < data.Length)
            {
                if (!SyncCodec.U8(data, ref p, out byte kind)) return;
                bool ok = kind switch
                {
                    GibRecord => ReadGib(data, ref p, sender, ref gibMap),
                    PropRecord => ReadProp(data, ref p, sender),
                    _ => false
                };
                if (!ok) return;
            }
        }

        private static bool ReadGib(byte[] data, ref int p, string sender, ref bool gibMap)
        {
            if (!SyncCodec.U32(data, ref p, out uint hash) || !SyncCodec.U8(data, ref p, out byte mask) || mask == 0 ||
                !SyncCodec.Vec(data, ref p, out var rootPos) || !SyncCodec.Rot(data, ref p, out var rootRot) ||
                !SyncCodec.Short3(data, ref p, .01f, out var rootVelocity)) return false;
            if (!gibMap)
            {
                gibMap = true;
                foreach (var piece in GibRegistry.Pieces)
                    if (piece && piece.NetId != null) gibsByHash[piece.NetHash] = piece;
            }
            gibsByHash.TryGetValue(hash, out var target);
            bool apply = target && target.NetOwner == sender && target.gameObject.activeInHierarchy && SyncCodec.Plausible(rootPos);
            int root = SyncCodec.LowestBit(mask);
            if (apply)
            {
                if (!target.Kinematic) target.FollowRemote();
                target.SetNetTarget(root, rootPos, rootRot);
                target.SetNetVelocity(root, rootVelocity);
            }
            for (int i = root + 1; i < GibParts.Count; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                if (!SyncCodec.Short3(data, ref p, .001f, out var offset) || !SyncCodec.Rot(data, ref p, out var rotation)) return false;
                if (apply) target.SetNetTarget(i, rootPos + offset, rotation);
            }
            return true;
        }

        private static bool ReadProp(byte[] data, ref int p, string sender)
        {
            if (!SyncCodec.U32(data, ref p, out uint hash) || !SyncCodec.U8(data, ref p, out byte flags) ||
                !SyncCodec.Vec(data, ref p, out var position) || !SyncCodec.Rot(data, ref p, out var rotation) ||
                !SyncCodec.Short3(data, ref p, .01f, out var velocity)) return false;
            var sync = SyncOf(FindProp(hash));
            if (sync && sync.CanChangeHands && sync.Owner == sender && !sync.Net.isMine && SyncCodec.Plausible(position))
                sync.SetTarget(position, rotation, velocity, (flags & 1) != 0);
            return true;
        }

        private static GameObject FindProp(uint hash)
        {
            if (propsByHash.TryGetValue(hash, out var obj) && obj) return obj;
            if (propMapCount == SpawnedObjectAndIDs.Count && propMapFrame == Time.frameCount) return null;
            propMapCount = SpawnedObjectAndIDs.Count;
            propMapFrame = Time.frameCount;
            propsByHash.Clear();
            foreach (var entry in SpawnedObjectAndIDs)
                if (entry.Key && !string.IsNullOrEmpty(entry.Value)) propsByHash[GibPiece.HashId(entry.Value)] = entry.Key;
            return propsByHash.TryGetValue(hash, out obj) ? obj : null;
        }

        private static NetPropSync SyncOf(GameObject obj)
        {
            if (!obj) return null;
            if (obj.TryGetComponent<NetPropSync>(out var sync)) return sync;
            if (!obj.TryGetComponent<NetworkedObject>(out var net) || !SpawnedObjectAndIDs.TryGetValue(obj, out var id) ||
                string.IsNullOrEmpty(id)) return null;
            sync = obj.AddComponent<NetPropSync>();
            sync.Net = net;
            sync.Id = id;
            sync.Hash = GibPiece.HashId(id);
            sync.Eligible = IsStreamProp(obj, out sync.Body);
            sync.Owner = net.isMine ? LocalNetworkId : net.OwnerId;
            return sync;
        }

        private static bool IsStreamProp(GameObject obj, out Rigidbody body)
        {
            body = null;
            if (obj.GetComponentInChildren<GNPC>(true) || obj.GetComponentInChildren<GVehicle>(true) ||
                obj.GetComponentInChildren<GPhysHoldable>(true) || obj.GetComponentInChildren<RemotePossessionView>(true))
                return false;
            var bodies = obj.GetComponentsInChildren<Rigidbody>(true);
            if (bodies.Length != 1) return false;
            body = bodies[0];
            return true;
        }

        private static void SendPoses(string me)
        {
            float now = Time.unscaledTime;
            syncCandidates.Clear();
            foreach (var piece in GibRegistry.Pieces)
            {
                if (!piece || piece.NetId == null || piece.NetOwner != me || piece.Kinematic || !piece.gameObject.activeInHierarchy) continue;
                if (now - piece.NetSentAt >= SyncKeyframe || GibMoved(piece)) syncCandidates.Add((now - piece.NetSentAt, piece, null));
            }
            if (gpInst != null)
                foreach (var obj in gpInst.createdObjects)
                {
                    if (!obj || !obj.TryGetComponent<NetworkedObject>(out var net) || !net.isMine || !net.LegacyPublished) continue;
                    var sync = SyncOf(obj);
                    if (!sync || !sync.CanChangeHands || !sync.Body) continue;
                    if (sync.Owner != me) sync.Owner = me;
                    if (now - sync.SentAt >= SyncKeyframe || sync.Moved()) syncCandidates.Add((now - sync.SentAt, null, sync));
                }
            if (syncCandidates.Count == 0) return;
            syncCandidates.Sort((a, b) => b.Age.CompareTo(a.Age));

            int p = 0;
            SyncCodec.PutU8(syncBuffer, ref p, SyncVersion);
            syncWritten.Clear();
            for (int i = 0; i < syncCandidates.Count; i++)
            {
                var (_, gib, prop) = syncCandidates[i];
                int before = p;
                bool fits = gib ? WriteGib(gib, ref p) : WriteProp(prop, ref p);
                if (!fits) { p = before; continue; }
                syncWritten.Add(i);
            }
            if (syncWritten.Count == 0) return;
            SendSync("pose", Convert.ToBase64String(syncBuffer, 0, p), true, () =>
            {
                foreach (int i in syncWritten)
                {
                    var (_, gib, prop) = syncCandidates[i];
                    if (gib) MarkGibSent(gib, now);
                    else if (prop) prop.MarkSent(now);
                }
            });
        }

        private static bool GibMoved(GibPiece piece)
        {
            for (int i = 0; i < GibParts.Count; i++)
            {
                var b = piece.Bodies[i];
                if (b && SyncCodec.Changed(b.position, b.rotation, piece.NetSentPos[i], piece.NetSentRot[i])) return true;
            }
            return false;
        }

        private static void MarkGibSent(GibPiece piece, float now)
        {
            piece.NetSentAt = now;
            for (int i = 0; i < GibParts.Count; i++)
            {
                var b = piece.Bodies[i];
                if (!b) continue;
                piece.NetSentPos[i] = b.position;
                piece.NetSentRot[i] = b.rotation;
            }
        }

        private static bool WriteGib(GibPiece piece, ref int p)
        {
            int mask = 0, count = 0;
            for (int i = 0; i < GibParts.Count; i++)
                if (piece.Bodies[i]) { mask |= 1 << i; count++; }
            if (mask == 0 || p + 28 + (count - 1) * 10 > SyncBudget) return false;
            int root = SyncCodec.LowestBit(mask);
            var rootBody = piece.Bodies[root];
            var rootPos = rootBody.position;
            SyncCodec.PutU8(syncBuffer, ref p, GibRecord);
            SyncCodec.PutU32(syncBuffer, ref p, piece.NetHash);
            SyncCodec.PutU8(syncBuffer, ref p, (byte)mask);
            SyncCodec.PutVec(syncBuffer, ref p, rootPos);
            SyncCodec.PutRot(syncBuffer, ref p, rootBody.rotation);
            SyncCodec.PutShort3(syncBuffer, ref p, rootBody.linearVelocity, .01f);
            for (int i = root + 1; i < GibParts.Count; i++)
            {
                var b = piece.Bodies[i];
                if (!b) continue;
                SyncCodec.PutShort3(syncBuffer, ref p, b.position - rootPos, .001f);
                SyncCodec.PutRot(syncBuffer, ref p, b.rotation);
            }
            return true;
        }

        private static bool WriteProp(NetPropSync sync, ref int p)
        {
            if (p + 28 > SyncBudget) return false;
            var body = sync.Body;
            SyncCodec.PutU8(syncBuffer, ref p, PropRecord);
            SyncCodec.PutU32(syncBuffer, ref p, sync.Hash);
            SyncCodec.PutU8(syncBuffer, ref p, (byte)(body.isKinematic ? 1 : 0));
            SyncCodec.PutVec(syncBuffer, ref p, body.position);
            SyncCodec.PutRot(syncBuffer, ref p, body.rotation);
            SyncCodec.PutShort3(syncBuffer, ref p, body.isKinematic ? Vector3.zero : body.linearVelocity, .01f);
            return true;
        }
    }

    internal sealed class NetPropSync : MonoBehaviour
    {
        internal static readonly HashSet<NetPropSync> All = new();
        internal NetworkedObject Net;
        internal Rigidbody Body;
        internal string Id, Owner;
        internal uint Hash;
        internal int Epoch;
        internal bool Eligible, OwnerFrozen;
        internal float SentAt = float.NegativeInfinity;
        private float lastPose = float.NegativeInfinity;
        private Vector3 sentPos, targetPos, velocity;
        private Quaternion sentRot = Quaternion.identity, targetRot = Quaternion.identity;
        private bool sentFrozen, hasTarget;

        internal bool Streaming => Time.unscaledTime - lastPose < 1f;
        internal bool CanChangeHands => Eligible && Net && Body;

        private void Awake() => All.Add(this);
        private void OnDestroy() => All.Remove(this);

        internal bool Moved() => Body.isKinematic != sentFrozen || SyncCodec.Changed(Body.position, Body.rotation, sentPos, sentRot);

        internal void MarkSent(float now)
        {
            SentAt = now;
            sentPos = Body.position;
            sentRot = Body.rotation;
            sentFrozen = Body.isKinematic;
        }

        internal void SetTarget(Vector3 position, Quaternion rotation, Vector3 streamedVelocity, bool frozen)
        {
            if (!hasTarget) Body.isKinematic = true;
            targetPos = position;
            targetRot = rotation;
            velocity = streamedVelocity;
            OwnerFrozen = frozen;
            hasTarget = true;
            lastPose = Time.unscaledTime;
        }

        internal void TakeLocal()
        {
            Net.isMine = true;
            Net.LegacyPublished = true;
            PhysNetworking.BlobOwnershipChanged(gameObject, Owner, true);
            hasTarget = false;
            SentAt = float.NegativeInfinity;
            if (!Body) return;
            Body.isKinematic = OwnerFrozen;
            if (!Body.isKinematic)
            {
                Body.linearVelocity = velocity;
                Body.WakeUp();
            }
        }

        internal void FollowRemote()
        {
            Net.isMine = false;
            PhysNetworking.BlobOwnershipChanged(gameObject, Owner, false);
            if (!Body) return;
            velocity = Body.isKinematic ? Vector3.zero : Body.linearVelocity;
            Body.isKinematic = true;
            targetPos = Body.position;
            targetRot = Body.rotation;
            hasTarget = true;
            lastPose = Time.unscaledTime;
        }

        private void Update()
        {
            if (!hasTarget || !Body || Net && Net.isMine) return;
            var t = Body.transform;
            var goal = targetPos + velocity * Mathf.Min(Time.unscaledTime - lastPose, .1f);
            if ((t.position - goal).sqrMagnitude > 25f) t.SetPositionAndRotation(goal, targetRot);
            else
            {
                float k = 1f - Mathf.Exp(-20f * Time.deltaTime);
                t.SetPositionAndRotation(Vector3.Lerp(t.position, goal, k), Quaternion.Slerp(t.rotation, targetRot, k));
            }
        }
    }

    internal static class SyncCodec
    {
        private const float RotRange = .70710678f;

        internal static int LowestBit(int mask)
        {
            for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) return i;
            return -1;
        }

        internal static bool Plausible(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z) &&
            v.sqrMagnitude < 1e10f;

        internal static bool Changed(Vector3 position, Quaternion rotation, Vector3 sentPosition, Quaternion sentRotation) =>
            (position - sentPosition).sqrMagnitude > 1e-6f || Quaternion.Angle(rotation, sentRotation) > .3f;

        internal static void PutU8(byte[] b, ref int p, int v) => b[p++] = (byte)v;

        internal static void PutU32(byte[] b, ref int p, uint v)
        {
            b[p++] = (byte)v; b[p++] = (byte)(v >> 8); b[p++] = (byte)(v >> 16); b[p++] = (byte)(v >> 24);
        }

        internal static void PutF32(byte[] b, ref int p, float v) => PutU32(b, ref p, (uint)BitConverter.SingleToInt32Bits(v));

        internal static void PutVec(byte[] b, ref int p, Vector3 v)
        {
            PutF32(b, ref p, v.x); PutF32(b, ref p, v.y); PutF32(b, ref p, v.z);
        }

        internal static void PutShort3(byte[] b, ref int p, Vector3 v, float unit)
        {
            for (int i = 0; i < 3; i++)
            {
                int s = Mathf.Clamp(Mathf.RoundToInt(v[i] / unit), -32767, 32767);
                b[p++] = (byte)s; b[p++] = (byte)(s >> 8);
            }
        }

        internal static void PutRot(byte[] b, ref int p, Quaternion q)
        {
            q = Quaternion.Normalize(q);
            int largest = 0;
            for (int i = 1; i < 4; i++) if (Mathf.Abs(q[i]) > Mathf.Abs(q[largest])) largest = i;
            float sign = q[largest] < 0f ? -1f : 1f;
            uint packed = (uint)largest << 30;
            int shift = 20;
            for (int i = 0; i < 4; i++)
            {
                if (i == largest) continue;
                int n = Mathf.Clamp(Mathf.RoundToInt((q[i] * sign / RotRange * .5f + .5f) * 1023f), 0, 1023);
                packed |= (uint)n << shift;
                shift -= 10;
            }
            PutU32(b, ref p, packed);
        }

        internal static bool U8(byte[] b, ref int p, out byte v)
        {
            v = 0;
            if (p + 1 > b.Length) return false;
            v = b[p++];
            return true;
        }

        internal static bool U32(byte[] b, ref int p, out uint v)
        {
            v = 0;
            if (p + 4 > b.Length) return false;
            v = b[p] | (uint)b[p + 1] << 8 | (uint)b[p + 2] << 16 | (uint)b[p + 3] << 24;
            p += 4;
            return true;
        }

        internal static bool Vec(byte[] b, ref int p, out Vector3 v)
        {
            v = default;
            if (!U32(b, ref p, out uint x) || !U32(b, ref p, out uint y) || !U32(b, ref p, out uint z)) return false;
            v = new Vector3(BitConverter.Int32BitsToSingle((int)x), BitConverter.Int32BitsToSingle((int)y),
                BitConverter.Int32BitsToSingle((int)z));
            return true;
        }

        internal static bool Short3(byte[] b, ref int p, float unit, out Vector3 v)
        {
            v = default;
            if (p + 6 > b.Length) return false;
            for (int i = 0; i < 3; i++)
            {
                v[i] = (short)(b[p] | b[p + 1] << 8) * unit;
                p += 2;
            }
            return true;
        }

        internal static bool Rot(byte[] b, ref int p, out Quaternion q)
        {
            q = Quaternion.identity;
            if (!U32(b, ref p, out uint packed)) return false;
            int largest = (int)(packed >> 30);
            var r = new Quaternion();
            float sum = 0f;
            int shift = 20;
            for (int i = 0; i < 4; i++)
            {
                if (i == largest) continue;
                float v = (((packed >> shift) & 1023) / 1023f - .5f) * 2f * RotRange;
                r[i] = v;
                sum += v * v;
                shift -= 10;
            }
            r[largest] = Mathf.Sqrt(Mathf.Max(0f, 1f - sum));
            q = Quaternion.Normalize(r);
            return true;
        }
    }
}
