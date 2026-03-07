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

using GorillaLocomotion;
using GPhys.Types.Priority_Queue;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using Color = UnityEngine.Color;

namespace GPhys.Types
{
    public class PathFinder : Singleton<PathFinder>
    {
        public class PathNode
        {
            public enum NodeType
            {
                Ground,
                Air,
                Climb,
                Zipline,
                Other
            }
            public Vector3 Position;
            public NodeType Type;
        }

        public class PathFinderAgent : MonoBehaviour
        {
            public PathNode.NodeType PreferredNodeType = PathNode.NodeType.Ground;
            public PathNode.NodeType[] AllowedNodeTypes = new[] { PathNode.NodeType.Ground};

            // sticks onto nodes and stuff like a navmeshagent 


        }

        public class BestPathResult
        {
            public List<PathNode> Path;
            public float TotalCost;
        }

        private const string FileHeader = "GPNF";
        private const int FileVersion = 1;

        public string myCocksName;

        public static string DefaultSavePath =>
            Path.Combine(Application.persistentDataPath, "GPhys",
                $"nodes_{Instance.myCocksName}.gpnf");

        private static GameObject navMeshParent;
        private static NavMeshSurface surface;
        private static NavMeshAgent agent;
        private static NavMeshDataInstance activeInstance;
        private static GameObject navmeshVisualiser;
        private static Material navMeshMaterial;

        private static Vector3[] MeshVerts;
        private static int[] MeshIndecies;

        public static List<PathNode> Nodes { get; private set; } = new List<PathNode>();

        private const float ClimbSlopeAngle = 45f;
        private const float AirNodeSpacing = 15f;
        private const float NeighborRadius = 12.0f;

        public static GameObject airNodesVisualizer;

        public static bool IsSaving { get; private set; }
        public static bool IsLoading { get; private set; }

        public bool doIExist() => true;

        public void Start()
        {
            myCocksName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        }

        public static void BakeOrLoadNavmesh(bool makeVisualiser = false)
        {
            Instance.StartCoroutine(AutoLoadOrBake(makeVisualiser));
        }

        public static void BakeNavmesh(bool makeVisualiser, bool autoSave = true)
        {
            NavMesh.RemoveAllNavMeshData();
            if (activeInstance.valid)
                activeInstance.Remove();

            navMeshParent = new GameObject("NavMeshParent");
            surface = navMeshParent.AddComponent<NavMeshSurface>();
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.buildHeightMesh = true;

            NavMeshBuildSettings settings = surface.GetBuildSettings();
            settings.agentHeight = 1.5f;
            settings.ledgeDropHeight = 95;

            surface.overrideTileSize = true;
            surface.overrideVoxelSize = true;
            surface.tileSize = 124;
            surface.voxelSize = 0.2f;
            surface.layerMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

            agent = new GameObject("NavMeshAgent").AddComponent<NavMeshAgent>();
            agent.height = 1.0f;
            agent.radius = 0.3f;
            agent.avoidancePriority = 99;

            surface.BuildNavMesh();

            NavMeshData navMeshData = surface.navMeshData;
            NavMeshTriangulation triangulation = NavMesh.CalculateTriangulation();
            MeshVerts = triangulation.vertices;
            MeshIndecies = triangulation.indices;

            if (makeVisualiser)
            {
                navmeshVisualiser = new GameObject("NavMesh Visualiser");
                MeshRenderer renderer = navmeshVisualiser.AddComponent<MeshRenderer>();
                MeshFilter filter = navmeshVisualiser.AddComponent<MeshFilter>();

                Mesh navMesh = new Mesh();
                navMesh.SetVertices(MeshVerts);
                navMesh.SetIndices(MeshIndecies, MeshTopology.Triangles, 0);

                Material material = new Material(Shader.Find("GorillaTag/UberShader"));
                navMeshMaterial = material;
                navMeshMaterial.color = Color.green;
                navMeshMaterial.SetOverrideTag("RenderType", "Transparent");
                navMeshMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                navMeshMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                navMeshMaterial.SetInt("_ZWrite", 0);
                navMeshMaterial.DisableKeyword("_ALPHATEST_ON");
                navMeshMaterial.EnableKeyword("_ALPHABLEND_ON");
                navMeshMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                navMeshMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

                Color color = navMeshMaterial.color;
                color.a = 0.7f;
                navMeshMaterial.color = color;

                renderer.sharedMaterial = navMeshMaterial;
                filter.mesh = navMesh;
                navmeshVisualiser.SetActive(true);
            }

            activeInstance = NavMesh.AddNavMeshData(navMeshData);

            GenerateNodesFromMesh();
            GenerateAirNodes();

            if (autoSave)
                Instance.StartCoroutine(SaveNodesAsync(DefaultSavePath));
        }

