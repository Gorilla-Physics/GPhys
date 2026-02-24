// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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

using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    public static class GPBDecal
    {
        public static Material BloodMaterial;
        public static float MaxDecalSize = 0.5f;
        public static int MaxDecals = 300;
        public static LayerMask AffectedLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

        private static readonly Queue<GameObject> DecalPool = new Queue<GameObject>();
        private static readonly Queue<Mesh> MeshPool = new Queue<Mesh>();
        private static readonly Collider[] ColliderBuffer = new Collider[64];

        private static readonly List<Vector3> SharedVerts = new List<Vector3>(1024);
        private static readonly List<int> SharedTris = new List<int>(2048);
        private static readonly List<Vector2> SharedUVs = new List<Vector2>(1024);

        public static void SpawnBloodDecal(Vector3 position, Vector3 normal)
        {
            if (BloodMaterial == null) return;

            Quaternion rotation = Quaternion.LookRotation(normal);
            Vector3 halfExtents = Vector3.one * (MaxDecalSize * 0.5f);
            int hits = Physics.OverlapBoxNonAlloc(position, halfExtents, ColliderBuffer, rotation, AffectedLayers);

            SharedVerts.Clear();
            SharedTris.Clear();
            SharedUVs.Clear();

            Matrix4x4 worldToDecal = Matrix4x4.TRS(position, rotation, Vector3.one).inverse;
            int vertexOffset = 0;

            for (int i = 0; i < hits; i++)
            {
                Collider col = ColliderBuffer[i];
                if (!col.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
                {
                    int grid = 12;
                    float step = MaxDecalSize / (grid - 1);
                    Vector3 decalRight = rotation * Vector3.right;
                    Vector3 decalUp = rotation * Vector3.up;
                    Vector3 decalOrigin = position - decalRight * (MaxDecalSize * 0.5f) - decalUp * (MaxDecalSize * 0.5f);

                    Vector3[,] gridPoints = new Vector3[grid, grid];
                    bool[,] valid = new bool[grid, grid];

                    for (int x = 0; x < grid; x++)
                    {
                        for (int y = 0; y < grid; y++)
                        {
                            Vector3 offset = decalRight * (x * step) + decalUp * (y * step);
                            Vector3 rayOrigin = decalOrigin + offset + normal * 0.05f;
                            Ray ray = new Ray(rayOrigin, -normal);
                            if (col.Raycast(ray, out RaycastHit hit, MaxDecalSize * 1.2f))
                            {
                                Vector3 local = worldToDecal.MultiplyPoint3x4(hit.point);
                                if (InBounds(local))
                                {
                                    gridPoints[x, y] = local;
                                    valid[x, y] = true;
                                }
                            }
                        }
                    }

                    for (int x = 0; x < grid - 1; x++)
                    {
                        for (int y = 0; y < grid - 1; y++)
                        {
                            if (valid[x, y] && valid[x + 1, y] && valid[x, y + 1])
                            {
                                Vector3 v0 = gridPoints[x, y];
                                Vector3 v1 = gridPoints[x + 1, y];
                                Vector3 v2 = gridPoints[x, y + 1];

                                SharedVerts.Add(v0);
                                SharedVerts.Add(v1);
                                SharedVerts.Add(v2);

                                SharedTris.Add(vertexOffset);
                                SharedTris.Add(vertexOffset + 1);
                                SharedTris.Add(vertexOffset + 2);

                                SharedUVs.Add(new Vector2(v0.x + 0.5f, v0.y + 0.5f));
                                SharedUVs.Add(new Vector2(v1.x + 0.5f, v1.y + 0.5f));
                                SharedUVs.Add(new Vector2(v2.x + 0.5f, v2.y + 0.5f));

                                vertexOffset += 3;
                            }
                            if (valid[x + 1, y] && valid[x + 1, y + 1] && valid[x, y + 1])
                            {
                                Vector3 v0 = gridPoints[x + 1, y];
                                Vector3 v1 = gridPoints[x + 1, y + 1];
                                Vector3 v2 = gridPoints[x, y + 1];

                                SharedVerts.Add(v0);
                                SharedVerts.Add(v1);
                                SharedVerts.Add(v2);

                                SharedTris.Add(vertexOffset);
                                SharedTris.Add(vertexOffset + 1);
                                SharedTris.Add(vertexOffset + 2);

                                SharedUVs.Add(new Vector2(v0.x + 0.5f, v0.y + 0.5f));
                                SharedUVs.Add(new Vector2(v1.x + 0.5f, v1.y + 0.5f));
                                SharedUVs.Add(new Vector2(v2.x + 0.5f, v2.y + 0.5f));

                                vertexOffset += 3;
                            }
                        }
                    }
                }
                else
                {
                    Mesh mesh = filter.sharedMesh;
                    Transform meshTransform = filter.transform;
                    Vector3[] meshVerts = mesh.vertices;
                    int[] meshTris = mesh.triangles;

                    for (int t = 0; t < meshTris.Length; t += 3)
                    {
                        Vector3 v0 = meshTransform.TransformPoint(meshVerts[meshTris[t + 0]]);
                        Vector3 v1 = meshTransform.TransformPoint(meshVerts[meshTris[t + 1]]);
                        Vector3 v2 = meshTransform.TransformPoint(meshVerts[meshTris[t + 2]]);

                        v0 = worldToDecal.MultiplyPoint3x4(v0);
                        v1 = worldToDecal.MultiplyPoint3x4(v1);
                        v2 = worldToDecal.MultiplyPoint3x4(v2);

                        if (!InBounds(v0) && !InBounds(v1) && !InBounds(v2)) continue;

                        SharedVerts.Add(v0);
                        SharedVerts.Add(v1);
                        SharedVerts.Add(v2);

                        SharedTris.Add(vertexOffset);
                        SharedTris.Add(vertexOffset + 1);
                        SharedTris.Add(vertexOffset + 2);

                        SharedUVs.Add(new Vector2(v0.x + 0.5f, v0.y + 0.5f));
                        SharedUVs.Add(new Vector2(v1.x + 0.5f, v1.y + 0.5f));
                        SharedUVs.Add(new Vector2(v2.x + 0.5f, v2.y + 0.5f));

                        vertexOffset += 3;
                    }
                }
            }

            if (SharedVerts.Count == 0 || SharedTris.Count == 0) return;

            var decalVerts = new List<Vector3>(SharedVerts);
            var decalUVs = new List<Vector2>(SharedUVs);
            var decalTris = new List<int>(SharedTris);

            while (decalUVs.Count < decalVerts.Count)
                decalUVs.Add(Vector2.zero);
            while (decalUVs.Count > decalVerts.Count)
                decalUVs.RemoveAt(decalUVs.Count - 1);

            GameObject decal;
            Mesh decalMesh;

            if (DecalPool.Count >= MaxDecals)
            {
                decal = DecalPool.Dequeue();
                decal.SetActive(true);
                var filter = decal.GetComponent<MeshFilter>();
                if (filter.mesh == null)
                {
                    decalMesh = MeshPool.Count > 0 ? MeshPool.Dequeue() : new Mesh();
                    filter.mesh = decalMesh;
                }
                else
                {
                    decalMesh = filter.mesh;
                    decalMesh.Clear();
                }
            }
            else
            {
                decal = new GameObject("BloodDecal", typeof(MeshFilter), typeof(MeshRenderer));
                decalMesh = MeshPool.Count > 0 ? MeshPool.Dequeue() : new Mesh();
                decal.GetComponent<MeshFilter>().mesh = decalMesh;
            }

            decal.transform.position = position;
            decal.transform.rotation = rotation;
            decal.transform.localScale = Vector3.one;

            decalMesh.SetVertices(decalVerts);
            decalMesh.SetTriangles(decalTris, 0);
            decalMesh.SetUVs(0, decalUVs);
            decalMesh.RecalculateBounds();

            decal.GetComponent<MeshRenderer>().material = BloodMaterial;

            decal.SetActive(false);
            DecalPool.Enqueue(decal);
            MeshPool.Enqueue(decalMesh);
        }

        public static void AutoBloodSplatter(Vector3 origin, float radius, int decalCount = 5)
        {
            Collider[] nearby = Physics.OverlapSphere(origin, radius, AffectedLayers, QueryTriggerInteraction.Ignore);
            int created = 0;

            foreach (var col in nearby)
            {
                if (created >= decalCount) break;

                RaycastHit hit;
                Vector3 dir = (col.bounds.center - origin).normalized;
                if (Physics.Raycast(origin, dir, out hit, radius, AffectedLayers))
                {
                    SpawnBloodDecal(hit.point, hit.normal);
                    created++;
                }
            }
        }

        private static bool InBounds(Vector3 localPos)
        {
            float half = MaxDecalSize * 0.5f;
            return Mathf.Abs(localPos.x) <= half &&
                   Mathf.Abs(localPos.y) <= half &&
                   Mathf.Abs(localPos.z) <= half;
        }
    }
}
