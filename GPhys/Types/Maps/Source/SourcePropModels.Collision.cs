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
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourcePropModels
    {
        internal const int SolidNone = 0, SolidBox = 2, SolidPhysics = 6;
        private const float MetersPerInch = .0254f;
        internal const string BoneHull = "bone hull";
        private readonly Dictionary<string, Mesh[]> hulls = new();
        private readonly Dictionary<Mesh, (string Bone, Matrix4x4 Pose)> hullBones = new();

        internal void AddCollision(GameObject obj, string name, Mesh render, int solid, bool boxFallback)
        {
            if (solid == SolidNone) return;
            if (solid != SolidBox)
            {
                var pieces = Hulls(name);
                if (pieces.Length > 0)
                {
                    foreach (var piece in pieces)
                    {
                        var collider = obj.AddComponent<MeshCollider>();
                        collider.sharedMesh = piece;
                        collider.convex = true;
                    }
                    return;
                }
                if (!boxFallback) return;
            }
            var box = obj.AddComponent<BoxCollider>();
            box.center = render.bounds.center;
            box.size = render.bounds.size;
        }

        // hangs each piece off the bone it came from, so an open door is open for your face too.
        internal void FollowBones(GameObject obj, SourceRig rig)
        {
            foreach (var old in obj.GetComponents<MeshCollider>())
            {
                if (!old.sharedMesh || !hullBones.TryGetValue(old.sharedMesh, out var home)) continue;
                var bone = Array.Find(rig.Bones, item => item.name.Equals(home.Bone, StringComparison.OrdinalIgnoreCase));
                if (!bone) continue;
                var local = SourceRigData.Convert(home.Pose).inverse;
                var part = new GameObject(BoneHull) { layer = obj.layer };
                part.transform.SetParent(bone, false);
                part.transform.SetLocalPositionAndRotation(local.GetColumn(3), local.rotation);
                var collider = part.AddComponent<MeshCollider>();
                collider.sharedMesh = old.sharedMesh;
                collider.convex = true;
                collider.isTrigger = old.isTrigger;
                collider.sharedMaterial = old.sharedMaterial;
                collider.enabled = old.enabled;
                if (obj.TryGetComponent<SourceCollision>(out var rule)) SourceCollision.Set(part, rule.Mask, rule.DebrisGroup);
                UnityEngine.Object.DestroyImmediate(old);
            }
        }

        private Mesh[] Hulls(string name)
        {
            if (hulls.TryGetValue(name, out var cached)) return cached;
            var result = Array.Empty<Mesh>();
            try
            {
                var phy = content.Read(name.Substring(0, name.Length - 4) + ".phy");
                if (phy != null) result = ReadPhy(phy, name);
            }
            catch (Exception error) when (error is IOException or ArgumentException or IndexOutOfRangeException)
            {
                Log.Chatty($"[Source] couldn't read collision for {name}: {error.Message}");
            }
            hulls[name] = result;
            return result;
        }

        private Mesh[] ReadPhy(byte[] phy, string name)
        {
            if (phy.Length < 16) return Array.Empty<Mesh>();
            int headerSize = Int(phy, 0), solidCount = Int(phy, 8);
            if (headerSize < 16 || solidCount <= 0 || solidCount > 128) return Array.Empty<Mesh>();
            var meshes = new List<Mesh>();
            int offset = headerSize;
            for (int solid = 0; solid < solidCount && offset + 4 <= phy.Length && Int(phy, offset) > 0; solid++) offset += 4 + Int(phy, offset);
            var bones = geometry.Surfaces.ReadSolids(name, phy, offset);
            var followers = BoneFollowers(name);
            // one solid sits on the entity. several, or a follower list, and every solid lives in its own bone's space.
            var worlds = solidCount > 1 || followers.Count > 0 ? BoneWorlds(name) : null;
            offset = headerSize;
            for (int solid = 0; solid < solidCount && offset + 4 <= phy.Length; solid++)
            {
                int size = Int(phy, offset);
                int body = offset + 4;
                int next = body + size;
                if (size <= 0 || next > phy.Length) break;
                int surface = body;
                if (Int(phy, body) == 0x59485056)
                {
                    if (Short(phy, body + 6) != 0) { offset = next; continue; }
                    surface = body + 28;
                }
                offset = next;
                string bone = bones.TryGetValue(solid, out string found) ? found : "";
                if (followers.Count > 0 && !followers.Exists(item => item.Equals(bone, StringComparison.OrdinalIgnoreCase))) continue;
                var pose = Matrix4x4.identity;
                bool posed = worlds != null && worlds.TryGetValue(bone, out pose);
                int first = meshes.Count;
                ReadCompactSurface(phy, surface, next, meshes, name, posed ? pose : Matrix4x4.identity);
                if (posed)
                    for (int i = first; i < meshes.Count; i++) hullBones[meshes[i]] = (bone, pose);
            }
            return meshes.ToArray();
        }

        private void ReadCompactSurface(byte[] phy, int surface, int end, List<Mesh> meshes, string name, Matrix4x4 pose)
        {
            if (surface + 48 > end) return;
            int treeRoot = surface + Int(phy, surface + 32);
            int stop = treeRoot > surface && treeRoot <= end ? treeRoot : end;
            int ledge = surface + 48, pointData = int.MaxValue;
            for (int guard = 0; ledge + 16 <= stop && ledge < pointData && guard < 4096; guard++)
            {
                int pointOffset = Int(phy, ledge);
                int triangles = Short(phy, ledge + 12);
                if (pointOffset <= 0 || triangles <= 0) break;
                int points = ledge + pointOffset;
                pointData = Math.Min(pointData, points);
                // ivp wraps every group in one big hull so it can skip it quickly. it isn't solid, it only looks like it is.
                bool wrapper = (Int(phy, ledge + 8) & 3) != 0;
                if (!wrapper && triangles > 0 && triangles < 4096 && ledge + 16 + triangles * 16 <= end)
                {
                    var vertices = new List<Vector3>();
                    var remap = new Dictionary<int, int>();
                    var indices = new List<int>(triangles * 3);
                    for (int t = 0; t < triangles; t++)
                    {
                        int tri = ledge + 16 + t * 16;
                        for (int e = 0; e < 3; e++)
                        {
                            int point = Int(phy, tri + 4 + e * 4) & 0xFFFF;
                            if (!remap.TryGetValue(point, out int index))
                            {
                                int at = points + point * 16;
                                if (at < 0 || at + 12 > phy.Length) return;
                                var ivp = new Vector3(Float(phy, at), Float(phy, at + 4), Float(phy, at + 8));
                                var source = new Vector3(ivp.x, ivp.z, -ivp.y) / MetersPerInch;
                                index = vertices.Count;
                                vertices.Add(SourceBsp.World(pose.MultiplyPoint3x4(source)));
                                remap.Add(point, index);
                            }
                            indices.Add(index);
                        }
                    }
                    if (vertices.Count >= 4)
                    {
                        var mesh = geometry.Own(new Mesh { name = name + " hull" });
                        mesh.SetVertices(vertices);
                        mesh.SetTriangles(indices, 0);
                        mesh.RecalculateBounds();
                        meshes.Add(mesh);
                    }
                }
                ledge += 16 + triangles * 16;
            }
        }
    }
}