        public void Update()
        {
            if (Keyboard.current.kKey.wasPressedThisFrame)
            {
                PathNode node1 = GetClosestNode(GTPlayer.Instance.transform.position, PathNode.NodeType.Ground);
                PathNode node2 = GetRandomGroundNode(node1.Position.y);
                BestPathResult result = FindBestPath(node1.Position, node2.Position, PathNode.NodeType.Ground, visualize: true);
            }
        }

        public static IEnumerator SaveNodesAsync(string filePath)
        {
            if (IsSaving)
            {
                Debug.LogWarning("[PathFinder] Already saving – skipping duplicate save request.");
                yield break;
            }

            if (Nodes == null || Nodes.Count == 0)
            {
                Debug.LogWarning("[PathFinder] No nodes to save.");
                yield break;
            }

            IsSaving = true;
            Debug.Log($"[PathFinder] Saving {Nodes.Count} nodes to: {filePath}");

            PathNode[] snapshot = Nodes.ToArray();

            Task saveTask = Task.Run(() =>
            {
                try
                {
                    string dir = Path.GetDirectoryName(filePath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        Directory.CreateDirectory(dir);

                    using (FileStream fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true))
                    using (BinaryWriter bw = new BinaryWriter(fs, Encoding.UTF8, leaveOpen: false))
                    {
                        bw.Write(FileHeader.ToCharArray());
                        bw.Write(FileVersion);
                        bw.Write(snapshot.Length);

                        foreach (PathNode node in snapshot)
                        {
                            bw.Write((int)node.Type);
                            bw.Write(node.Position.x);
                            bw.Write(node.Position.y);
                            bw.Write(node.Position.z);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[PathFinder] Save failed: {ex}");
                }
            });

            while (!saveTask.IsCompleted)
                yield return null;

            IsSaving = false;

            if (saveTask.IsFaulted)
                Debug.LogError($"[PathFinder] Save task faulted: {saveTask.Exception}");
            else
                Debug.Log($"[PathFinder] Nodes saved successfully to: {filePath}");
        }

        public static IEnumerator LoadNodesFromFileAsync(string filePath, Action onComplete = null)
        {
            if (IsLoading)
            {
                Debug.LogWarning("[PathFinder] Already loading – skipping duplicate load request.");
                yield break;
            }

            if (!File.Exists(filePath))
            {
                Debug.LogWarning($"[PathFinder] Node file not found: {filePath}");
                yield break;
            }

            IsLoading = true;
            Debug.Log($"[PathFinder] Loading nodes from file: {filePath}");

            List<PathNode> loadedNodes = null;
            string errorMessage = null;

            Task loadTask = Task.Run(() =>
            {
                try
                {
                    loadedNodes = ReadNodesFromStream(File.OpenRead(filePath));
                }
                catch (Exception ex)
                {
                    errorMessage = ex.ToString();
                }
            });

            while (!loadTask.IsCompleted)
                yield return null;

            IsLoading = false;

            if (errorMessage != null)
            {
                Debug.LogError($"[PathFinder] Load failed: {errorMessage}");
                yield break;
            }

            if (loadedNodes == null)
            {
                Debug.LogError("[PathFinder] Load returned null node list.");
                yield break;
            }

            Nodes = loadedNodes;
            Debug.Log($"[PathFinder] Loaded {Nodes.Count} nodes from file.");
            onComplete?.Invoke();
        }

        public static IEnumerator LoadNodesFromURLAsync(string url, Action onComplete = null)
        {
            if (IsLoading)
            {
                Debug.LogWarning("[PathFinder] Already loading – skipping duplicate load request.");
                yield break;
            }

            IsLoading = true;
            Debug.Log($"[PathFinder] Downloading nodes from URL: {url}");

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"[PathFinder] URL load failed: {request.error}");
                    IsLoading = false;
                    yield break;
                }

                byte[] data = request.downloadHandler.data;
                List<PathNode> loadedNodes = null;
                string errorMessage = null;

                Task parseTask = Task.Run(() =>
                {
                    try
                    {
                        using (MemoryStream ms = new MemoryStream(data))
                            loadedNodes = ReadNodesFromStream(ms);
                    }
                    catch (Exception ex)
                    {
                        errorMessage = ex.ToString();
                    }
                });

                while (!parseTask.IsCompleted)
                    yield return null;

                IsLoading = false;

                if (errorMessage != null)
                {
                    Debug.LogError($"[PathFinder] URL parse failed: {errorMessage}");
                    yield break;
                }

                if (loadedNodes == null)
                {
                    Debug.LogError("[PathFinder] URL load returned null node list.");
                    yield break;
                }

                Nodes = loadedNodes;
                Debug.Log($"[PathFinder] Loaded {Nodes.Count} nodes from URL.");
                onComplete?.Invoke();
            }
        }

