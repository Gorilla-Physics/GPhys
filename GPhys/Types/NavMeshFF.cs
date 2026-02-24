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
using System;
using System.Collections.Generic;
using System.Text;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types
{
    public static class NavMeshFF
    {
        public static NavMeshDataInstance activeInstance;
        public static GameObject navmeshVisualiser;
        public static Material navMeshMaterial;
        public static GameObject navMeshParent;
        public static NavMeshSurface surface;
        public static NavMeshAgent agent;

        public static Vector3[] MeshVerts;
        public static int[] MeshIndecies;

        public static void BakeNavmesh(bool makeVisualiser)
        {
            NavMesh.RemoveAllNavMeshData();
            if (activeInstance.valid)
                activeInstance.Remove();

            navMeshParent = new GameObject("NavMeshParent");
            surface = navMeshParent.AddComponent<NavMeshSurface>();
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.buildHeightMesh = true;
            NavMeshBuildSettings settings = surface.GetBuildSettings();
            settings.agentHeight = 1.0f;
            settings.ledgeDropHeight = 95;
            surface.overrideTileSize = true;
            surface.overrideVoxelSize = true;
            surface.tileSize = 256;
            surface.voxelSize = 0.07f;
            surface.layerMask = LayerMask.GetMask("Gorilla Object");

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
        }

        public static Vector3[] FindPath(Vector3 start, Vector3 end, bool findCloseTo = true)
        {
            Vector3[] path = new Vector3[4];
            NavMeshPath navMeshPath = new NavMeshPath();
            if (agent.enabled)
            {
                if (!agent.isOnNavMesh)
                {
                    NavMeshHit hit67;
                    if (NavMesh.SamplePosition(start, out hit67, int.MaxValue, NavMesh.AllAreas))
                    {
                        agent.Warp(hit67.position);
                    }
                    else {
                        agent.Warp(start);

                    }
                }
                bool pathFound = agent.CalculatePath(end, navMeshPath);
                if (pathFound)
                {
                    path = navMeshPath.corners;
                }
                else if (findCloseTo)
                {
                    NavMeshHit hit;
                    if (NavMesh.SamplePosition(end, out hit, 10.0f, NavMesh.AllAreas))
                    {
                        bool closePathFound = agent.CalculatePath(hit.position, navMeshPath);
                        if (closePathFound)
                        {
                            path = navMeshPath.corners;
                        }
                    }
                }
            }
            return path;
        }

        public static void ExampleFindPath()
        {
            Vector3 start = GTPlayer.Instance.headCollider.transform.position;
            Vector3 end = start + GTPlayer.Instance.headCollider.transform.forward * 10.0f;
            Vector3[] path = FindPath(start, end, true);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Path points:");
            foreach (var point in path)
            {
                sb.AppendLine(point.ToString());
            }
            Debug.Log(sb.ToString());
        }
    }
}
