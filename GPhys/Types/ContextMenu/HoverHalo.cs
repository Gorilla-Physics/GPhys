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
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GPhys.Types
{
    internal sealed class HoverHalo : IDisposable
    {
        private const int Rings = 3, Around = 12;
        private const float Blur = 2f;

        private readonly List<(Renderer renderer, int parts)> drawn = new();
        private readonly CommandBuffer commands = new() { name = "hover halo" };
        private Material solid, eraser, copy;
        private GameObject last;

        internal static Color Colour(float t) => new((200f + Mathf.Sin(t * 50f) * 55f) / 255f, (200f + Mathf.Sin(t * 20f) * 55f) / 255f, (200f + Mathf.Cos(t * 60f) * 55f) / 255f);

        private bool Setup()
        {
            if (solid) return true;
            var flat = Shader.Find("Hidden/Internal-Colored");
            var sprite = Shader.Find("Sprites/Default");
            if (!flat || !sprite) return false;
            solid = Flat(flat, BlendMode.One);
            eraser = Flat(flat, BlendMode.One);
            eraser.color = new Color(1f, 1f, 1f, 0f);
            copy = new Material(sprite) { hideFlags = HideFlags.HideAndDontSave };
            return true;
        }

        private static Material Flat(Shader shader, BlendMode from)
        {
            var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, color = Color.white };
            m.SetInt("_SrcBlend", (int)from);
            m.SetInt("_DstBlend", (int)BlendMode.Zero);
            m.SetInt("_Cull", (int)CullMode.Off);
            m.SetInt("_ZWrite", 0);
            m.SetInt("_ZTest", (int)CompareFunction.Always);
            return m;
        }

        private void Find(GameObject target)
        {
            if (target == last) return;
            last = target;
            drawn.Clear();
            foreach (var r in target.GetComponentsInChildren<Renderer>())
            {
                var mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh : r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                if (mesh) drawn.Add((r, mesh.subMeshCount));
            }
        }

        internal void Paint(GameObject target, Camera camera, Pose from, int width, int height, float time)
        {
            if (!target || !camera || !Setup()) return;
            Find(target);
            var shape = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var glow = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var before = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = false;
                var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(from.position, from.rotation, Vector3.one).inverse;
                Draw(shape, true, solid, view, camera.projectionMatrix);

                RenderTexture.active = glow;
                // white with no alpha: the smear only builds up alpha then, and the edges don't go dark.
                GL.Clear(false, true, new Color(1f, 1f, 1f, 0f));
                Smear(shape, width, height);
                // cut it out of its own glow so only the outline is left.
                Draw(glow, false, eraser, view, camera.projectionMatrix);

                RenderTexture.active = before;
                var colour = Colour(time);
                Begin(glow, width, height);
                WeaponSelection.Quad(glow, new Rect(0f, 0f, width, height), new Rect(0f, 0f, width, height), colour);
                End();
            }
            finally
            {
                RenderTexture.active = before;
                GL.sRGBWrite = srgb;
                RenderTexture.ReleaseTemporary(shape);
                RenderTexture.ReleaseTemporary(glow);
            }
        }

        private void Draw(RenderTexture into, bool clear, Material material, Matrix4x4 view, Matrix4x4 projection)
        {
            commands.Clear();
            commands.SetRenderTarget(into);
            if (clear) commands.ClearRenderTarget(false, true, Color.clear);
            commands.SetViewProjectionMatrices(view, projection);
            foreach (var (r, parts) in drawn)
            {
                if (!r || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                for (int i = 0; i < parts; i++) commands.DrawRenderer(r, material, i, 0);
            }
            Graphics.ExecuteCommandBuffer(commands);
        }

        private void Smear(Texture shape, int width, int height)
        {
            float reach = Blur * 2f * Mathf.Max(1f, height / 1080f);
            var all = new Rect(0f, 0f, width, height);
            Begin(shape, width, height);
            for (int ring = Rings; ring > 0; ring--)
                for (int i = 0; i < Around; i++)
                {
                    float angle = (i + ring * .5f) * Mathf.PI * 2f / Around, far = reach * ring / Rings;
                    WeaponSelection.Quad(shape, new Rect(Mathf.Cos(angle) * far, Mathf.Sin(angle) * far, width, height), all, new Color(1f, 1f, 1f, .16f));
                }
            End();
        }

        private void Begin(Texture texture, int width, int height)
        {
            copy.mainTexture = texture;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, width, height, 0f);
            WeaponSelection.Begin(copy);
        }

        private static void End()
        {
            GL.End();
            GL.PopMatrix();
        }

        public void Dispose()
        {
            commands.Dispose();
            foreach (var m in new[] { solid, eraser, copy }) if (m) Object.Destroy(m);
        }
    }
}
