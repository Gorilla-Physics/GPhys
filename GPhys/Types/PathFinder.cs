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

using GorillaLocomotion;
using GorillaTag;
using GPhys.Types.Maps;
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
using UnityEngine.SceneManagement;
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

        public class JumpArch
        {
            public PathNode Start;
            public PathNode End;
            public Vector3 ControlPoint;
        }

        public class PathFinderAgent : MonoBehaviour
        {
            public float moveSpeed = 4.5f;
            public Transform target;

            public float stickDistance = 0.15f;
            public float maxVerticalOverride = 3f;

            public PathNode.NodeType PreferredNodeType = PathNode.NodeType.Ground;
            public PathNode.NodeType[] AllowedNodeTypes = new[] { PathNode.NodeType.Ground };

            private Vector3 velocity;

            void Update()
            {
                if (target == null || PathFinderMesh.Instance == null) return;

                var mesh = PathFinderMesh.Instance;

                bool meshAllows = mesh.CanWalkBetween(transform.position, target.position, AllowedNodeTypes, stickDistance);
                bool overrideStick = !meshAllows && Mathf.Abs(target.position.y - transform.position.y) <= maxVerticalOverride;

                if (!overrideStick)
                {
                    PathNode support = mesh.GetClosestSupport(transform.position, AllowedNodeTypes, stickDistance, PreferredNodeType);
                    if (support != null)
                    {
                        var pos = transform.position;
                        pos.y = support.Position.y;
                        transform.position = pos;
                    }
                }

                Vector3 dir = (target.position - transform.position);
                if (dir.sqrMagnitude > 0.001f)
                    dir = dir.normalized;

                velocity = dir * moveSpeed;
                transform.position += velocity * Time.deltaTime;
            }
        }

        public class BestPathResult
        {
            public List<PathNode> Path;
            public float TotalCost;
        }

        private const string FileHeader = "GPNF";
        private const int FileVersion = 1;

        public static string myCocksName;

        public static string DefaultSavePath =>
            Path.Combine(Application.persistentDataPath, "GPhys",
                $"nodes_{myCocksName}.gpnf");

        private static GameObject navMeshParent;
        private static NavMeshSurface surface;
        private static NavMeshAgent agent;
        private static NavMeshDataInstance activeInstance;
        private static GameObject navmeshVisualiser;
        private static Material navMeshMaterial;

        private static Vector3[] MeshVerts;
        private static int[] MeshIndecies;

        private const float NeighborCellSize = 8f; 
        private static Dictionary<Vector3Int, List<PathNode>> _nodeGrid;
        private static int _nodeGridCount = -1;
        private static List<PathNode> _nodeGridSource;

        public static List<PathNode> Nodes { get; private set; } = new List<PathNode>();

        private const float ClimbSlopeAngle = 45f;
        private const float AirNodeSpacing = 15f;
        private const float NeighborRadius = 12.0f;

        public static GameObject airNodesVisualizer;

        public static bool IsSaving { get; private set; }
        public static bool IsLoading { get; private set; }

        public static Dictionary<string, string[]> SceneNavMeshOverrides = new Dictionary<string, string[]>()
        {
            { "d2coast10", new string[] { "0.5", "550" } }
        };

        public bool doIExist() => true;

        public void Start()
        {
            myCocksName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        }

        public static void BakeOrLoadNavmesh(bool makeVisualiser = false)
        {
            Instance.StartCoroutine(AutoLoadOrBake(makeVisualiser));
        }

        public static void BakeNavmesh(bool makeVisualiser, bool autoSave = true, bool onlyForNav = false)
        {
            if (myCocksName == "gp_gmc2026-1") return; // we dont need bkaing here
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

            Debug.Log(SceneNavMeshOverrides.ContainsKey(myCocksName));

            surface.overrideTileSize = true;
            surface.overrideVoxelSize = true;
            surface.tileSize = !SceneNavMeshOverrides.ContainsKey(myCocksName) ? 64 : int.Parse(SceneNavMeshOverrides[myCocksName][1]);
            surface.voxelSize = !SceneNavMeshOverrides.ContainsKey(myCocksName) ? 0.1f : float.Parse(SceneNavMeshOverrides[myCocksName][0]);
            surface.layerMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
            surface.agentTypeID = 0;

            agent = new GameObject("NavMeshAgent").AddComponent<NavMeshAgent>();
            if (!myCocksName.Contains("gp_gmc2026"))
            {
                agent.height = 1.0f;
                agent.radius = 0.3f;
            }
            else
            {
                agent.height = 2f;
                agent.radius = 0.05f;
            }
            agent.avoidancePriority = 99;
            agent.agentTypeID = 0;

            Maps.LoadingRoom.BuildWithoutLoadingRoomColliders(surface.BuildNavMesh);

            UnityEngine.AI.NavMeshData navMeshData = surface.navMeshData;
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

            if(myCocksName == "gp_gmc2026")
            {
                GameObject.Find("Nav").SetActive(false);
            }

            activeInstance = NavMesh.AddNavMeshData(navMeshData);

            if (onlyForNav)
                return;
            GenerateNodesFromMesh();
            GenerateAirNodes();
            //PathFinderMesh.Rebuild(Nodes, NeighborRadius);

            if (autoSave)
                Instance.StartCoroutine(SaveNodesAsync(DefaultSavePath));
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
            //PathFinderMesh.Rebuild(Nodes, NeighborRadius);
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
               // PathFinderMesh.Rebuild(Nodes, NeighborRadius);
                Debug.Log($"[PathFinder] Loaded {Nodes.Count} nodes from URL.");
                onComplete?.Invoke();
            }
        }

        public static IEnumerator AutoLoadOrBake(bool makeVisualiser = false)
        {
            VRGUI.Instance.SetLoading(true);
            yield return new WaitForSeconds(0.09f); 
            string path = DefaultSavePath;
            if (File.Exists(path))
            {
                Debug.Log("[PathFinder] Found saved nodes – loading instead of baking.");
                BakeNavmesh(makeVisualiser, autoSave: false, onlyForNav: true); // actually, lets bake for navmeshagents
                yield return Instance.StartCoroutine(LoadNodesFromFileAsync(path));
            }
            else
            {
                Debug.Log("[PathFinder] No saved nodes found – baking navmesh.");
                BakeNavmesh(makeVisualiser, autoSave: true);
            }
            VRGUI.Instance.SetLoading(false);

            if (!MapManager.Instance.isInAMap && ZoneManagement.instance.activeZones[0] == GTZone.customMaps)
            {
                Plugin.Instance.ParseObjectsBasedFromScene(Plugin.Instance.LastLoadedScene);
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
            _nodeGridCount = -1;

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

                bool hasCeiling = Physics.Raycast(node.Position + Vector3.up * .05f, Vector3.up, out RaycastHit hit, Mathf.Infinity,
                    LayerMask.GetMask("Gorilla Object", "Default", "NoMirror"), QueryTriggerInteraction.Ignore);
                float clearance = hasCeiling ? hit.point.y - node.Position.y : float.PositiveInfinity;
                if (clearance >= 2.4f)
                {
                    airNodes.Add(new PathNode
                    {
                        Position = node.Position + Vector3.up * Mathf.Min(2.5f, clearance * .5f),
                        Type = PathNode.NodeType.Air
                    });
                    airNodesAdded++;
                }
                if (!hasCeiling)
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

        private static Vector3Int GetCellKey(Vector3 position)
        {
            return new Vector3Int(
                Mathf.FloorToInt(position.x / NeighborCellSize),
                Mathf.FloorToInt(position.y / NeighborCellSize),
                Mathf.FloorToInt(position.z / NeighborCellSize));
        }

        private static void EnsureNodeGrid()
        {
            if (_nodeGrid != null && _nodeGridSource == Nodes && _nodeGridCount == Nodes.Count) return;

            _nodeGrid = new Dictionary<Vector3Int, List<PathNode>>(Nodes.Count);
            foreach (var node in Nodes)
            {
                var key = GetCellKey(node.Position);
                if (!_nodeGrid.TryGetValue(key, out var bucket))
                {
                    bucket = new List<PathNode>();
                    _nodeGrid[key] = bucket;
                }
                bucket.Add(node);
            }
            _nodeGridCount = Nodes.Count;
            _nodeGridSource = Nodes;
        }

        private static IEnumerable<PathNode> GetNearbyNodes(Vector3 position, float radius)
        {
            EnsureNodeGrid();

            int range = Mathf.CeilToInt(radius / NeighborCellSize);
            var center = GetCellKey(position);

            for (int dx = -range; dx <= range; dx++)
                for (int dy = -range; dy <= range; dy++)
                    for (int dz = -range; dz <= range; dz++)
                    {
                        var key = new Vector3Int(center.x + dx, center.y + dy, center.z + dz);
                        if (_nodeGrid.TryGetValue(key, out var bucket))
                        {
                            foreach (var node in bucket)
                                yield return node;
                        }
                    }
        }

        public static Vector3 GetNormalFromNodesNearby(Vector3 point)
        {
            // get all the nodes in that area and calculate the normals based on the positions of the nodes, weighted by distance.
            Vector3 normal = Vector3.zero;
            float totalWeight = 0f;

            foreach (var node in GetNearbyNodes(point, NeighborRadius))
            {
                Vector3 toNode = node.Position - point;
                float distSqr = toNode.sqrMagnitude;
                if (distSqr < 0.001f) continue;
                float weight = 1f / distSqr;
                normal += toNode.normalized * weight;
                totalWeight += weight;
            }
            return normal;
        }

        public static BestPathResult FindBestPath(Vector3 start, Vector3 end,
                PathNode.NodeType? typeFilter = null, bool visualize = false)
            => FindBestPath(start, end, typeFilter, visualize, null);

        internal static BestPathResult FindAirRoute(Vector3 start, Vector3 end, Func<Vector3, Vector3, bool> canFlyBetween)
            => FindBestPath(start, end, PathNode.NodeType.Air, false, canFlyBetween);

        private static BestPathResult FindBestPath(Vector3 start, Vector3 end,
                PathNode.NodeType? typeFilter, bool visualize, Func<Vector3, Vector3, bool> canTraverse)
        {
            float stepDistance = canTraverse == null ? 6f : 24f;
            float agentHeight = canTraverse == null ? 1.6f : stepDistance;
            const int maxSteps = 512;

            PathNode startNode = canTraverse == null ? GetClosestNode(start, typeFilter) : ClosestReachableAirNode(start, canTraverse);
            PathNode endNode = canTraverse == null ? GetClosestNode(end, typeFilter) :
                ClosestReachableAirNode(end, (goal, node) => canTraverse(node, goal));

            if (startNode == null || endNode == null)
                return null;
            if (startNode == endNode && canTraverse != null)
                return new BestPathResult { Path = new List<PathNode> { startNode } };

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

                foreach (var neighbor in GetNearbyNodes(current.Position, stepDistance + NeighborCellSize))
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
                    if (canTraverse != null && !canTraverse(current.Position, neighbor.Position))
                        continue;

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

                    if (!nodeRecords.TryGetValue(neighbor, out var neighborRecord))
                    {
                        neighborRecord = new PathNodeRecord { Node = neighbor };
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

                        var matColour = renderer.material.color;
                        matColour.a = 0.6f;
                        renderer.material.color = matColour;
                    }
                }
            }

            return new BestPathResult
            {
                Path = path,
                TotalCost = totalCost
            };
        }

        private static PathNode ClosestReachableAirNode(Vector3 position, Func<Vector3, Vector3, bool> canTraverse)
        {
            PathNode closest = null;
            float best = 32f * 32f;
            foreach (var node in GetNearbyNodes(position, 32f))
            {
                float distance = (node.Position - position).sqrMagnitude;
                if (node.Type != PathNode.NodeType.Air || distance >= best || !canTraverse(position, node.Position))
                    continue;
                closest = node;
                best = distance;
            }
            return closest;
        }
        public static JumpArch GenerateJumpArch(PathNode startNode, PathNode endNode, float sphereRadius = 1.0f, float heightOffset = 10.0f)
        {
            if (startNode == null || endNode == null)
            {
                Debug.LogWarning("[PathFinder] Cannot generate jump arch - start or end node is null");
                return null;
            }

            var jumpArch = new JumpArch
            {
                Start = startNode,
                End = endNode
            };

            Vector3 baseControlPoint = CalculateBaseControlPoint(startNode.Position, endNode.Position, heightOffset);
            jumpArch.ControlPoint = FindOptimalControlPoint(startNode.Position, endNode.Position, baseControlPoint, sphereRadius);

            return jumpArch;
        }

        private static Vector3 CalculateBaseControlPoint(Vector3 start, Vector3 end, float heightOffset)
        {
            Vector3 midpoint = (start + end) * 0.5f;
            float distance = Vector3.Distance(start, end);
            float adaptiveHeight = Mathf.Max(heightOffset, distance * 0.3f);
            float baseHeight = Mathf.Max(start.y, end.y);
            midpoint.y = baseHeight + adaptiveHeight;
            return midpoint;
        }

        private static Vector3 FindOptimalControlPoint(Vector3 start, Vector3 end, Vector3 baseControlPoint, float sphereRadius)
        {
            int groundLayer = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
            Vector3 optimalControlPoint = baseControlPoint;

            if (!CheckControlPointCollision(start, end, baseControlPoint, sphereRadius, groundLayer))
            {
                return baseControlPoint;
            }

            Debug.Log("[PathFinder] Base control point has collision, searching for alternative...");

            float searchRadius = Vector3.Distance(start, end) * 0.2f;
            int maxAttempts = 12;

            for (int i = 0; i < maxAttempts; i++)
            {
                Vector3 testPoint = baseControlPoint;
                float angle = (i * 30f) * Mathf.Deg2Rad;
                float radius = searchRadius * (1f + (i / 4f) * 0.5f);

                Vector3 offset = new Vector3(
                    Mathf.Cos(angle) * radius,
                    (i % 4) * 5f,
                    Mathf.Sin(angle) * radius
                );

                testPoint += offset;

                if (!CheckControlPointCollision(start, end, testPoint, sphereRadius, groundLayer))
                {
                    Debug.Log($"[PathFinder] Found valid control point after {i + 1} attempts");
                    return testPoint;
                }
            }

            Debug.LogWarning("[PathFinder] Could not find collision-free control point, using elevated fallback");
            optimalControlPoint.y += 20f;
            return optimalControlPoint;
        }

        private static bool CheckControlPointCollision(Vector3 start, Vector3 end, Vector3 controlPoint, float sphereRadius, LayerMask groundLayer)
        {
            int sampleCount = 10;

            for (int i = 0; i <= sampleCount; i++)
            {
                float t = i / (float)sampleCount;
                Vector3 arcPoint = CalculateBezierPoint(start, controlPoint, end, t);

                if (i > 0)
                {
                    float prevT = (i - 1) / (float)sampleCount;
                    Vector3 prevArcPoint = CalculateBezierPoint(start, controlPoint, end, prevT);

                    Vector3 direction = (arcPoint - prevArcPoint).normalized;
                    float distance = Vector3.Distance(prevArcPoint, arcPoint);

                    if (Physics.SphereCast(prevArcPoint, sphereRadius, direction, out RaycastHit hit, distance, groundLayer))
                    {
                        return true;
                    }
                }

                if (Physics.CheckSphere(arcPoint, sphereRadius, groundLayer))
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 CalculateBezierPoint(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            float u = 1f - t;
            float tt = t * t;
            float uu = u * u;

            Vector3 point = uu * p0;
            point += 2f * u * t * p1;
            point += tt * p2;

            return point;
        }

        public static Vector3[] SampleJumpArc(JumpArch jumpArch, int sampleCount = 20)
        {
            if (jumpArch == null)
                return new Vector3[0];

            Vector3[] points = new Vector3[sampleCount + 1];

            for (int i = 0; i <= sampleCount; i++)
            {
                float t = i / (float)sampleCount;
                points[i] = CalculateBezierPoint(jumpArch.Start.Position, jumpArch.ControlPoint, jumpArch.End.Position, t);
            }

            return points;
        }

        public static void TestJumpArchGeneration()
        {
            if (Nodes.Count < 2)
            {
                Debug.LogWarning("[PathFinder] Not enough nodes to test jump arch generation");
                return;
            }

            var groundNodes = new List<PathNode>(GetNodesOfType(PathNode.NodeType.Ground));
            if (groundNodes.Count < 2)
            {
                Debug.LogWarning("[PathFinder] Not enough ground nodes to test jump arch generation");
                return;
            }

            var startNode = groundNodes[UnityEngine.Random.Range(0, groundNodes.Count)];
            var endNode = groundNodes[UnityEngine.Random.Range(0, groundNodes.Count)];

            if (startNode == endNode && groundNodes.Count > 1)
            {
                endNode = groundNodes.Find(n => n != startNode) ?? endNode;
            }

            var jumpArch = GenerateJumpArch(startNode, endNode);
            if (jumpArch != null)
            {
                Debug.Log($"[PathFinder] Generated jump arch: Distance = {Vector3.Distance(startNode.Position, endNode.Position):F2}m, Control Point Height = {jumpArch.ControlPoint.y:F2}");
            }
        }

        public class PathNodeRecord : FastPriorityQueueNode
        {
            public PathNode Node;
            public float G;
            public float F;
        }
    }

    public class PathFinderMesh
    {
        public static PathFinderMesh Instance { get; private set; }

        private readonly List<PathFinder.PathNode> nodes;
        private readonly Dictionary<PathFinder.PathNode, List<PathFinder.PathNode>> neighbors;

        private PathFinderMesh(List<PathFinder.PathNode> nodes, float neighborRadius)
        {
            this.nodes = nodes;
            neighbors = new Dictionary<PathFinder.PathNode, List<PathFinder.PathNode>>(nodes.Count);

            float neighborRadiusSqr = neighborRadius * neighborRadius;

            for (int i = 0; i < nodes.Count; i++)
            {
                var a = nodes[i];
                var list = new List<PathFinder.PathNode>();

                for (int j = 0; j < nodes.Count; j++)
                {
                    if (i == j) continue;
                    var b = nodes[j];
                    if ((a.Position - b.Position).sqrMagnitude <= neighborRadiusSqr)
                        list.Add(b);
                }

                neighbors[a] = list;
            }
        }

        public static void Rebuild(List<PathFinder.PathNode> nodes, float neighborRadius)
        {
            if (nodes == null || nodes.Count == 0)
            {
                Instance = null;
                return;
            }
            Instance = new PathFinderMesh(nodes, neighborRadius);
        }

        public PathFinder.PathNode GetClosestSupport(Vector3 position, PathFinder.PathNode.NodeType[] allowed, float maxSnap, PathFinder.PathNode.NodeType preferred)
        {
            PathFinder.PathNode best = null;
            float bestDist = float.MaxValue;
            float maxSnapSqr = maxSnap * maxSnap;

            foreach (var node in nodes)
            {
                if (Array.IndexOf(allowed, node.Type) < 0) continue;
                float dist = (position - node.Position).sqrMagnitude;
                if (dist <= maxSnapSqr)
                {
                    if (best == null || node.Type == preferred || dist < bestDist)
                    {
                        best = node;
                        bestDist = dist;
                        if (node.Type == preferred) break;
                    }
                }
            }

            return best;
        }

        public bool CanWalkBetween(Vector3 startPos, Vector3 endPos, PathFinder.PathNode.NodeType[] allowed, float snapDistance)
        {
            PathFinder.PathNode start = GetClosestSupport(startPos, allowed, snapDistance, allowed.Length > 0 ? allowed[0] : PathFinder.PathNode.NodeType.Ground);
            PathFinder.PathNode end = GetClosestSupport(endPos, allowed, snapDistance, allowed.Length > 0 ? allowed[0] : PathFinder.PathNode.NodeType.Ground);
            if (start == null || end == null) return false;
            return IsReachable(start, end, allowed);
        }

        private bool IsReachable(PathFinder.PathNode start, PathFinder.PathNode goal, PathFinder.PathNode.NodeType[] allowed)
        {
            var allowedSet = new HashSet<PathFinder.PathNode.NodeType>(allowed);
            var open = new Queue<PathFinder.PathNode>();
            var visited = new HashSet<PathFinder.PathNode>();

            open.Enqueue(start);
            visited.Add(start);

            while (open.Count > 0)
            {
                var current = open.Dequeue();
                if (current == goal) return true;

                if (!neighbors.TryGetValue(current, out var adj)) continue;

                foreach (var n in adj)
                {
                    if (!allowedSet.Contains(n.Type)) continue;
                    if (visited.Add(n))
                        open.Enqueue(n);
                }
            }

            return false;
        }
    }
}
