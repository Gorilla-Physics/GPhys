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
using System.IO;
using System.Linq;
using GPhys.Types;
using GPhys.Types.Blobulator;
using GPhys.Types.Objects;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        const string BlobCommand = "gphysblob";
        const int MaxBlobPacket = 768 * 1024;
        const int MaxBlobEntities = 256;
        const int MaxPaintHistory = 8192;
        static readonly ConcurrentQueue<string[]> blobPackets = new();
        static readonly Dictionary<GameObject, BlobulatorNetworkObject> localBlobs = new();
        static readonly Dictionary<string, BlobulatorNetworkObject> remoteBlobs = new();
        static readonly HashSet<string> deletedBlobs = new();
        static readonly Queue<string> deletedBlobOrder = new();
        static readonly List<BlobPaintEvent> paintHistory = new();
        static readonly HashSet<string> seenPaintEvents = new();
        static readonly Queue<(string Sender, BlobPaintEvent Paint, float Expires)> pendingBlobPaint = new();
        static readonly Queue<BlobPaintEvent> blobCatchup = new();
        static readonly List<PaintBlobRenderer.Particle> blobParticleScratch = new();
        static readonly List<BlobPortalMatrix> blobPortalScratch = new();
        static bool blobInstalled;
        static int replayingBlob;
        static long blobEventSequence;
        static float nextBlobScan, nextBlobFrame;
        static string blobRoom, blobScene;

        static void StartBlobulatorNetworking()
        {
            if (blobInstalled) return;
            blobInstalled = true;
            BlobulatorSystem.PaintProjected += PublishBlobPaint;
            BlobulatorSystem.PaintErased += PublishBlobErase;
        }

        static void StopBlobulatorNetworking()
        {
            if (blobInstalled)
            {
                BlobulatorSystem.PaintProjected -= PublishBlobPaint;
                BlobulatorSystem.PaintErased -= PublishBlobErase;
                blobInstalled = false;
            }
            ResetBlobulatorNetworking();
        }

        static bool BlobTransportReady => server && weaponRoom != null &&
            NetworkSystem.Instance?.InRoom == true && !string.IsNullOrEmpty(LocalNetworkId);

        static void ResetBlobulatorNetworking()
        {
            replayingBlob++;
            try
            {
                foreach (var view in remoteBlobs.Values.ToArray())
                    if (view) Object.Destroy(view.gameObject);
                foreach (var view in localBlobs.Values)
                    if (view) view.Published = false;
                localBlobs.Clear();
                remoteBlobs.Clear();
                deletedBlobs.Clear();
                deletedBlobOrder.Clear();
                paintHistory.Clear();
                seenPaintEvents.Clear();
                pendingBlobPaint.Clear();
                blobCatchup.Clear();
                while (blobPackets.TryDequeue(out _)) { }
                nextBlobScan = nextBlobFrame = 0f;
                blobRoom = blobScene = null;
            }
            finally { replayingBlob--; }
        }

        static bool ReceiveBlobulatorPacket(string[] packet)
        {
            if (packet[0] != BlobCommand) return false;
            if (packet.Length == 8 && packet[1].Length <= 128 && packet[2].Length is > 0 and <= 128 &&
                packet[3].Length <= 256 && packet[4] is "frame" or "delete" or "paint" or "history" or "request" &&
                packet[5].Length <= 192 && packet[6].Length <= 24 && packet[7].Length <= MaxBlobPacket && blobPackets.Count < 256)
                blobPackets.Enqueue(packet);
            return true;
        }

        static void SendBlobPacket(string action, string id, long sequence, string payload, bool snapshot = false)
        {
            if (!BlobTransportReady || payload.Length > MaxBlobPacket) return;
            string packet = FormatWeaponPacket(BlobCommand, weaponRoom, LocalNetworkId, ObjectSceneKey(), action,
                id, sequence.ToString(System.Globalization.CultureInfo.InvariantCulture), payload);
            if (snapshot) server.TrySendSnapshot(packet);
            else server.SendMessage(packet);
        }

        static void UpdateBlobulatorNetworking()
        {
            string scene = ObjectSceneKey();
            string room = BlobTransportReady ? weaponRoom : null;
            if (blobRoom != room || blobScene != scene)
            {
                ResetBlobulatorNetworking();
                blobRoom = room;
                blobScene = scene;
                if (room != null) SendBlobPacket("request", "", 0, "");
            }
            if (room == null) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < 64 && blobPackets.TryDequeue(out var packet); i++)
            {
                if (packet[1] != room || packet[2] == LocalNetworkId || packet[3] != scene || FindRoomPlayer(packet[2]) == null ||
                    !long.TryParse(packet[6], out long sequence) || sequence < 0) continue;
                string sender = packet[2], id = packet[5], action = packet[4];
                if (!SpendCommandBudget(sender, BlobCommand + action, action == "frame" ? 300f : 128f,
                    action == "frame" ? 240f : 80f)) continue;
                try
                {
                    if (action == "frame" && IsLegacySpawnId(id)) ApplyBlobFrame(sender, id, sequence, packet[7]);
                    else if (action == "delete" && IsLegacySpawnId(id)) RemoveBlobReplica(sender, id);
                    else if (action is "paint" or "history") ReceiveBlobPaint(sender, packet[7], action == "history");
                    else if (action == "request" && SpendCommandBudget(sender, "blobrequest", 2f, .2f))
                    {
                        nextBlobScan = nextBlobFrame = 0f;
                        foreach (var view in localBlobs.Values) if (view) view.Published = false;
                        if (blobCatchup.Count == 0)
                            foreach (var paint in paintHistory) blobCatchup.Enqueue(paint);
                    }
                }
                catch (Exception error) when (error is IOException or ArgumentException or OverflowException or FormatException)
                {
                    Log.Chatty($"Ignored malformed blobulator {action}: {error.Message}");
                }
            }
            int pending = Mathf.Min(pendingBlobPaint.Count, 32);
            for (int i = 0; i < pending; i++)
            {
                var paint = pendingBlobPaint.Dequeue();
                if (TryApplyBlobPaint(paint.Paint) || paint.Expires <= now) continue;
                pendingBlobPaint.Enqueue(paint);
            }
            if (now >= nextBlobScan)
            {
                nextBlobScan = now + .25f;
                DiscoverBlobObjects();
                foreach (var view in remoteBlobs.Values.ToArray())
                    if (view && FindRoomPlayer(view.Owner) == null) RemoveBlobReplica(view.Owner, view.Id);
            }
            if (now >= nextBlobFrame)
            {
                nextBlobFrame = now + .1f;
                foreach (var view in localBlobs.Values.ToArray())
                {
                    if (!view) continue;
                    var owner = view.GetComponent<NetworkedObject>();
                    if (owner && !owner.isMine) continue;
                    string payload = Convert.ToBase64String(CaptureBlobFrame(view));
                    SendBlobPacket("frame", view.Id, ++view.Sequence, payload, view.Published);
                    view.Published = true;
                }
            }
            for (int i = 0; i < 12 && blobCatchup.Count != 0; i++)
                SendBlobPacket("history", "", 0, Convert.ToBase64String(EncodePaint(blobCatchup.Dequeue())));
        }

        static void DiscoverBlobObjects()
        {
            if (localBlobs.Count == 0 && remoteBlobs.Count == 0 && BlobulatorSystem.Renderers.Count == 0 &&
                BlobulatorSystem.Sprayers.Count == 0 && BlobulatorSystem.Erasers.Count == 0 &&
                BlobulatorSystem.Simulations.Count == 0) return;

            foreach (var pair in localBlobs.ToArray()) if (!pair.Key || !pair.Value) localBlobs.Remove(pair.Key);
            foreach (var sprayer in BlobulatorSystem.Sprayers)
                RegisterBlobObject(sprayer.gameObject, 1);
            foreach (var eraser in BlobulatorSystem.Erasers)
                RegisterBlobObject(eraser.gameObject, 2);
            foreach (var simulation in BlobulatorSystem.Simulations)
                RegisterBlobObject(simulation.gameObject, 3);
            var sprayerRenderers = new HashSet<PaintBlobRenderer>();
            foreach (var view in localBlobs.Values)
                if (view && view.TryGetComponent<GelSprayer>(out var sprayer) && sprayer.Renderer) sprayerRenderers.Add(sprayer.Renderer);
            foreach (var view in remoteBlobs.Values)
                if (view && view.TryGetComponent<GelSprayer>(out var sprayer) && sprayer.Renderer) sprayerRenderers.Add(sprayer.Renderer);
            foreach (var renderer in BlobulatorSystem.Renderers.ToArray())
            {
                if (!renderer || sprayerRenderers.Contains(renderer) || renderer.GetComponentInParent<Ep3BlobSimulation>() ||
                    renderer.GetComponentInParent<BlobulatorNetworkObject>()) continue;
                RegisterBlobObject(renderer.gameObject, 0);
            }
        }

        static void RegisterBlobObject(GameObject root, byte kind)
        {
            if (!root || !root.scene.IsValid() || localBlobs.Count >= MaxBlobEntities || localBlobs.ContainsKey(root) ||
                root.GetComponent<BlobulatorNetworkObject>() is { } known && !known.Local) return;
            var state = root.GetComponent<NetworkedObject>();
            if (state && !state.isMine) return;
            var view = root.GetComponent<BlobulatorNetworkObject>() ?? root.AddComponent<BlobulatorNetworkObject>();
            view.Local = true;
            view.Kind = kind;
            view.Id = EnsureSpawnId(root);
            view.Owner = LocalNetworkId;
            view.Room = weaponRoom;
            view.Scene = ObjectSceneKey();
            view.Published = false;
            localBlobs[root] = view;
            state = SetObjectOwnership(root, true);
            state.OwnerId = LocalNetworkId;
            state.PublishedRoom = weaponRoom;
            state.SceneKey = view.Scene;
        }

        internal static bool IsBlobulatorObject(GameObject root) => root &&
            (root.GetComponent<BlobulatorNetworkObject>() || root.GetComponent<GelSprayer>() ||
                root.GetComponent<GelEraser>() || root.GetComponent<Ep3BlobSimulation>() || root.GetComponent<PaintBlobRenderer>());

        internal static void BlobOwnershipChanged(GameObject root, string owner, bool local)
        {
            var view = root.GetComponent<BlobulatorNetworkObject>();
            if (!view || view.Kind is not (1 or 2) || string.IsNullOrEmpty(owner)) return;
            localBlobs.Remove(root);
            remoteBlobs.Remove(view.Owner + ":" + view.Id);
            view.Owner = owner;
            view.Local = local;
            view.Published = false;
            view.Sequence = 0;
            var net = root.GetComponent<NetworkedObject>();
            if (net) { net.OwnerId = owner; net.LegacyPublished = false; }
            if (local) localBlobs[root] = view;
            else remoteBlobs[owner + ":" + view.Id] = view;
            if (root.TryGetComponent<GelSprayer>(out var sprayer))
            {
                sprayer.RemotePlayback = !local;
                sprayer.Renderer.PaintDecals = local;
            }
            if (root.TryGetComponent<GelEraser>(out var eraser)) eraser.RemotePlayback = !local;
            nextBlobFrame = 0f;
        }

        internal static void BlobObjectDestroyed(BlobulatorNetworkObject view)
        {
            if (view.Local)
            {
                localBlobs.Remove(view.gameObject);
                if (replayingBlob == 0 && view.Published && view.Room == weaponRoom && view.Scene == ObjectSceneKey())
                    SendBlobPacket("delete", view.Id, ++view.Sequence, "");
            }
            else if (remoteBlobs.TryGetValue(view.Owner + ":" + view.Id, out var current) && current == view)
                remoteBlobs.Remove(view.Owner + ":" + view.Id);
        }

        static void RemoveBlobReplica(string sender, string id)
        {
            string key = sender + ":" + id;
            if (deletedBlobs.Add(key))
            {
                deletedBlobOrder.Enqueue(key);
                if (deletedBlobOrder.Count > 2048) deletedBlobs.Remove(deletedBlobOrder.Dequeue());
            }
            if (remoteBlobs.TryGetValue(key, out var view))
            {
                remoteBlobs.Remove(key);
                if (view) Object.Destroy(view.gameObject);
            }
        }

        static byte[] CaptureBlobFrame(BlobulatorNetworkObject view)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write((byte)2);
            writer.Write(view.Kind);
            WriteBlobVector(writer, view.transform.position);
            Quaternion rotation = view.transform.rotation;
            writer.Write(rotation.x); writer.Write(rotation.y); writer.Write(rotation.z); writer.Write(rotation.w);
            WriteBlobVector(writer, view.transform.localScale);
            writer.Write(view.gameObject.activeSelf);
            var body = view.GetComponent<Rigidbody>();
            writer.Write(!body || body.isKinematic);
            WriteBlobVector(writer, body && !body.isKinematic ? body.linearVelocity : Vector3.zero);
            if (view.Kind == 1)
            {
                var sprayer = view.GetComponent<GelSprayer>();
                writer.Write(sprayer.enabled);
                writer.Write((byte)sprayer.GelType);
                writer.Write(sprayer.SprayRate); writer.Write(sprayer.SprayRadiusScale); writer.Write(sprayer.MuzzleSpeed);
                writer.Write(sprayer.SprayCone); writer.Write(sprayer.Gravity); writer.Write(sprayer.AirLifetime);
                writer.Write(sprayer.SplashSeconds); writer.Write(sprayer.MaxAirborne);
                WriteBlobVector(writer, sprayer.SprayOffset); WriteBlobVector(writer, sprayer.SprayDirection);
                WriteBlobRenderer(writer, sprayer.Renderer);
                byte[] airborne = sprayer.CaptureNetworkState();
                writer.Write(airborne.Length); writer.Write(airborne);
            }
            else if (view.Kind == 2)
            {
                var eraser = view.GetComponent<GelEraser>();
                writer.Write(eraser.enabled);
                writer.Write(eraser.EraseRadius); writer.Write(eraser.EraseInterval); WriteBlobVector(writer, eraser.EraseOffset);
            }
            else if (view.Kind == 3)
            {
                var simulation = view.GetComponent<Ep3BlobSimulation>();
                var npc = view.GetComponent<Ep3Blob>();
                writer.Write(npc ? npc.CurrentHealth : -1f);
                byte[] state = simulation.CaptureNetworkState();
                writer.Write(state.Length); writer.Write(state);
            }
            else WriteBlobRenderer(writer, view.GetComponent<PaintBlobRenderer>());
            return stream.ToArray();
        }

        static void WriteBlobRenderer(BinaryWriter writer, PaintBlobRenderer renderer)
        {
            writer.Write(renderer && renderer.isActiveAndEnabled);
            writer.Write((byte)(renderer ? renderer.PaintType : PaintPowerType.Bounce));
            writer.Write(renderer ? renderer.IsosurfaceBoxWidth : 8f);
            writer.Write(renderer ? renderer.SurfaceLayer : 4);
            writer.Write(renderer && renderer.UseScreenCapture);
            writer.Write(renderer && renderer.UseBlobulator);
            writer.Write(renderer && renderer.CullOutOfViewParticles);
            writer.Write(renderer ? renderer.DrawDistanceFromEye : 0f);
            writer.Write(renderer && renderer.AllowTwoPasses);
            writer.Write(renderer ? renderer.ScreenCaptureResolutionScale : 1f);
            blobParticleScratch.Clear();
            if (renderer) renderer.CopyParticles(blobParticleScratch);
            int count = Mathf.Min(blobParticleScratch.Count, Ep3BlobSimulation.MaxNetworkParticles);
            writer.Write((ushort)count);
            for (int i = 0; i < count; i++)
            {
                WriteBlobVector(writer, blobParticleScratch[i].Position);
                writer.Write(blobParticleScratch[i].RadiusScale);
            }
            blobPortalScratch.Clear();
            if (renderer) renderer.CopyPortals(blobPortalScratch);
            writer.Write((byte)blobPortalScratch.Count);
            foreach (var portal in blobPortalScratch)
            {
                writer.Write(portal.M00); writer.Write(portal.M01); writer.Write(portal.M02); writer.Write(portal.M03);
                writer.Write(portal.M10); writer.Write(portal.M11); writer.Write(portal.M12); writer.Write(portal.M13);
                writer.Write(portal.M20); writer.Write(portal.M21); writer.Write(portal.M22); writer.Write(portal.M23);
            }
        }

        static void ApplyBlobFrame(string sender, string id, long sequence, string payload)
        {
            string key = sender + ":" + id;
            if (deletedBlobs.Contains(key) || remoteBlobs.TryGetValue(key, out var existing) && existing && sequence <= existing.Sequence) return;
            byte[] bytes = Convert.FromBase64String(payload);
            if (bytes.Length > MaxBlobPacket * 3 / 4) return;
            var frame = BlobFrame.Decode(bytes);
            if (frame == null || existing && existing.Kind != frame.Kind) return;
            if (!existing)
            {
                foreach (var pair in SpawnedObjectAndIDs)
                {
                    if (!pair.Key || pair.Value != id) continue;
                    var network = pair.Key.GetComponent<NetworkedObject>();
                    if (!network || CurrentObjectOwner(pair.Key, network) != sender) return;
                    existing = pair.Key.GetComponent<BlobulatorNetworkObject>();
                    if (existing) BlobOwnershipChanged(pair.Key, sender, false);
                    break;
                }
            }
            if (!existing)
            {
                if (remoteBlobs.Count >= MaxBlobEntities) return;
                GameObject root = null;
                replayingBlob++;
                try
                {
                    root = SpawnReplica(() => frame.Kind switch
                    {
                        1 => gpInst.SpawnGelSprayer(frame.Position, frame.Rotation, frame.PaintType),
                        2 => gpInst.SpawnGelEraser(frame.Position, frame.Rotation),
                        3 => gpInst.SpawnEp3Blob(frame.Position, frame.Rotation).gameObject,
                        _ => BlobulatorSystem.CreatePaintBlob(frame.PaintType).gameObject
                    });
                    if (!root) return;
                    existing = root.AddComponent<BlobulatorNetworkObject>();
                    existing.Local = false;
                    existing.Kind = frame.Kind;
                    existing.Id = id;
                    existing.Owner = sender;
                    existing.Room = weaponRoom;
                    existing.Scene = ObjectSceneKey();
                    remoteBlobs[key] = existing;
                    RegisterRemoteObject(root, id);
                    var ownership = root.GetComponent<NetworkedObject>();
                    ownership.OwnerId = sender;
                    ownership.PublishedRoom = weaponRoom;
                    ownership.SceneKey = existing.Scene;
                    foreach (var body in root.GetComponentsInChildren<Rigidbody>()) body.isKinematic = true;
                }
                finally { replayingBlob--; }
            }
            existing.Sequence = sequence;
            frame.Apply(existing);
        }

        sealed class BlobFrame
        {
            internal byte Kind;
            internal Vector3 Position, Scale, Offset, Direction, Velocity;
            internal Quaternion Rotation;
            internal bool Active, Enabled, RendererActive, Capture, UseBlobulator, Frozen, CullParticles, TwoPasses;
            internal PaintPowerType PaintType;
            internal float[] Settings;
            internal int Maximum, Layer;
            internal float BoxWidth, Health, DrawDistance, CaptureScale;
            internal byte[] Simulation, Airborne;
            internal readonly List<PaintBlobRenderer.Particle> Particles = new();
            internal readonly List<BlobPortalMatrix> Portals = new();

            internal static BlobFrame Decode(byte[] bytes)
            {
                using var stream = new MemoryStream(bytes, false);
                using var reader = new BinaryReader(stream);
                if (reader.ReadByte() != 2) return null;
                var frame = new BlobFrame { Kind = reader.ReadByte(), Position = ReadBlobVector(reader) };
                if (frame.Kind > 3) return null;
                frame.Rotation = new Quaternion(ReadBlobFloat(reader), ReadBlobFloat(reader), ReadBlobFloat(reader), ReadBlobFloat(reader));
                float norm = Quaternion.Dot(frame.Rotation, frame.Rotation);
                if (norm is < .9f or > 1.1f) return null;
                frame.Scale = ReadBlobVector(reader);
                if (Mathf.Abs(frame.Scale.x) < .00001f || Mathf.Abs(frame.Scale.y) < .00001f || Mathf.Abs(frame.Scale.z) < .00001f) return null;
                frame.Active = reader.ReadBoolean();
                frame.Frozen = reader.ReadBoolean();
                frame.Velocity = ReadBlobVector(reader);
                if (frame.Kind == 1)
                {
                    frame.Enabled = reader.ReadBoolean();
                    frame.PaintType = (PaintPowerType)reader.ReadByte();
                    frame.Settings = new float[7];
                    for (int i = 0; i < 7; i++) frame.Settings[i] = ReadBlobFloat(reader);
                    frame.Maximum = reader.ReadInt32();
                    if (frame.Maximum is < 0 or > 1024) return null;
                    frame.Offset = ReadBlobVector(reader); frame.Direction = ReadBlobVector(reader);
                }
                else if (frame.Kind == 2)
                {
                    frame.Enabled = reader.ReadBoolean();
                    frame.Settings = new[] { ReadBlobFloat(reader), ReadBlobFloat(reader) };
                    frame.Offset = ReadBlobVector(reader);
                }
                else if (frame.Kind == 3)
                {
                    frame.Health = ReadBlobFloat(reader);
                    int count = reader.ReadInt32();
                    if (count < 0 || count > 512 * 1024 || stream.Length - stream.Position != count) return null;
                    frame.Simulation = reader.ReadBytes(count);
                }
                if (frame.Kind is 0 or 1)
                {
                    frame.RendererActive = reader.ReadBoolean();
                    frame.PaintType = (PaintPowerType)reader.ReadByte();
                    frame.BoxWidth = ReadBlobFloat(reader);
                    frame.Layer = reader.ReadInt32();
                    frame.Capture = reader.ReadBoolean(); frame.UseBlobulator = reader.ReadBoolean();
                    frame.CullParticles = reader.ReadBoolean(); frame.DrawDistance = ReadBlobFloat(reader);
                    frame.TwoPasses = reader.ReadBoolean(); frame.CaptureScale = ReadBlobFloat(reader);
                    int count = reader.ReadUInt16();
                    if ((byte)frame.PaintType > 3 || frame.BoxWidth is <= 0f or > 256f || frame.Layer is < 0 or > 31 ||
                        count > Ep3BlobSimulation.MaxNetworkParticles || frame.DrawDistance is < 0f or > 1e6f ||
                        frame.CaptureScale is < .25f or > 1f) return null;
                    for (int i = 0; i < count; i++)
                    {
                        Vector3 point = ReadBlobVector(reader);
                        float radius = ReadBlobFloat(reader);
                        if (radius is < 0f or > 100f) return null;
                        frame.Particles.Add(new PaintBlobRenderer.Particle(point, radius));
                    }
                    int portalCount = reader.ReadByte();
                    if (portalCount > BlobulatorDefines.MAX_NUMBER_OF_EXCLUSION_MATRICES) return null;
                    for (int i = 0; i < portalCount; i++)
                    {
                        var portal = new BlobPortalMatrix
                        {
                            M00 = ReadBlobFloat(reader), M01 = ReadBlobFloat(reader), M02 = ReadBlobFloat(reader), M03 = ReadBlobFloat(reader),
                            M10 = ReadBlobFloat(reader), M11 = ReadBlobFloat(reader), M12 = ReadBlobFloat(reader), M13 = ReadBlobFloat(reader),
                            M20 = ReadBlobFloat(reader), M21 = ReadBlobFloat(reader), M22 = ReadBlobFloat(reader), M23 = ReadBlobFloat(reader)
                        };
                        Vector3 forward = new Vector3(portal.M00, portal.M10, portal.M20);
                        Vector3 left = new Vector3(portal.M01, portal.M11, portal.M21);
                        Vector3 up = new Vector3(portal.M02, portal.M12, portal.M22);
                        Vector3 position = new Vector3(portal.M03, portal.M13, portal.M23);
                        if (Mathf.Abs(forward.sqrMagnitude - 1f) > .01f || Mathf.Abs(left.sqrMagnitude - 1f) > .01f ||
                            Mathf.Abs(up.sqrMagnitude - 1f) > .01f || Mathf.Abs(Vector3.Dot(forward, left)) > .01f ||
                            Mathf.Abs(Vector3.Dot(forward, up)) > .01f || Mathf.Abs(Vector3.Dot(left, up)) > .01f ||
                            position.sqrMagnitude > 1e16f) return null;
                        frame.Portals.Add(portal);
                    }
                    if (frame.Kind == 1)
                    {
                        int size = reader.ReadInt32();
                        if (size < 0 || size > 64 * 1024 || stream.Length - stream.Position != size) return null;
                        frame.Airborne = reader.ReadBytes(size);
                    }
                }
                return stream.Position == stream.Length ? frame : null;
            }

            internal void Apply(BlobulatorNetworkObject view)
            {
                view.transform.SetPositionAndRotation(Position, Rotation);
                view.transform.localScale = Scale;
                if (Kind is 1 or 2)
                {
                    var sync = SyncOf(view.gameObject);
                    if (sync && sync.Body) sync.SetTarget(Position, Rotation, Velocity, Frozen);
                }
                if (Kind == 3)
                {
                    var npc = view.GetComponent<Ep3Blob>();
                    if (npc && Health >= 0f) npc.SetHealth(Health);
                    view.GetComponent<Ep3BlobSimulation>().ApplyNetworkState(Simulation);
                }
                else if (Kind == 2)
                {
                    var eraser = view.GetComponent<GelEraser>();
                    eraser.RemotePlayback = true;
                    eraser.EraseRadius = Settings[0]; eraser.EraseInterval = Settings[1]; eraser.EraseOffset = Offset;
                    eraser.enabled = Enabled;
                }
                else
                {
                    PaintBlobRenderer renderer;
                    if (Kind == 1)
                    {
                        var sprayer = view.GetComponent<GelSprayer>();
                        sprayer.RemotePlayback = true;
                        sprayer.GelType = PaintType;
                        sprayer.SprayRate = Settings[0]; sprayer.SprayRadiusScale = Settings[1]; sprayer.MuzzleSpeed = Settings[2];
                        sprayer.SprayCone = Settings[3]; sprayer.Gravity = Settings[4]; sprayer.AirLifetime = Settings[5];
                        sprayer.SplashSeconds = Settings[6]; sprayer.MaxAirborne = Maximum;
                        sprayer.SprayOffset = Offset; sprayer.SprayDirection = Direction; sprayer.enabled = Enabled;
                        sprayer.ApplyNetworkState(Airborne);
                        renderer = sprayer.Renderer;
                    }
                    else renderer = view.GetComponent<PaintBlobRenderer>();
                    renderer.PaintDecals = false;
                    renderer.SinkIntoSurfaces = false;
                    renderer.PaintType = PaintType;
                    renderer.IsosurfaceBoxWidth = BoxWidth;
                    renderer.SurfaceLayer = Layer;
                    renderer.UseScreenCapture = Capture;
                    renderer.UseBlobulator = UseBlobulator;
                    renderer.CullOutOfViewParticles = CullParticles;
                    renderer.DrawDistanceFromEye = DrawDistance;
                    renderer.AllowTwoPasses = TwoPasses;
                    renderer.ScreenCaptureResolutionScale = CaptureScale;
                    renderer.SetParticles(Particles);
                    renderer.SetPortals(Portals);
                    renderer.enabled = RendererActive && Active;
                }
                view.gameObject.SetActive(Active);
            }
        }

        static void WriteBlobVector(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x); writer.Write(value.y); writer.Write(value.z);
        }
        static Vector3 ReadBlobVector(BinaryReader reader)
        {
            var result = new Vector3(ReadBlobFloat(reader), ReadBlobFloat(reader), ReadBlobFloat(reader));
            if (result.sqrMagnitude > 1e12f) throw new InvalidDataException();
            return result;
        }
        static float ReadBlobFloat(BinaryReader reader)
        {
            float value = reader.ReadSingle();
            if (!float.IsFinite(value)) throw new InvalidDataException();
            return value;
        }

        sealed class BlobPaintEvent
        {
            internal string Author, Scene, ReceiverScene, ReceiverObject, ReceiverPath;
            internal long Sequence;
            internal int Collider;
            internal Vector3 Point, Normal;
            internal float Diameter, Lifetime;
            internal Color32 Color;
            internal bool Erase;
            internal string Key => Author + ":" + Sequence;
        }

        static void PublishBlobPaint(Collider receiver, Vector3 point, Vector3 normal, float diameter, Color32 tint, float lifetime) =>
            PublishBlobPaintEvent(receiver, point, normal, diameter, tint, lifetime, false);
        static void PublishBlobErase(Collider receiver, Vector3 point, float radius) =>
            PublishBlobPaintEvent(receiver, point, Vector3.up, radius * 2f, default, 0f, true);

        static void PublishBlobPaintEvent(Collider receiver, Vector3 point, Vector3 normal, float diameter, Color32 tint, float lifetime, bool erase)
        {
            if (replayingBlob != 0 || !BlobTransportReady || !receiver) return;
            var network = receiver.GetComponentInParent<NetworkedObject>();
            Transform basis = network ? network.transform : null;
            string objectId = network && SpawnedObjectAndIDs.TryGetValue(network.gameObject, out var knownId) ? knownId : "";
            if (basis && string.IsNullOrEmpty(objectId)) return;
            var paint = new BlobPaintEvent
            {
                Author = LocalNetworkId, Sequence = ++blobEventSequence, Scene = ObjectSceneKey(), ReceiverObject = objectId,
                ReceiverScene = receiver.gameObject.scene.name,
                ReceiverPath = BlobTransformPath(receiver.transform, basis), Collider = Array.IndexOf(receiver.GetComponents<Collider>(), receiver),
                Point = receiver.transform.InverseTransformPoint(point), Normal = receiver.transform.InverseTransformDirection(normal),
                Diameter = diameter, Lifetime = lifetime, Color = tint, Erase = erase
            };
            RememberBlobPaint(paint);
            SendBlobPacket("paint", "", paint.Sequence, Convert.ToBase64String(EncodePaint(paint)));
        }

        static void RememberBlobPaint(BlobPaintEvent paint)
        {
            if (!seenPaintEvents.Add(paint.Key)) return;
            paintHistory.Add(paint);
            if (paintHistory.Count > MaxPaintHistory)
            {
                seenPaintEvents.Remove(paintHistory[0].Key);
                paintHistory.RemoveAt(0);
            }
        }

        static byte[] EncodePaint(BlobPaintEvent paint)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(paint.Author); writer.Write(paint.Sequence); writer.Write(paint.Scene); writer.Write(paint.ReceiverScene);
            writer.Write(paint.ReceiverObject); writer.Write(paint.ReceiverPath); writer.Write(paint.Collider);
            WriteBlobVector(writer, paint.Point); WriteBlobVector(writer, paint.Normal);
            writer.Write(paint.Diameter); writer.Write(paint.Lifetime);
            writer.Write(paint.Color.r); writer.Write(paint.Color.g); writer.Write(paint.Color.b); writer.Write(paint.Color.a);
            writer.Write(paint.Erase);
            return stream.ToArray();
        }

        static void ReceiveBlobPaint(string sender, string payload, bool history)
        {
            byte[] bytes = Convert.FromBase64String(payload);
            if (bytes.Length > 8192) return;
            using var stream = new MemoryStream(bytes, false);
            using var reader = new BinaryReader(stream);
            var paint = new BlobPaintEvent
            {
                Author = reader.ReadString(), Sequence = reader.ReadInt64(), Scene = reader.ReadString(),
                ReceiverScene = reader.ReadString(),
                ReceiverObject = reader.ReadString(), ReceiverPath = reader.ReadString(), Collider = reader.ReadInt32(),
                Point = ReadBlobVector(reader), Normal = ReadBlobVector(reader), Diameter = ReadBlobFloat(reader), Lifetime = ReadBlobFloat(reader),
                Color = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte()), Erase = reader.ReadBoolean()
            };
            if (stream.Position != stream.Length || paint.Scene != ObjectSceneKey() || paint.Author.Length is < 1 or > 128 ||
                !history && paint.Author != sender || paint.Sequence <= 0 || paint.ReceiverPath.Length > 4096 ||
                paint.ReceiverScene.Length > 256 ||
                paint.Collider is < 0 or > 31 || paint.Diameter is <= 0f or > 64f || paint.Normal.sqrMagnitude < .0001f ||
                paint.ReceiverObject.Length > 128 || seenPaintEvents.Contains(paint.Key)) return;
            RememberBlobPaint(paint);
            if (!TryApplyBlobPaint(paint) && pendingBlobPaint.Count < 8192)
                pendingBlobPaint.Enqueue((sender, paint, Time.unscaledTime + 20f));
        }

        static bool TryApplyBlobPaint(BlobPaintEvent paint)
        {
            Transform basis = null;
            if (!string.IsNullOrEmpty(paint.ReceiverObject))
            {
                foreach (var pair in SpawnedObjectAndIDs)
                    if (pair.Key && pair.Value == paint.ReceiverObject) { basis = pair.Key.transform; break; }
                if (!basis) return false;
            }
            Transform target = ResolveBlobTransform(paint.ReceiverPath, basis, paint.ReceiverScene);
            if (!target) return false;
            var colliders = target.GetComponents<Collider>();
            if (paint.Collider >= colliders.Length) return false;
            var receiver = colliders[paint.Collider];
            Vector3 point = target.TransformPoint(paint.Point), normal = target.TransformDirection(paint.Normal).normalized;
            replayingBlob++;
            try
            {
                return paint.Erase
                    ? PaintMapSystem.Paint(receiver, point, paint.Diameter * .5f, default, true)
                    : DecalSystem.ProjectPaint(receiver, point, normal, paint.Diameter, paint.Color, paint.Lifetime);
            }
            finally { replayingBlob--; }
        }

        static string BlobTransformPath(Transform node, Transform basis)
        {
            var path = new List<string>();
            for (var current = node; current && current != basis; current = current.parent)
                path.Add(Uri.EscapeDataString(current.name) + "~" + current.GetSiblingIndex());
            path.Reverse();
            return string.Join("/", path);
        }

        static Transform ResolveBlobTransform(string path, Transform basis, string sceneName)
        {
            if (path.Length == 0) return basis;
            Transform current = basis;
            foreach (string segment in path.Split('/'))
            {
                int separator = segment.LastIndexOf('~');
                if (separator < 0 || !int.TryParse(segment[(separator + 1)..], out int sibling) || sibling < 0) return null;
                string name = Uri.UnescapeDataString(segment[..separator]);
                IEnumerable<Transform> children;
                if (current) children = Enumerable.Range(0, current.childCount).Select(current.GetChild);
                else
                {
                    var scene = SceneManager.GetSceneByName(sceneName);
                    if (scene.IsValid() && scene.isLoaded) children = scene.GetRootGameObjects().Select(root => root.transform);
                    else children = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                        .Where(root => root.parent == null && root.gameObject.scene.name == sceneName);
                }
                var matches = children.Where(child => child.name == name).ToArray();
                current = matches.FirstOrDefault(child => child.GetSiblingIndex() == sibling) ?? (matches.Length == 1 ? matches[0] : null);
                if (!current) return null;
            }
            return current;
        }
    }

    public sealed class BlobulatorNetworkObject : MonoBehaviour
    {
        internal string Id, Owner, Room, Scene;
        internal bool Local, Published;
        internal byte Kind;
        internal long Sequence;
        void OnDestroy() => PhysNetworking.BlobObjectDestroyed(this);
    }
}