        public static IEnumerator AutoLoadOrBake(bool makeVisualiser = false)
        {
            string path = DefaultSavePath;
            if (File.Exists(path))
            {
                Debug.Log("[PathFinder] Found saved nodes – loading instead of baking.");
                yield return Instance.StartCoroutine(LoadNodesFromFileAsync(path));
            }
            else
            {
                Debug.Log("[PathFinder] No saved nodes found – baking navmesh.");
                BakeNavmesh(makeVisualiser, autoSave: true);
            }
        }

        private static List<PathNode> ReadNodesFromStream(Stream stream)
        {
            using (stream)
            using (BinaryReader br = new BinaryReader(stream, Encoding.UTF8, leaveOpen: false))
            {
                char[] magic = br.ReadChars(4);
                string magicStr = new string(magic);
                if (magicStr != FileHeader)
                    throw new InvalidDataException($"Invalid node file header: '{magicStr}' (expected '{FileHeader}')");

                int version = br.ReadInt32();
                if (version != FileVersion)
                    throw new InvalidDataException($"Unsupported node file version: {version} (expected {FileVersion})");

                int count = br.ReadInt32();
                var nodes = new List<PathNode>(count);

                for (int i = 0; i < count; i++)
                {
                    int type = br.ReadInt32();
                    float x = br.ReadSingle();
                    float y = br.ReadSingle();
                    float z = br.ReadSingle();

                    nodes.Add(new PathNode
                    {
                        Type = (PathNode.NodeType)type,
                        Position = new Vector3(x, y, z)
                    });
                }

                return nodes;
            }
        }

        public static void VisualizeAirNodes(Color? nodeColor = null, float sphereRadius = 1.0f)
        {
            if (airNodesVisualizer != null)
                GameObject.Destroy(airNodesVisualizer);

            airNodesVisualizer = new GameObject("AirNodesVisualizer");
            var color = nodeColor ?? Color.cyan;

            foreach (var node in GetNodesOfType(PathNode.NodeType.Air))
            {
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.transform.position = node.Position;
                sphere.transform.localScale = Vector3.one * sphereRadius;
                sphere.transform.SetParent(airNodesVisualizer.transform);

                var renderer = sphere.GetComponent<Renderer>();
                if (renderer != null)
                {
                    renderer.material = new Material(Shader.Find("GorillaTag/UberShader"));
                    renderer.material.color = color;
                    renderer.material.SetOverrideTag("RenderType", "Transparent");
                    renderer.material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    renderer.material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    renderer.material.SetInt("_ZWrite", 0);
                    renderer.material.DisableKeyword("_ALPHATEST_ON");
                    renderer.material.EnableKeyword("_ALPHABLEND_ON");
                    renderer.material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    renderer.material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

                    var matColor = renderer.material.color;
                    matColor.a = 0.6f;
                    renderer.material.color = matColor;
                }
            }
        }

        public static void GenerateNodesFromMesh()
        {
            Nodes.Clear();

            if (MeshVerts == null || MeshIndecies == null || MeshVerts.Length == 0 || MeshIndecies.Length == 0)
            {
                Debug.LogWarning("[PathFinder] No navmesh data to generate nodes from. Did you BakeNavmesh first?");
                return;
            }

            for (int i = 0; i + 2 < MeshIndecies.Length; i += 3)
            {
                Vector3 a = MeshVerts[MeshIndecies[i]];
                Vector3 b = MeshVerts[MeshIndecies[i + 1]];
                Vector3 c = MeshVerts[MeshIndecies[i + 2]];

                Vector3 centroid = (a + b + c) / 3f;
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;

                Nodes.Add(new PathNode
                {
                    Position = centroid,
                    Type = ClassifyNormal(normal)
                });
            }

            Debug.Log($"[PathFinder] Generated {Nodes.Count} nodes from navmesh.");
        }

