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

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace GPhys.Types.Campaign
{
    [Serializable]
    public class NavMeshData
    {
        public Vector3[] points;
        public int[][] neighbors;
    }

    public class CampaignNavigation : MonoBehaviour
    {
        public LayerMask walkableLayers;
        public float maxSlope = 45f;
        public float maxStepHeight = 0.5f;
        public float neighborDistance = 1f;
        public string savePath = "RuntimeNavMesh.json";

        private Dictionary<Vector3, List<Vector3>> graph = new Dictionary<Vector3, List<Vector3>>();
        private List<Vector3> points = new List<Vector3>();

        public void Init()
        {
            StartCoroutine(LoadNavMesh());
        }

        public async void BakeNavMeshAsync()
        {
            points.Clear();
            graph.Clear();

            List<Collider> colliders = new List<Collider>(FindObjectsOfType<Collider>());
            NavMeshData data = await Task.Run(() => BakeNavMesh(colliders));

            points = new List<Vector3>(data.points);
            for (int i = 0; i < points.Count; i++)
            {
                graph[points[i]] = new List<Vector3>();
                foreach (int idx in data.neighbors[i])
                {
                    graph[points[i]].Add(points[idx]);
                }
            }

            SaveNavMesh(data);
            Debug.Log($"NavMesh baked with {points.Count} points.");
        }

        private NavMeshData BakeNavMesh(List<Collider> colliders)
        {
            List<Vector3> bakedPoints = new List<Vector3>();
            List<List<int>> bakedNeighbors = new List<List<int>>();

            foreach (var col in colliders)
            {
                if ((walkableLayers.value & (1 << col.gameObject.layer)) == 0)
                    continue;

                Mesh mesh = GetColliderMesh(col);
                if (mesh == null)
                    continue;

                foreach (var tri in GetTriangles(mesh, col.transform))
                {
                    if (Vector3.Angle(Vector3.up, tri.normal) <= maxSlope)
                    {
                        bakedPoints.Add(tri.center);
                        bakedNeighbors.Add(new List<int>());
                    }
                }
            }

            for (int i = 0; i < bakedPoints.Count; i++)
            {
                for (int j = i + 1; j < bakedPoints.Count; j++)
                {
                    if (Vector3.Distance(bakedPoints[i], bakedPoints[j]) <= neighborDistance)
                    {
                        float heightDiff = Mathf.Abs(bakedPoints[i].y - bakedPoints[j].y);
                        if (heightDiff <= maxStepHeight)
                        {
                            bakedNeighbors[i].Add(j);
                            bakedNeighbors[j].Add(i);
                        }
                    }
                }
            }

            NavMeshData data = new NavMeshData();
            data.points = bakedPoints.ToArray();
            data.neighbors = new int[bakedNeighbors.Count][];
            for (int i = 0; i < bakedNeighbors.Count; i++)
            {
                data.neighbors[i] = bakedNeighbors[i].ToArray();
            }

            return data;
        }

        private Mesh GetColliderMesh(Collider col)
        {
            if (col is MeshCollider mc)
                return mc.sharedMesh;
            if (col is BoxCollider bc)
            {
                Mesh m = new Mesh();
                Vector3 s = bc.size * 0.5f;
                m.vertices = new Vector3[]
                {
                    new Vector3(-s.x, 0, -s.z),
                    new Vector3(s.x, 0, -s.z),
                    new Vector3(s.x, 0, s.z),
                    new Vector3(-s.x, 0, s.z),
                };
                m.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
                return m;
            }
            return null;
        }

        private IEnumerable<(Vector3 center, Vector3 normal)> GetTriangles(Mesh mesh, Transform t)
        {
            var verts = mesh.vertices;
            var tris = mesh.triangles;

            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 v0 = t.TransformPoint(verts[tris[i]]);
                Vector3 v1 = t.TransformPoint(verts[tris[i + 1]]);
                Vector3 v2 = t.TransformPoint(verts[tris[i + 2]]);
                Vector3 normal = Vector3.Cross(v1 - v0, v2 - v0).normalized;
                Vector3 center = (v0 + v1 + v2) / 3f;
                yield return (center, normal);
            }
        }

        private void SaveNavMesh(NavMeshData data)
        {
            string json = JsonUtility.ToJson(data);
            File.WriteAllText(savePath, json);
        }

        private IEnumerator<UnityWebRequestAsyncOperation> LoadNavMesh()
        {
            string url = "https://quantumleapstudios.org/gt_bundles/gonarchslairnvmesh.json";
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"Failed to load NavMesh: {request.error}");
                    yield break;
                }

                string json = request.downloadHandler.text;
                NavMeshData data = JsonUtility.FromJson<NavMeshData>(json);

                points = new List<Vector3>(data.points);
                graph.Clear();

                for (int i = 0; i < points.Count; i++)
                {
                    graph[points[i]] = new List<Vector3>();
                    foreach (int idx in data.neighbors[i])
                    {
                        graph[points[i]].Add(points[idx]);
                    }
                }

                Debug.Log($"NavMesh loaded with {points.Count} points.");
            }
        }

        public List<Vector3> FindPath(Vector3 start, Vector3 end)
        {
            if (points.Count == 0)
                return null;

            Vector3 startNode = FindClosestPoint(start);
            Vector3 endNode = FindClosestPoint(end);

            if (startNode == endNode)
                return new List<Vector3> { startNode };

            var openSet = new PriorityQueue<Vector3>();
            var closedSet = new HashSet<Vector3>();
            var cameFrom = new Dictionary<Vector3, Vector3>();
            var gScore = new Dictionary<Vector3, float>();
            var fScore = new Dictionary<Vector3, float>();

            foreach (var p in points)
            {
                gScore[p] = float.PositiveInfinity;
                fScore[p] = float.PositiveInfinity;
            }

            gScore[startNode] = 0;
            fScore[startNode] = Heuristic(startNode, endNode);
            openSet.Enqueue(startNode, fScore[startNode]);

            while (openSet.Count > 0)
            {
                Vector3 current = openSet.Dequeue();

                if (current == endNode)
                    return ReconstructPath(cameFrom, current);

                closedSet.Add(current);

                if (!graph.ContainsKey(current))
                    continue;

                foreach (var neighbor in graph[current])
                {
                    if (closedSet.Contains(neighbor))
                        continue;

                    float tentativeGScore = gScore[current] + Vector3.Distance(current, neighbor);

                    if (!openSet.Contains(neighbor))
                        openSet.Enqueue(neighbor, float.PositiveInfinity);

                    if (tentativeGScore < gScore[neighbor])
                    {
                        cameFrom[neighbor] = current;
                        gScore[neighbor] = tentativeGScore;
                        fScore[neighbor] = tentativeGScore + Heuristic(neighbor, endNode);
                        openSet.UpdatePriority(neighbor, fScore[neighbor]);
                    }
                }
            }

            return null;
        }

        private float Heuristic(Vector3 a, Vector3 b)
        {
            float distance = Vector3.Distance(a, b);
            float heightDiff = Mathf.Abs(a.y - b.y);
            return distance + heightDiff * 0.1f;
        }

        private Vector3 FindClosestPoint(Vector3 pos)
        {
            if (points.Count == 0)
                return Vector3.zero;

            Vector3 closest = points[0];
            float minDist = Vector3.Distance(pos, closest);

            foreach (var p in points)
            {
                float d = Vector3.Distance(pos, p);
                if (d < minDist)
                {
                    minDist = d;
                    closest = p;
                }
            }
            return closest;
        }

        private List<Vector3> ReconstructPath(
            Dictionary<Vector3, Vector3> cameFrom,
            Vector3 current
        )
        {
            List<Vector3> path = new List<Vector3> { current };
            while (cameFrom.ContainsKey(current))
            {
                current = cameFrom[current];
                path.Add(current);
            }
            path.Reverse();
            return path;
        }
    }

    public class PriorityQueue<T>
    {
        private List<(T item, float priority)> elements = new List<(T, float)>();

        public int Count => elements.Count;

        public void Enqueue(T item, float priority)
        {
            elements.Add((item, priority));
            HeapifyUp(elements.Count - 1);
        }

        public T Dequeue()
        {
            if (elements.Count == 0)
                throw new InvalidOperationException("Queue is empty");

            T result = elements[0].item;
            elements[0] = elements[elements.Count - 1];
            elements.RemoveAt(elements.Count - 1);

            if (elements.Count > 0)
                HeapifyDown(0);

            return result;
        }

        public bool Contains(T item)
        {
            foreach (var e in elements)
                if (EqualityComparer<T>.Default.Equals(e.item, item))
                    return true;
            return false;
        }

        public void UpdatePriority(T item, float newPriority)
        {
            for (int i = 0; i < elements.Count; i++)
            {
                if (EqualityComparer<T>.Default.Equals(elements[i].item, item))
                {
                    float oldPriority = elements[i].priority;
                    elements[i] = (item, newPriority);

                    if (newPriority < oldPriority)
                        HeapifyUp(i);
                    else
                        HeapifyDown(i);
                    break;
                }
            }
        }

        private void HeapifyUp(int index)
        {
            while (index > 0)
            {
                int parentIndex = (index - 1) / 2;
                if (elements[index].priority >= elements[parentIndex].priority)
                    break;

                Swap(index, parentIndex);
                index = parentIndex;
            }
        }

        private void HeapifyDown(int index)
        {
            while (true)
            {
                int smallest = index;
                int leftChild = 2 * index + 1;
                int rightChild = 2 * index + 2;

                if (
                    leftChild < elements.Count
                    && elements[leftChild].priority < elements[smallest].priority
                )
                    smallest = leftChild;

                if (
                    rightChild < elements.Count
                    && elements[rightChild].priority < elements[smallest].priority
                )
                    smallest = rightChild;

                if (smallest == index)
                    break;

                Swap(index, smallest);
                index = smallest;
            }
        }

        private void Swap(int i, int j)
        {
            var temp = elements[i];
            elements[i] = elements[j];
            elements[j] = temp;
        }
    }
}
