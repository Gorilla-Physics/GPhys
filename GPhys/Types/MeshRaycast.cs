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
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public static class MeshRaycast
    {
        public static bool Raycast(this Mesh mesh, Ray ray, out RaycastHit hit, float maxDistance = Mathf.Infinity)
        {
            hit = default;
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            bool found = false;
            float closest = maxDistance;

            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 v0 = vertices[triangles[i]];
                Vector3 v1 = vertices[triangles[i + 1]];
                Vector3 v2 = vertices[triangles[i + 2]];

                if (Physics.Raycast(ray, out var temp, maxDistance) &&
                    IntersectTriangle(ray, v0, v1, v2, out float dist) && dist < closest)
                {
                    closest = dist;
                    hit = temp;
                    found = true;
                }
            }
            return found;
        }

        private static bool IntersectTriangle(Ray ray, Vector3 v0, Vector3 v1, Vector3 v2, out float distance)
        {
            distance = 0f;
            Vector3 e1 = v1 - v0;
            Vector3 e2 = v2 - v0;
            Vector3 p = Vector3.Cross(ray.direction, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-6f) return false;

            float inv = 1f / det;
            Vector3 t = ray.origin - v0;
            float u = Vector3.Dot(t, p) * inv;
            if (u < 0 || u > 1) return false;

            Vector3 q = Vector3.Cross(t, e1);
            float v = Vector3.Dot(ray.direction, q) * inv;
            if (v < 0 || u + v > 1) return false;

            distance = Vector3.Dot(e2, q) * inv;
            return distance > 0;
        }
    }
}