        private static PathNode.NodeType ClassifyNormal(Vector3 normal)
        {
            float angle = Vector3.Angle(normal, Vector3.up);
            if (angle < ClimbSlopeAngle) return PathNode.NodeType.Ground;
            if (angle < 135f) return PathNode.NodeType.Climb;
            return PathNode.NodeType.Other;
        }

        public static IEnumerable<PathNode> GetNodesOfType(PathNode.NodeType type)
        {
            foreach (PathNode node in Nodes)
                if (node.Type == type)
                    yield return node;
        }

        public static void GenerateAirNodes()
        {
            if (Nodes == null || Nodes.Count == 0)
            {
                Debug.LogWarning("[PathFinder] No ground nodes to generate air nodes from. Did you GenerateNodesFromMesh first?");
                return;
            }

            int airNodesAdded = 0;
            List<PathNode> airNodes = new List<PathNode>();

            foreach (PathNode node in Nodes)
            {
                if (node.Type != PathNode.NodeType.Ground)
                    continue;

                if (!Physics.Raycast(node.Position, Vector3.up, out RaycastHit hit, Mathf.Infinity,
                        LayerMask.GetMask("Gorilla Object", "Default", "NoMirror")))
                {
                    airNodes.Add(new PathNode
                    {
                        Position = node.Position + Vector3.up * 75f,
                        Type = PathNode.NodeType.Air
                    });
                    continue;
                }

                float ceilingY = hit.point.y;
                if (ceilingY <= node.Position.y) continue;

                float currentY = node.Position.y + AirNodeSpacing;
                while (currentY < ceilingY)
                {
                    airNodes.Add(new PathNode
                    {
                        Position = new Vector3(node.Position.x, currentY, node.Position.z),
                        Type = PathNode.NodeType.Air
                    });
                    airNodesAdded++;
                    currentY += AirNodeSpacing;
                }
            }

            Nodes.AddRange(airNodes);
            Debug.Log($"[PathFinder] Generated {airNodesAdded} air nodes.");
            // VisualizeAirNodes();
        }

        public static PathNode GetRandomAirNode(float perferredHeight)
        {
            List<PathNode> airNodes = new List<PathNode>(GetNodesOfType(PathNode.NodeType.Air));
            if (airNodes.Count == 0) return null;
            airNodes.Sort((a, b) =>
                Mathf.Abs(a.Position.y - perferredHeight).CompareTo(Mathf.Abs(b.Position.y - perferredHeight)));
            int topCount = Mathf.Max(1, airNodes.Count / 4);
            return airNodes[UnityEngine.Random.Range(0, topCount)];
        }

        public static PathNode GetRandomGroundNode()
        {
            List<PathNode> groundNodes = new List<PathNode>(GetNodesOfType(PathNode.NodeType.Ground));
            if (groundNodes.Count == 0) return null;
            return groundNodes[UnityEngine.Random.Range(0, groundNodes.Count)];
        }

        public static PathNode GetRandomGroundNode(float perferredHeight)
        {
            List<PathNode> groundNodes = new List<PathNode>(GetNodesOfType(PathNode.NodeType.Ground));
            if (groundNodes.Count == 0) return null;
            groundNodes.Sort((a, b) =>
                Mathf.Abs(a.Position.y - perferredHeight).CompareTo(Mathf.Abs(b.Position.y - perferredHeight)));
            int topCount = Mathf.Max(1, groundNodes.Count / 4);
            return groundNodes[UnityEngine.Random.Range(0, topCount)];
        }

        public static PathNode GetClosestNode(Vector3 position, PathNode.NodeType? typeFilter = null)
        {
            PathNode closest = null;
            float bestDist = float.MaxValue;

            foreach (PathNode node in Nodes)
            {
                if (typeFilter.HasValue && node.Type != typeFilter.Value) continue;
                float dist = (node.Position - position).sqrMagnitude;
                if (dist < bestDist) { bestDist = dist; closest = node; }
            }
            return closest;
        }

