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
using UnityEngine;
using UnityEngine.AI;

public class FollowerNpc : MonoBehaviour
{
    public Transform Target;
    public float RepathInterval = 0.2f;
    public float StopDistance = 0.3f;
    public Bounds Forbidden;
    public Vector3 SideNormal = Vector3.right;

    public float DistanceWalked { get; private set; }
    public float ClosestDistance { get; private set; } = float.MaxValue;
    public int MaxCorners { get; private set; }
    public int FramesInsideForbidden { get; private set; }
    public int SideChanges { get; private set; }

    private NavMeshAgent m_Agent;
    private float m_NextRepath;
    private Vector3 m_LastPosition;
    private int m_Side;

    public NavMeshAgent Agent => m_Agent;

    public void Setup(int agentTypeId, float radius, float height, float speed)
    {
        m_Agent = gameObject.AddComponent<NavMeshAgent>();
        m_Agent.agentTypeID = agentTypeId;
        m_Agent.radius = radius;
        m_Agent.height = height;
        m_Agent.speed = speed;
        m_Agent.acceleration = 8.0f;
        m_Agent.angularSpeed = 720.0f;
        m_Agent.stoppingDistance = StopDistance;
        m_Agent.autoBraking = true;
        m_Agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
        m_LastPosition = transform.position;
        m_Side = SideOf(transform.position);
    }

    private int SideOf(Vector3 position) => System.Math.Sign(Vector3.Dot(position - Forbidden.center, SideNormal));

    private void Update()
    {
        if (m_Agent == null || Target == null || !m_Agent.isOnNavMesh) return;
        if (Time.time >= m_NextRepath)
        {
            m_NextRepath = Time.time + RepathInterval;
            Vector3 goal = Target.position;
            if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 1.0f, m_Agent.areaMask)) goal = hit.position;
            m_Agent.SetDestination(goal);
        }
    }

    private void LateUpdate()
    {
        if (m_Agent == null || Target == null) return;
        Vector3 position = transform.position;
        DistanceWalked += Vector3.Distance(new Vector3(position.x, 0, position.z), new Vector3(m_LastPosition.x, 0, m_LastPosition.z));
        m_LastPosition = position;

        Vector3 toTarget = Target.position - position;
        toTarget.y = 0;
        ClosestDistance = Mathf.Min(ClosestDistance, toTarget.magnitude);
        if (m_Agent.hasPath) MaxCorners = Mathf.Max(MaxCorners, m_Agent.path.corners.Length);

        if (Forbidden.Contains(new Vector3(position.x, Forbidden.center.y, position.z))) FramesInsideForbidden++;
        int side = SideOf(position);
        if (side != 0 && side != m_Side)
        {
            if (m_Side != 0) SideChanges++;
            m_Side = side;
        }

        if (m_Agent.velocity.sqrMagnitude < 0.04f && toTarget.sqrMagnitude > 1e-4f)
        {
            Quaternion look = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 540.0f * Time.deltaTime);
        }
    }
}
