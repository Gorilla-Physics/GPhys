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

namespace GPhys.Types.Objects
{
    // CTempEnts::EjectBrass. it only ever touches the world, so it can't shove anything around.
    internal sealed class ShellCasing : MonoBehaviour
    {
        const float HU = HL2FXLibrary.HU;
        const int MaxShells = 48;

        internal enum Kind { Pistol, Rifle, Shotgun }

        static readonly Mesh[] meshes = new Mesh[2];
        static Material brass;
        static int alive;

        Vector3 velocity, spin;
        float dieAt;
        int clinks;
        bool resting;
        Kind kind;

        internal static void Eject(Kind kind, Vector3 position, Vector3 forward, Vector3 up, Vector3 baseVelocity,
            Mesh mesh = null, Material[] materials = null, Material spare = null)
        {
            if (alive >= MaxShells) return;
            if (!mesh)
            {
                mesh = Casing(kind);
                if (!brass) brass = PrecacheAsset<Material>("assets/bundledassets/gphys/models/hassasin/brass.mat");
                materials = new[] { brass ? brass : spare };
            }

            var go = new GameObject("ShellCasing");
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, up));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            var shell = go.AddComponent<ShellCasing>();
            shell.kind = kind;
            shell.dieAt = Time.time + Random.Range(1f, 2f);
            Vector3 right = Vector3.Cross(up, forward).normalized;
            shell.velocity = baseVelocity + (right * Random.Range(150f, 200f) + forward * Random.Range(-64f, 64f) + up * Random.Range(0f, 64f)) * HU;
            shell.spin = new Vector3(Random.Range(-1024f, 1024f), Random.Range(-1024f, 1024f), Random.Range(-1024f, 1024f));
        }

        // hl2vr never shipped an empty one, so it gets a little tube.
        static Mesh Casing(Kind kind)
        {
            int slot = kind == Kind.Rifle ? 1 : 0;
            if (meshes[slot]) return meshes[slot];
            float radius = kind == Kind.Rifle ? .004f : .005f, half = kind == Kind.Rifle ? .015f : .0095f;
            const int Sides = 10;
            var verts = new Vector3[Sides * 4 + 2];
            var tris = new System.Collections.Generic.List<int>();
            for (int i = 0; i < Sides; i++)
            {
                float angle = i * Mathf.PI * 2f / Sides;
                var ring = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
                verts[i] = verts[i + Sides * 2] = ring - Vector3.forward * half;
                verts[i + Sides] = verts[i + Sides * 3] = ring + Vector3.forward * half;
                int next = (i + 1) % Sides;
                tris.AddRange(new[] { i, next, i + Sides, next, next + Sides, i + Sides });
                tris.AddRange(new[] { Sides * 4, next + Sides * 2, i + Sides * 2, Sides * 4 + 1, i + Sides * 3, next + Sides * 3 });
            }
            verts[Sides * 4] = Vector3.back * half;
            verts[Sides * 4 + 1] = Vector3.forward * (half * .4f);
            var mesh = new Mesh { name = "casing " + kind, vertices = verts, uv = new Vector2[verts.Length] };
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return meshes[slot] = mesh;
        }

        void OnEnable() => alive++;
        void OnDisable() => alive--;

        void Update()
        {
            float left = dieAt - Time.time;
            if (left <= 0f) { Destroy(gameObject); return; }
            transform.localScale = Vector3.one * Mathf.Clamp01(left * 4f);
            if (resting) return;

            float dt = Time.deltaTime;
            velocity += Physics.gravity * dt;
            transform.Rotate(spin * dt, Space.Self);
            Vector3 from = transform.position, step = velocity * dt;
            float length = step.magnitude;
            if (length < 1e-6f) return;
            if (!Physics.Raycast(from, step / length, out var hit, length, HL2FXLibrary.Instance.collisionMask, QueryTriggerInteraction.Ignore) || hit.rigidbody)
            {
                WaterEffects.Bullet(from, from + step, .5f, 1f);
                transform.position = from + step;
                return;
            }

            transform.position = hit.point + hit.normal * .005f;
            if (clinks++ < 2 && velocity.magnitude > 1f)
            {
                var clip = GSounds.Get((kind == Kind.Shotgun ? "shotgun_shell" : "pl_shell") + Random.Range(1, 4));
                if (clip) AudioSource.PlayClipAtPoint(clip, hit.point, .5f);
            }
            if (hit.normal.y > .9f && velocity.y <= 0f && velocity.y >= Physics.gravity.y * dt * 3f - .3f)
            {
                resting = true;
                transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, hit.normal) + transform.right * .001f, hit.normal);
                return;
            }
            velocity = Vector3.Reflect(velocity, hit.normal) * .5f;
            spin *= .5f;
        }
    }
}
