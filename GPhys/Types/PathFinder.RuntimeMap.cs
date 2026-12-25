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
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types
{
    public partial class PathFinder
    {
        private static int bakeRequest;

        internal static NavMeshDataInstance RegisterMapNavigation(NavMeshData data)
        {
            if (!data) throw new InvalidOperationException("The map has no navigation data.");
            var instance = NavMesh.AddNavMeshData(data);
            if (!instance.valid) throw new InvalidOperationException("The map's navigation data could not be registered.");

            ++bakeRequest;
            if (surface && surface.isActiveAndEnabled && surface.navMeshData) surface.RemoveData();

            var triangulation = NavMesh.CalculateTriangulation();
            MeshVerts = triangulation.vertices;
            MeshIndecies = triangulation.indices;
            Nodes = new List<PathNode>();
            GenerateNodesFromMesh();
            if (Nodes.Count > 0) GenerateAirNodes();
            return instance;
        }

        internal static async Task<RuntimeMapNavigation> BakeRuntimeMapAsync(Transform root, NavMeshBuildSettings settings,
            IEnumerable<BoxCollider> blockedAreas, Func<Collider, bool> include = null)
        {
            var sources = new List<NavMeshBuildSource>();
            int layers = 1 << root.gameObject.layer;
            if (include != null) layers |= Physics.IgnoreRaycastLayer;
            NavMeshBuilder.CollectSources(root, layers, NavMeshCollectGeometry.PhysicsColliders,
                0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(source => source.component is Collider collider &&
                (collider.attachedRigidbody || include != null && !include(collider)));
            var colliders = root.GetComponentsInChildren<MeshCollider>();
            if (sources.Count == 0 || colliders.Length == 0)
                throw new InvalidOperationException("The imported map has no static collision for navigation.");
            foreach (var area in blockedAreas)
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.ModifierBox,
                    transform = Matrix4x4.TRS(area.transform.TransformPoint(area.center), area.transform.rotation, Vector3.one),
                    size = Vector3.Scale(area.size, area.transform.lossyScale),
                    area = NavMesh.GetAreaFromName("Not Walkable")
                });

            var bounds = colliders[0].bounds;
            foreach (var collider in colliders) bounds.Encapsulate(collider.bounds);
            bounds.Expand(2f);
            var result = new RuntimeMapNavigation(new NavMeshData(settings.agentTypeID) { name = root.name + " navigation" });
            try
            {
                await Awaitable.FromAsyncOperation(NavMeshBuilder.UpdateNavMeshDataAsync(result.Data, settings, sources, bounds));
                result.Activate();
                return result;
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }

        private static float airLinkDistance = 24f;

        internal sealed class RuntimeMapNavigation : IDisposable
        {
            internal readonly NavMeshData Data;
            private NavMeshDataInstance instance;
            private Vector3[] previousVertices;
            private int[] previousIndices;
            private List<PathNode> previousNodes;
            private float previousAirLinkDistance;
            private bool restoreSurface;
            private bool disposed;

            internal RuntimeMapNavigation(NavMeshData data) => Data = data;

            internal void Activate()
            {
                previousVertices = MeshVerts;
                previousIndices = MeshIndecies;
                previousNodes = Nodes;
                previousAirLinkDistance = airLinkDistance;
                airLinkDistance = 24f;
                restoreSurface = surface && surface.isActiveAndEnabled && surface.navMeshData;
                instance = RegisterMapNavigation(Data);
            }

            internal void InstallNodes(List<PathNode> nodes, float linkDistance)
            {
                if (!instance.valid || disposed) throw new InvalidOperationException("map navigation is inactive");
                Nodes = nodes;
                airLinkDistance = linkDistance;
                _nodeGridCount = -1;
            }

            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                if (instance.valid) instance.Remove();
                if (previousNodes != null)
                {
                    if (restoreSurface && surface && surface.isActiveAndEnabled) surface.AddData();
                    MeshVerts = previousVertices;
                    MeshIndecies = previousIndices;
                    Nodes = previousNodes;
                    airLinkDistance = previousAirLinkDistance;
                    _nodeGridCount = -1;
                }
                if (Application.isPlaying) UnityEngine.Object.Destroy(Data);
                else UnityEngine.Object.DestroyImmediate(Data);
            }
        }
    }
}