        public static BestPathResult FindBestPath(Vector3 start, Vector3 end,
            PathNode.NodeType? typeFilter = null, bool visualize = false)
        {
            const float stepDistance = 6f;
            const float agentHeight = 1.6f;
            const int maxSteps = 512;
            const float raycastHeight = 1.2f;
            const float sphereRadius = 0.8f;

            int groundLayer = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

            PathNode startNode = GetClosestNode(start, typeFilter);
            PathNode endNode = GetClosestNode(end, typeFilter);

            if (startNode == null || endNode == null)
                return null;

            var open = new FastPriorityQueue<PathNodeRecord>(Nodes.Count);
            var nodeRecords = new Dictionary<PathNode, PathNodeRecord>();
            var cameFrom = new Dictionary<PathNode, PathNode>();
            var closed = new HashSet<PathNode>();

            PathNodeRecord startRecord = new PathNodeRecord
            {
                Node = startNode,
                G = 0f,
                F = Vector3.Distance(startNode.Position, endNode.Position)
            };

            nodeRecords[startNode] = startRecord;
            open.Enqueue(startRecord, startRecord.F);

            int steps = 0;

            while (open.Count > 0 && steps < maxSteps)
            {
                steps++;

                PathNodeRecord currentRecord = open.Dequeue();
                PathNode current = currentRecord.Node;

                if (current == endNode)
                    break;

                closed.Add(current);

                Vector3 forward = (endNode.Position - current.Position).normalized;
                Vector3 left = Vector3.Cross(Vector3.up, forward).normalized;
                Vector3 right = -left;

                foreach (var neighbor in Nodes)
                {
                    if (neighbor == current)
                        continue;

                    if (typeFilter.HasValue && neighbor.Type != typeFilter.Value)
                        continue;

                    if (closed.Contains(neighbor))
                        continue;

                    float heightDiff = Mathf.Abs(neighbor.Position.y - current.Position.y);
                    if (heightDiff > agentHeight)
                        continue;

                    float dist = Vector3.Distance(current.Position, neighbor.Position);
                    if (dist > stepDistance)
                        continue;

                    Vector3 rayOrigin = current.Position + Vector3.up * raycastHeight;
                    Vector3 rayDir = (neighbor.Position - current.Position).normalized;

                    Vector3 dir = (neighbor.Position - current.Position).normalized;

                    float forwardDot = Vector3.Dot(dir, forward);
                    float leftDot = Vector3.Dot(dir, left);
                    float rightDot = Vector3.Dot(dir, right);

                    float directionalBonus = 1f;

                    if (forwardDot > 0.7f)
                        directionalBonus = 0.7f;
                    else if (leftDot > 0.7f || rightDot > 0.7f)
                        directionalBonus = 0.9f;

                    float tentativeG = currentRecord.G + dist;
                    float h = Vector3.Distance(neighbor.Position, endNode.Position);
                    float f = (tentativeG + h) * directionalBonus;

                    PathNodeRecord neighborRecord;

                    if (!nodeRecords.TryGetValue(neighbor, out neighborRecord))
                    {
                        neighborRecord = new PathNodeRecord();
                        neighborRecord.Node = neighbor;
                        nodeRecords[neighbor] = neighborRecord;
                    }
                    else if (tentativeG >= neighborRecord.G)
                    {
                        continue;
                    }

                    cameFrom[neighbor] = current;

                    neighborRecord.G = tentativeG;
                    neighborRecord.F = f;

                    if (open.Contains(neighborRecord))
                        open.UpdatePriority(neighborRecord, f);
                    else
                        open.Enqueue(neighborRecord, f);
                }
            }

            List<PathNode> path = new List<PathNode>();
            PathNode cur = endNode;

            if (!cameFrom.ContainsKey(endNode))
                return null;

            while (cur != startNode)
            {
                path.Add(cur);
                cur = cameFrom[cur];
            }

            path.Add(startNode);
            path.Reverse();

            float totalCost = 0f;

            for (int i = 0; i < path.Count - 1; i++)
                totalCost += Vector3.Distance(path[i].Position, path[i + 1].Position);

            if (visualize)
            {
                foreach (var node in path)
                {
                    var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sphere.transform.localScale = Vector3.one * 0.5f;
                    sphere.transform.position = node.Position;

                    var renderer = sphere.GetComponent<Renderer>();
                    if (renderer != null)
                    {
                        renderer.material = new Material(Shader.Find("GorillaTag/UberShader"));
                        renderer.material.color = Color.blue;
                        renderer.material.SetOverrideTag("RenderType", "Transparent");
                        renderer.material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        renderer.material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        renderer.material.SetInt("_ZWrite", 0);
                        renderer.material.DisableKeyword("_ALPHATEST_ON");
                        renderer.material.EnableKeyword("_ALPHABLEND_ON");
                        renderer.material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                        renderer.material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

                        var matColor = renderer.material.color;
                        matColor.a = 0.6f;
                        renderer.material.color = matColor;
                    }
                }
            }

            return new BestPathResult
            {
                Path = path,
                TotalCost = totalCost
            };
        }


        public class PathNodeRecord : FastPriorityQueueNode
        {
            public PathNode Node;
            public float G;
            public float F;
        }
    }
}