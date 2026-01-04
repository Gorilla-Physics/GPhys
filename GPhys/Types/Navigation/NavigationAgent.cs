using GPhys.Types;
using GPhys.Types.Navigation;

using GPhys.Types.Navigation;

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Navigation
{
    [System.Serializable]
    public class NavigationAgent
    {
        private float moveSpeed = 3.5f;
        private float rotationSpeed = 120f;
        private float stoppingDistance = 0.5f;
        private float pathUpdateInterval = 0.5f;

        private float avoidanceRadius = 1f;
        private float avoidanceForce = 2f;
        private LayerMask avoidanceLayers = ~0;

        private bool showDebugPath = true;
        private Color pathColor = Color.yellow;

        private Transform agentTransform;
        private Rigidbody agentRigidbody;
        private Vector3 destination;
        private List<Vector3> currentPath;
        private int currentPathIndex;
        private bool hasDestination;
        private float lastPathUpdateTime;

        public System.Action OnDestinationReached;
        public System.Action OnPathNotFound;

        public void Initialize(Transform transform, Rigidbody rigidbody = null)
        {
            agentTransform = transform;
            agentRigidbody = rigidbody;
            currentPath = new List<Vector3>();
        }

        public bool SetDestination(Vector3 target)
        {
            destination = target;

            if (!PhysicsNavigation.Instance.IsGenerated)
            {
                Debug.LogWarning("NavigationAgent: Cannot set destination - navigation not generated");
                return false;
            }

            List<Vector3> path = PhysicsNavigation.Instance.FindPath(agentTransform.position, destination);

            if (path != null && path.Count > 0)
            {
                currentPath = path;
                currentPathIndex = 0;
                hasDestination = true;
                lastPathUpdateTime = Time.time;

                if (showDebugPath)
                    DebugDrawPath();

                return true;
            }
            else
            {
                hasDestination = false;
                OnPathNotFound?.Invoke();
                return false;
            }
        }

        public void UpdateMovement()
        {
            if (!hasDestination || currentPath == null || currentPath.Count == 0)
                return;

            if (Time.time - lastPathUpdateTime > pathUpdateInterval)
            {
                RecalculatePath();
            }

            MoveAlongPath();
        }

        private void RecalculatePath()
        {
            List<Vector3> newPath = PhysicsNavigation.Instance.FindPath(agentTransform.position, destination);

            if (newPath != null && newPath.Count > 0)
            {
                currentPath = newPath;
                currentPathIndex = 0;
                lastPathUpdateTime = Time.time;

                if (showDebugPath)
                    DebugDrawPath();
            }
        }

        private void MoveAlongPath()
        {
            if (currentPathIndex >= currentPath.Count)
            {
                hasDestination = false;
                OnDestinationReached?.Invoke();
                return;
            }

            Vector3 targetPoint = currentPath[currentPathIndex];
            Vector3 currentPos = agentTransform.position;

            float distanceToWaypoint = Vector3.Distance(currentPos, targetPoint);

            if (distanceToWaypoint < stoppingDistance)
            {
                currentPathIndex++;
                return;
            }

            Vector3 moveDirection = (targetPoint - currentPos).normalized;

            Vector3 avoidanceForce = CalculateAvoidance();
            moveDirection = (moveDirection + avoidanceForce).normalized;

            if (agentRigidbody != null)
            {
                Vector3 targetVelocity = moveDirection * moveSpeed;
                agentRigidbody.velocity = new Vector3(targetVelocity.x, agentRigidbody.velocity.y, targetVelocity.z);
            }
            else
            {
                agentTransform.position += moveDirection * moveSpeed * Time.deltaTime;
            }

            if (moveDirection != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
                agentTransform.rotation = Quaternion.RotateTowards(
                    agentTransform.rotation,
                    targetRotation,
                    rotationSpeed * Time.deltaTime
                );
            }
        }

        private Vector3 CalculateAvoidance()
        {
            Vector3 avoidance = Vector3.zero;

            Collider[] obstacles = Physics.OverlapSphere(agentTransform.position, avoidanceRadius, avoidanceLayers);

            foreach (var obstacle in obstacles)
            {
                if (obstacle.transform == agentTransform)
                    continue;

                Vector3 directionToObstacle = obstacle.transform.position - agentTransform.position;
                float distance = directionToObstacle.magnitude;

                if (distance > 0 && distance < avoidanceRadius)
                {
                    Vector3 avoidDirection = -directionToObstacle.normalized;
                    float avoidStrength = (1f - distance / avoidanceRadius) * avoidanceForce;
                    avoidance += avoidDirection * avoidStrength;
                }
            }

            return avoidance;
        }

        private void DebugDrawPath()
        {
            if (currentPath == null || currentPath.Count < 2)
                return;

            VisualDebug debugger = VisualDebug.Instance;
            if (debugger == null)
                return;

            for (int i = 0; i < currentPath.Count - 1; i++)
            {
                debugger.DrawLine($"agent_path_{i}", currentPath[i], currentPath[i + 1], pathColor, 2f);
            }

            if (currentPathIndex < currentPath.Count)
            {
                debugger.DrawSphere("agent_target", currentPath[currentPathIndex], 0.3f, Color.red, 2f);
            }
        }

        public void Stop()
        {
            hasDestination = false;
            currentPath?.Clear();

            if (agentRigidbody != null)
            {
                agentRigidbody.velocity = Vector3.zero;
            }
        }

        public bool HasReachedDestination()
        {
            if (!hasDestination)
                return true;

            return Vector3.Distance(agentTransform.position, destination) < stoppingDistance;
        }

        public Vector3 Destination => destination;
        public bool HasDestination => hasDestination;
        public float MoveSpeed { get => moveSpeed; set => moveSpeed = value; }
        public float StoppingDistance { get => stoppingDistance; set => stoppingDistance = value; }
        public Vector3 Velocity => agentRigidbody != null ? agentRigidbody.velocity : Vector3.zero;
    }
}