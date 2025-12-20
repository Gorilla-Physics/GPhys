using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GPhys.Types;

namespace GPhys.Types.Navigation
{
    public class PhysicsNavigation : Singleton<PhysicsNavigation>
    {
        public Vector3 worldBounds = new Vector3(100, 50, 100);
        public Vector3 worldCenter = Vector3.zero;
        public float gridSpacing = 2f;
        public LayerMask walkableLayers = ~0;
        public LayerMask obstacleLayer = ~0;

        public float agentRadius = 0.5f;
        public float agentHeight = 2f;
        public float maxSlope = 45f;
        public float maxStepHeight = 0.5f;

        public float connectionRadius = 4f;
        public int maxConnectionsPerNode = 8;
        public int samplesPerFrame = 50;
        public bool debugVisualization = true;

        public List<NavNode> navNodes = new List<NavNode>();
        public Dictionary<Vector3, NavNode> nodeDict = new Dictionary<Vector3, NavNode>();
        public bool isGenerating = false;
        public bool isGenerated = false;

        public Coroutine generationCoroutine;
        public System.Action<float> onProgressUpdate;
        public System.Action onGenerationComplete;

        public class NavNode
        {
            public Vector3 position;
            public Vector3 normal;
            public List<NavNode> connections = new List<NavNode>();
            public float gCost = 0f;
            public float hCost = 0f;
            public NavNode parent = null;

            public float FCost => gCost + hCost;

            public NavNode(Vector3 pos, Vector3 norm)
            {
                position = pos;
                normal = norm;
            }

            public void AddConnection(NavNode node)
            {
                if (!connections.Contains(node))
                {
                    connections.Add(node);
                    if (!node.connections.Contains(this))
                        node.connections.Add(this);
                }
            }
        }

        public void GenerateNavigation(System.Action<float> progressCallback = null, System.Action completeCallback = null)
        {
            if (isGenerating) return;

            onProgressUpdate = progressCallback;
            onGenerationComplete = completeCallback;

            if (generationCoroutine != null)
                StopCoroutine(generationCoroutine);

            generationCoroutine = StartCoroutine(GenerateNavigationCoroutine());
        }

        public IEnumerator GenerateNavigationCoroutine()
        {
            isGenerating = true;
            isGenerated = false;
            navNodes.Clear();
            nodeDict.Clear();

            Debug.Log($"PhysicsNavigation: Starting generation with bounds {worldBounds} centered at {worldCenter}");

            yield return StartCoroutine(SampleSurfacePoints());

            yield return StartCoroutine(BuildConnections());

            OptimizeGraph();

            isGenerating = false;
            isGenerated = true;

            Debug.Log($"PhysicsNavigation: Generation complete. Created {navNodes.Count} navigation nodes.");

            if (debugVisualization)
                StartCoroutine(VisualizeGraph());

            onGenerationComplete?.Invoke();
        }

        public IEnumerator SampleSurfacePoints()
        {
            Vector3 min = worldCenter - worldBounds * 0.5f;
            Vector3 max = worldCenter + worldBounds * 0.5f;

            int xSteps = Mathf.CeilToInt(worldBounds.x / gridSpacing);
            int zSteps = Mathf.CeilToInt(worldBounds.z / gridSpacing);
            int totalSamples = xSteps * zSteps;
            int processedSamples = 0;
            int samplesThisFrame = 0;

            for (int x = 0; x < xSteps; x++)
            {
                for (int z = 0; z < zSteps; z++)
                {
                    Vector3 samplePos = new Vector3(
                        min.x + x * gridSpacing,
                        max.y,     
                        min.z + z * gridSpacing
                    );

                    if (SamplePoint(samplePos, out NavNode node))
                    {
                        navNodes.Add(node);
                        nodeDict[node.position] = node;
                    }

                    processedSamples++;
                    samplesThisFrame++;

                    if (samplesThisFrame >= samplesPerFrame)
                    {
                        onProgressUpdate?.Invoke(0.5f * processedSamples / totalSamples);
                        samplesThisFrame = 0;
                        yield return null;
                    }
                }
            }

            Debug.Log($"PhysicsNavigation: Sampled {navNodes.Count} valid surface points from {totalSamples} samples");
        }

        public bool SamplePoint(Vector3 startPos, out NavNode node)
        {
            node = null;

            if (Physics.Raycast(startPos, Vector3.down, out RaycastHit hit, worldBounds.y, walkableLayers))
            {
                float slope = Vector3.Angle(hit.normal, Vector3.up);
                if (slope > maxSlope)
                    return false;

                Vector3 groundPos = hit.point;

                Vector3 capsuleBottom = groundPos + Vector3.up * agentRadius;
                Vector3 capsuleTop = groundPos + Vector3.up * (agentHeight - agentRadius);

                if (Physics.OverlapCapsule(capsuleBottom, capsuleTop, agentRadius, obstacleLayer).Length > 0)
                    return false;

                node = new NavNode(groundPos, hit.normal);
                return true;
            }

            return false;
        }

