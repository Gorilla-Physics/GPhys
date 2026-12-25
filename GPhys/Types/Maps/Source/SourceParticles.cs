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


using System.Collections.Generic;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        // one SimpleParticle. sizes and speeds stay in source units, sizes are half extents just like over there.
        internal sealed class Puff
        {
            internal Vector3 Position, Velocity;
            internal float Life, Die = 1f, StartSize = 1f, EndSize = 1f, StartAlpha = 1f, EndAlpha, Roll, Spin;
            internal float Gravity, Drag, Bounce = -1f, Length, Fade = 1f;
            internal Color Color = Color.white;
            internal Transform Space;
        }

        private sealed class PuffSheet
        {
            private const int Most = 4096;
            private readonly Mesh mesh = new() { name = "map puffs" };
            private readonly List<Vector3> points = new();
            private readonly List<Color> colors = new();
            private readonly List<Vector2> uvs = new();
            private readonly List<int> triangles = new();
            private readonly Material material;
            private readonly GameObject body;
            internal readonly List<Puff> Puffs = new();

            internal PuffSheet(SourceEntityIO map, string texture, bool additive)
            {
                mesh.MarkDynamic();
                mesh.indexFormat = IndexFormat.UInt32;
                var image = map.visualGeometry?.MapVisual(texture, ".vmt")?.GetTexture(GoldSrcGeometry.BaseMap);
                var shader = image ? Shader.Find("Universal Render Pipeline/Particles/Unlit") : null;
                if (!shader) return;
                material = new Material(shader) { name = texture };
                material.SetTexture("_BaseMap", image);
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", additive ? 2f : 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
                body = new GameObject("map puffs " + texture);
                body.transform.SetParent(map.transform, false);
                body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                body.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = body.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            internal void Add(Puff puff)
            {
                if (Puffs.Count >= Most) Puffs.RemoveAt(0);
                Puffs.Add(puff);
            }

            internal void Step(float dt)
            {
                for (int i = Puffs.Count - 1; i >= 0; i--)
                {
                    var puff = Puffs[i];
                    puff.Life += dt;
                    if (puff.Life >= puff.Die || puff.Space is not null && !puff.Space)
                    {
                        Puffs.RemoveAt(i);
                        continue;
                    }
                    puff.Roll += puff.Spin * dt;
                    puff.Velocity.y -= puff.Gravity * dt;
                    if (puff.Drag > 0f) puff.Velocity *= Mathf.Max(0f, 1f - puff.Drag * dt);
                    Vector3 move = puff.Velocity * (dt * SourceBsp.Units);
                    if (puff.Bounce >= 0f && move.sqrMagnitude > 1e-10f && Physics.Raycast(puff.Position, move.normalized, out var hit,
                        move.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        puff.Position = hit.point + hit.normal * .002f;
                        puff.Velocity = Vector3.Reflect(puff.Velocity, hit.normal) * puff.Bounce;
                        if (hit.normal.y > .5f && Mathf.Abs(puff.Velocity.y) < 48f) puff.Velocity = Vector3.zero;
                    }
                    else puff.Position += move;
                }
            }

            internal void Draw(Transform eye)
            {
                if (!body) return;
                bool any = Puffs.Count > 0 && eye;
                if (body.activeSelf != any) body.SetActive(any);
                if (!any) return;
                points.Clear();
                colors.Clear();
                uvs.Clear();
                triangles.Clear();
                Vector3 right = eye.right, up = eye.up;
                foreach (var puff in Puffs)
                {
                    float t = Mathf.Clamp01(puff.Life / puff.Die), size = Mathf.Lerp(puff.StartSize, puff.EndSize, t) * SourceBsp.Units;
                    float alpha = Mathf.Lerp(puff.StartAlpha, puff.EndAlpha, t) * puff.Fade;
                    if (alpha <= 0f || size <= 0f) continue;
                    Vector3 at = puff.Space ? puff.Space.TransformPoint(puff.Position) : puff.Position, x, y;
                    if (puff.Length > 0f)
                    {
                        y = puff.Velocity * (puff.Length * SourceBsp.Units * .5f);
                        x = Vector3.Cross(y, at - eye.position).normalized * size;
                        at -= y;
                    }
                    else
                    {
                        float roll = puff.Roll * Mathf.Deg2Rad, c = Mathf.Cos(roll) * size, s = Mathf.Sin(roll) * size;
                        x = right * c + up * s;
                        y = up * c - right * s;
                    }
                    int first = points.Count;
                    points.Add(at - x - y);
                    points.Add(at - x + y);
                    points.Add(at + x + y);
                    points.Add(at + x - y);
                    var color = puff.Color;
                    color.a = alpha;
                    for (int i = 0; i < 4; i++) colors.Add(color);
                    uvs.Add(new Vector2(0, 0));
                    uvs.Add(new Vector2(0, 1));
                    uvs.Add(new Vector2(1, 1));
                    uvs.Add(new Vector2(1, 0));
                    triangles.Add(first);
                    triangles.Add(first + 1);
                    triangles.Add(first + 2);
                    triangles.Add(first);
                    triangles.Add(first + 2);
                    triangles.Add(first + 3);
                }
                mesh.Clear();
                mesh.SetVertices(points);
                mesh.SetColors(colors);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
            }

            internal void Drop()
            {
                if (body) Destroy(body);
                if (material) Destroy(material);
                Destroy(mesh);
            }
        }

        private readonly Dictionary<(string, bool), PuffSheet> puffSheets = new();

        // AddParticle. fill in the rest yourself.
        internal Puff AddPuff(string texture, Vector3 at, bool additive = true)
        {
            if (!puffSheets.TryGetValue((texture, additive), out var sheet))
                puffSheets.Add((texture, additive), sheet = new PuffSheet(this, texture, additive));
            var puff = new Puff { Position = at };
            sheet.Add(puff);
            return puff;
        }

        internal int PuffCount(string texture)
        {
            int count = 0;
            foreach (var (key, sheet) in puffSheets) if (key.Item1 == texture) count += sheet.Puffs.Count;
            return count;
        }

        private void UpdatePuffs(float dt)
        {
            if (puffSheets.Count == 0) return;
            var eye = PlayerEye;
            foreach (var sheet in puffSheets.Values)
            {
                if (dt > 0f) sheet.Step(dt);
                sheet.Draw(eye);
            }
        }

        private void DropPuffs()
        {
            foreach (var sheet in puffSheets.Values) sheet.Drop();
            puffSheets.Clear();
        }

        // TimedEvent, for "n of these a second" without drifting.
        internal struct Pulse
        {
            private float due;
            internal bool Next(ref float dt, float rate)
            {
                if (rate <= 0f) return false;
                if (due > dt)
                {
                    due -= dt;
                    return false;
                }
                dt -= due;
                due = 1f / rate;
                return true;
            }
        }
    }
}
