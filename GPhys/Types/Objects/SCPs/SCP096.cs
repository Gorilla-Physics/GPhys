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
using UnityEngine;

namespace GPhys.Types.Objects.SCPs
{
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(AudioSource))]
    public class SCP096 : MonoBehaviour
    {
        public float walkSpeed = 0.2f;
        public float lastWalkSpeed = 0.2f;
        public float rageSpeed = 20f;
        public float killDistance = 1.5f;

        public LayerMask obstacleLayer = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
        public float gridSize = 1f;
        public int maxPathLength = 300;

        public float viewDistance = 15f;

        public AudioClip calmBreathing;
        public AudioClip triggerScream;
        public AudioClip rageRunning;

        private enum State
        { Calm, Wandering, Triggered, Enraged }

        private State currentState = State.Calm;

        private Transform target;
        private Rigidbody rb;
        private Animator animator;
        private AudioSource audioSource;

        private List<Vector3> currentPath = new List<Vector3>();
        private int currentWaypointIndex = 0;
        private float pathUpdateTimer = 0f;
        private const float pathUpdateInterval = 0.5f;

        private bool hasBeenSeen = false;
        private float triggerTimer = 0f;
        private const float triggerDuration = 36f;

        private float wanderTimer = 0f;
        private float wanderInterval = 5f;
        private Vector3 wanderTarget;
        private bool isWandering = false;

        public Transform faceTransform;

        private bool isDirectChasing = false;
        private float directChaseTimer = 0f;
        private const float directChaseRetryInterval = 2f;
        private Vector3 lastKnownTargetPosition;

        public void InitiateBoom()
        {
            rb = GetComponent<Rigidbody>();
            animator = GetComponentInChildren<Animator>();
            audioSource = GetComponent<AudioSource>();

            rb.isKinematic = false;
            rb.useGravity = true;
            rb.freezeRotation = true;

            faceTransform = Array.Find(this.gameObject.GetComponentsInChildren<Transform>(), t => t.gameObject.name == "face");

            InitiateBing();
        }

        public void InitiateBing()
        {
            SetState(State.Calm);
            FindTarget();
        }

        private void Update()
        {
            pathUpdateTimer += Time.deltaTime;
            directChaseTimer += Time.deltaTime;

            if (target == null)
            {
                FindTarget();
                return;
            }

            HandleStateLogic();

            if (pathUpdateTimer >= pathUpdateInterval)
            {
                UpdatePath();
                pathUpdateTimer = 0f;
            }

            FollowPath();
        }

        private void HandleStateLogic()
        {
            switch (currentState)
            {
                case State.Calm:
                    if (IsBeingWatched() && !hasBeenSeen)
                    {
                        hasBeenSeen = true;
                        SetState(State.Triggered);
                    }
                    else
                    {
                        if (!isWandering)
                        {
                            SetState(State.Wandering);
                        }
                    }
                    break;

                case State.Wandering:
                    wanderTimer += Time.deltaTime;
                    if (wanderTimer >= wanderInterval || currentPath.Count == 0)
                    {
                        wanderTimer = 0f;
                        PickWanderTarget();
                        UpdatePath();
                    }
                    if (IsBeingWatched() && !hasBeenSeen)
                    {
                        hasBeenSeen = true;
                        SetState(State.Triggered);
                    }
                    break;

                case State.Triggered:
                    triggerTimer += Time.deltaTime;
                    if (triggerTimer >= triggerDuration)
                    {
                        SetState(State.Enraged);
                    }
                    break;

                case State.Enraged:
                    if (Vector3.Distance(transform.position, target.position) <= killDistance)
                    {
                        KillTarget();
                    }
                    break;
            }
        }

        private void SetState(State newState)
        {
            if (currentState == newState) return;

            currentState = newState;

            switch (newState)
            {
                case State.Calm:
                    isWandering = false;
                    isDirectChasing = false;
                    animator.Play("scp096[1]_skeleton_idle2");
                    PlaySound(calmBreathing, true);
                    break;

                case State.Wandering:
                    isWandering = true;
                    isDirectChasing = false;
                    wanderTimer = 0f;
                    walkSpeed = lastWalkSpeed;
                    animator.Play("scp096[1]_skeleton_walky");
                    PickWanderTarget();
                    PlaySound(calmBreathing, true);
                    UpdatePath();
                    break;

                case State.Triggered:
                    isWandering = false;
                    triggerTimer = 0f;
                    walkSpeed = 0f;
                    animator.Play("scp096[1]_skeleton_panic_ue2");
                    HorrorSoundManager.PlayHorror(20);
                    PlaySound(triggerScream, false);
                    break;

                case State.Enraged:
                    isWandering = false;
                    animator.Play("scp096[1]_skeleton_running");
                    PlaySound(rageRunning, true);
                    break;
            }
        }

        private void FindTarget()
        {
            target = Camera.main != null ? Camera.main.transform : null;
        }

        private bool IsBeingWatched()
        {
            if (target == null) return false;

            Vector3 directionToSCP = (faceTransform.position - target.position).normalized;
            float dot = Vector3.Dot(target.forward, directionToSCP);
            float distance = Vector3.Distance(faceTransform.position, target.position);

            if (dot > 0.8f && distance <= viewDistance)
            {
                return true;
            }

            return false;
        }

        private void UpdatePath()
        {
            if (currentState == State.Calm) return;

            Vector3 destination = transform.position;
            if (currentState == State.Enraged || currentState == State.Triggered)
            {
                if (target == null) return;
                destination = target.position;
                lastKnownTargetPosition = destination;

                if (isDirectChasing && directChaseTimer >= directChaseRetryInterval)
                {
                    directChaseTimer = 0f;
                    List<Vector3> retryPath = FindPathAStar(transform.position, destination);
                    if (retryPath.Count > 0)
                    {
                        isDirectChasing = false;
                        currentPath = SimplifyPath(retryPath);
                        currentWaypointIndex = 0;
                        Debug.Log("Successfully found path, exiting direct chase mode");
                        return;
                    }
                }
            }
            else if (currentState == State.Wandering)
            {
                destination = wanderTarget;
            }

            if (!isDirectChasing)
            {
                List<Vector3> newPath = FindPathAStar(transform.position, destination);
                if (newPath.Count > 0)
                {
                    currentPath = SimplifyPath(newPath);
                    currentWaypointIndex = 0;
                    for (int i = 0; i < currentPath.Count - 1; i++)
                    {
                        Debug.DrawLine(currentPath[i], currentPath[i + 1], Color.green, pathUpdateInterval);
                    }
                }
                else
                {
                    Debug.LogWarning($"A* failed to find a path from {transform.position} to {destination}");

                    if (currentState == State.Enraged || currentState == State.Triggered)
                    {
                        isDirectChasing = true;
                        directChaseTimer = 0f;
                        currentPath.Clear();
                        Debug.Log("Entering direct chase mode");
                    }
                }
            }
        }

        private void PickWanderTarget()
        {
            float wanderRadius = 10f;
            int attempts = 0;
            const int maxAttempts = 20;

            while (attempts < maxAttempts)
            {
                Vector2 randomCircle = UnityEngine.Random.insideUnitCircle * wanderRadius;
                Vector3 candidate = transform.position + new Vector3(randomCircle.x, 0, randomCircle.y);

                candidate.x = Mathf.Round(candidate.x / gridSize) * gridSize;
                candidate.z = Mathf.Round(candidate.z / gridSize) * gridSize;

                if (!IsObstacle(candidate))
                {
                    wanderTarget = candidate;
                    return;
                }
                attempts++;
            }

            wanderTarget = transform.position;
        }

        private List<Vector3> FindPathAStar(Vector3 start, Vector3 end)
        {
            Debug.Log($"Starting A* pathfinding from {start} to {end}");
            List<Vector3> path = new List<Vector3>();
            List<Node> openSet = new List<Node>();
            HashSet<Vector3> closedSet = new HashSet<Vector3>();

            Node startNode = new Node(SnapToGrid(start), 0, GetDistance(start, end), null);
            openSet.Add(startNode);

            int iterations = 0;
            int maxIterations = 2000;

            while (openSet.Count > 0 && iterations < maxIterations)
            {
                iterations++;
                Node current = GetLowestFCost(openSet);
                openSet.Remove(current);
                closedSet.Add(current.position);

                if (GetDistance(current.position, end) < gridSize * 1.5f)
                {
                    while (current != null)
                    {
                        path.Insert(0, current.position);
                        current = current.parent;
                    }
                    Debug.Log($"A* found path with {path.Count} nodes in {iterations} iterations.");
                    return path;
                }

                foreach (Vector3 neighborPos in GetNeighbors(current.position))
                {
                    Vector3 neighbor = SnapToGrid(neighborPos);
                    if (closedSet.Contains(neighbor) || IsObstacle(neighbor))
                        continue;

                    float newGCost = current.gCost + GetDistance(current.position, neighbor);
                    Node neighborNode = openSet.Find(n => n.position == neighbor);

                    if (neighborNode == null)
                    {
                        neighborNode = new Node(neighbor, newGCost, GetDistance(neighbor, end), current);
                        openSet.Add(neighborNode);
                    }
                    else if (newGCost < neighborNode.gCost)
                    {
                        neighborNode.gCost = newGCost;
                        neighborNode.parent = current;
                    }
                }

                if (openSet.Count > 500)
                {
                    Debug.LogWarning("A* open set too large, trimming");
                    openSet.Sort((a, b) => a.fCost.CompareTo(b.fCost));
                    openSet.RemoveRange(300, openSet.Count - 300);
                }
            }

            if (iterations >= maxIterations)
            {
                Debug.LogWarning("A* exceeded maximum iterations.");
            }
            Debug.Log("A* search exited without finding a valid path.");
            return path;
        }

        private Vector3 SnapToGrid(Vector3 position)
        {
            float x = Mathf.Round(position.x / gridSize) * gridSize;
            float y = position.y;
            float z = Mathf.Round(position.z / gridSize) * gridSize;
            return new Vector3(x, y, z);
        }

        private List<Vector3> GetNeighbors(Vector3 position)
        {
            List<Vector3> neighbors = new List<Vector3>();
            Vector3[] directions = {
                Vector3.forward, Vector3.back, Vector3.left, Vector3.right,
                (Vector3.forward + Vector3.left).normalized, (Vector3.forward + Vector3.right).normalized,
                (Vector3.back + Vector3.left).normalized, (Vector3.back + Vector3.right).normalized
            };

            foreach (Vector3 dir in directions)
            {
                neighbors.Add(position + dir * gridSize);
            }

            return neighbors;
        }

        private bool IsObstacle(Vector3 position)
        {
            return false;
        }

        private float GetDistance(Vector3 a, Vector3 b)
        {
            float baseDist = Vector3.Distance(a, b);

            if (Physics.Raycast(a + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 10f))
            {
                Vector3 normal = hit.normal;
                float slope = Vector3.Angle(normal, Vector3.up);
                float penalty = Mathf.Clamp01(slope / 45f);
                baseDist *= (1f + penalty * 0.5f);
            }

            Vector3 direction = (b - a).normalized;
            if (Mathf.Abs(direction.x) > 0.1f && Mathf.Abs(direction.z) > 0.1f)
            {
                baseDist *= 1.1f;
            }

            return baseDist;
        }

        private Node GetLowestFCost(List<Node> nodes)
        {
            Node lowest = nodes[0];
            foreach (Node node in nodes)
            {
                if (node.fCost < lowest.fCost || (node.fCost == lowest.fCost && node.hCost < lowest.hCost))
                    lowest = node;
            }
            return lowest;
        }

        private void FollowPath()
        {
            if (isDirectChasing)
            {
                DirectChaseTarget();
                return;
            }

            if (currentPath.Count == 0 || currentWaypointIndex >= currentPath.Count) return;

            Vector3 targetWaypoint = currentPath[currentWaypointIndex];
            Vector3 direction = (targetWaypoint - transform.position).normalized;
            direction.y = 0;

            float currentSpeed = (currentState == State.Enraged) ? rageSpeed : walkSpeed;
            float moveStep = currentSpeed * Time.deltaTime;

            rb.MovePosition(transform.position + direction * moveStep);

            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 8f * Time.deltaTime);
            }

            if (Vector3.Distance(transform.position, targetWaypoint) < 0.5f)
            {
                currentWaypointIndex++;
                if (currentState == State.Wandering && currentWaypointIndex >= currentPath.Count)
                {
                    SetState(State.Calm);
                }
            }
        }

        private void DirectChaseTarget()
        {
            if (target == null) return;

            Vector3 targetPosition = target.position;
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;

            float currentSpeed = (currentState == State.Enraged) ? rageSpeed : walkSpeed;
            float moveStep = currentSpeed * Time.deltaTime;

            Vector3 nextPosition = transform.position + direction * moveStep;
            if (!IsObstacle(nextPosition))
            {
                rb.MovePosition(nextPosition);
            }
            else
            {
                Vector3[] alternateDirections = {
                    Quaternion.Euler(0, 30, 0) * direction,
                    Quaternion.Euler(0, -30, 0) * direction,
                    Quaternion.Euler(0, 60, 0) * direction,
                    Quaternion.Euler(0, -60, 0) * direction
                };

                foreach (Vector3 altDir in alternateDirections)
                {
                    Vector3 altPosition = transform.position + altDir.normalized * moveStep;
                    if (!IsObstacle(altPosition))
                    {
                        rb.MovePosition(altPosition);
                        direction = altDir.normalized;
                        break;
                    }
                }
            }

            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 8f * Time.deltaTime);
            }

            Debug.DrawLine(transform.position, targetPosition, Color.red, 0.1f);
        }

        private List<Vector3> SimplifyPath(List<Vector3> path)
        {
            if (path.Count < 3) return path;

            List<Vector3> simplified = new List<Vector3>();
            simplified.Add(path[0]);

            int i = 0;
            while (i < path.Count - 1)
            {
                int next = i + 1;
                for (int j = path.Count - 1; j > i + 1; j--)
                {
                    if (!Physics.Linecast(path[i] + Vector3.up * 0.5f, path[j] + Vector3.up * 0.5f, obstacleLayer))
                    {
                        next = j;
                        break;
                    }
                }
                simplified.Add(path[next]);
                i = next;
            }

            return simplified;
        }

        private void PlaySound(AudioClip clip, bool loop)
        {
            if (clip != null && audioSource != null)
            {
                if (audioSource.clip != clip)
                {
                    audioSource.clip = clip;
                    audioSource.loop = loop;
                    audioSource.Play();
                }
                else if (!audioSource.isPlaying)
                {
                    audioSource.Play();
                }
            }
        }

        private void KillTarget()
        {
            DeathMGR.KillPlayer();
            SetState(State.Calm);
            hasBeenSeen = false;
        }

        private class Node
        {
            public Vector3 position;
            public float gCost;
            public float hCost;
            public float fCost => gCost + hCost;
            public Node parent;

            public Node(Vector3 pos, float g, float h, Node p)
            {
                position = pos;
                gCost = g;
                hCost = h;
                parent = p;
            }
        }
    }
}