        public IEnumerator BuildConnections()
        {
            int processedNodes = 0;
            int connectionsThisFrame = 0;

            for (int i = 0; i < navNodes.Count; i++)
            {
                NavNode nodeA = navNodes[i];
                int connectionsForThisNode = 0;

                for (int j = i + 1; j < navNodes.Count && connectionsForThisNode < maxConnectionsPerNode; j++)
                {
                    NavNode nodeB = navNodes[j];
                    float distance = Vector3.Distance(nodeA.position, nodeB.position);

                    if (distance <= connectionRadius)
                    {
                        if (IsConnectionValid(nodeA, nodeB))
                        {
                            nodeA.AddConnection(nodeB);
                            connectionsForThisNode++;
                        }
                    }

                    connectionsThisFrame++;

                    if (connectionsThisFrame >= samplesPerFrame * 2)
                    {
                        connectionsThisFrame = 0;
                        yield return null;
                    }
                }

                processedNodes++;
                onProgressUpdate?.Invoke(0.5f + 0.5f * processedNodes / navNodes.Count);
            }

            int totalConnections = navNodes.Sum(n => n.connections.Count);
            Debug.Log($"PhysicsNavigation: Created {totalConnections} connections between nodes");
        }

        public bool IsConnectionValid(NavNode nodeA, NavNode nodeB)
        {
            Vector3 direction = (nodeB.position - nodeA.position).normalized;
            float distance = Vector3.Distance(nodeA.position, nodeB.position);

            float heightDiff = Mathf.Abs(nodeA.position.y - nodeB.position.y);
            if (heightDiff > maxStepHeight)
                return false;

            Vector3 startPos = nodeA.position + Vector3.up * agentRadius;
            Vector3 endPos = nodeB.position + Vector3.up * agentRadius;

            if (Physics.CapsuleCast(
                startPos, startPos + Vector3.up * (agentHeight - 2 * agentRadius),
                agentRadius, direction, distance, obstacleLayer))
            {
                return false;
            }

            return true;
        }

        public void OptimizeGraph()
        {
            navNodes.RemoveAll(node => node.connections.Count == 0);

            nodeDict.Clear();
            foreach (var node in navNodes)
                nodeDict[node.position] = node;
        }

        public List<Vector3> FindPath(Vector3 startPos, Vector3 endPos)
        {
            if (!isGenerated)
            {
                Debug.LogWarning("PhysicsNavigation: Cannot find path - navigation not generated yet");
                return null;
            }

            NavNode startNode = FindClosestNode(startPos);
            NavNode endNode = FindClosestNode(endPos);

            if (startNode == null || endNode == null)
                return null;

            return FindPathAStar(startNode, endNode, startPos, endPos);
        }

        public NavNode FindClosestNode(Vector3 position)
        {
            NavNode closest = null;
            float closestDistance = float.MaxValue;

            foreach (var node in navNodes)
            {
                float distance = Vector3.Distance(position, node.position);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closest = node;
                }
            }

            return closest;
        }

        public List<Vector3> FindPathAStar(NavNode startNode, NavNode endNode, Vector3 actualStart, Vector3 actualEnd)
        {
            foreach (var node in navNodes)
            {
                node.gCost = float.MaxValue;
                node.hCost = 0f;
                node.parent = null;
            }

            List<NavNode> openSet = new List<NavNode>();
            HashSet<NavNode> closedSet = new HashSet<NavNode>();

            startNode.gCost = 0f;
            startNode.hCost = Vector3.Distance(startNode.position, endNode.position);
            openSet.Add(startNode);

            while (openSet.Count > 0)
            {
                NavNode currentNode = openSet.OrderBy(n => n.FCost).ThenBy(n => n.hCost).First();

                openSet.Remove(currentNode);
                closedSet.Add(currentNode);

                if (currentNode == endNode)
                {
                    return ReconstructPath(currentNode, actualStart, actualEnd);
                }

                foreach (NavNode neighbor in currentNode.connections)
                {
                    if (closedSet.Contains(neighbor))
                        continue;

                    float tentativeGCost = currentNode.gCost + Vector3.Distance(currentNode.position, neighbor.position);

                    if (tentativeGCost < neighbor.gCost)
                    {
                        neighbor.parent = currentNode;
                        neighbor.gCost = tentativeGCost;
                        neighbor.hCost = Vector3.Distance(neighbor.position, endNode.position);

                        if (!openSet.Contains(neighbor))
                            openSet.Add(neighbor);
                    }
                }
            }

            return null;    
        }

        public List<Vector3> ReconstructPath(NavNode endNode, Vector3 actualStart, Vector3 actualEnd)
        {
            List<Vector3> path = new List<Vector3>();
            NavNode currentNode = endNode;

            while (currentNode != null)
            {
                path.Add(currentNode.position);
                currentNode = currentNode.parent;
            }

            path.Reverse();

            if (path.Count > 0)
            {
                path[0] = actualStart;
                path[path.Count - 1] = actualEnd;
            }

            return path;
        }

        public IEnumerator VisualizeGraph()
        {
            if (!debugVisualization) yield break;

            VisualDebug debugger = VisualDebug.Instance;
            if (debugger == null) yield break;

            for (int i = 0; i < navNodes.Count; i++)
            {
                NavNode node = navNodes[i];
                debugger.DrawSphere($"nav_node_{i}", node.position, 0.2f, Color.green, 30f);

                for (int j = 0; j < node.connections.Count; j++)
                {
                    NavNode connection = node.connections[j];
                    debugger.DrawLine($"nav_connection_{i}_{j}", node.position, connection.position, Color.cyan, 30f);
                }

                if (i % 10 == 0)
                    yield return null;
            }
        }

        public bool IsGenerated => isGenerated;
        public bool IsGenerating => isGenerating;
        public int NodeCount => navNodes.Count;
    }
}
