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

using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    public class VisualDebug : Singleton<VisualDebug>
    {
        private struct LineCmd
        {
            public Vector3 start, end;
            public Color color;
        }

        private struct SphereCmd
        {
            public Vector3 position;
            public float radius;
            public Color color;
        }

        private struct CubeCmd
        {
            public Vector3 position;
            public float size;
            public Color color;
        }

        private struct TextCmd
        {
            public string text;
            public Vector3 position;
            public Color color;
        }

        private readonly List<LineCmd> _lines = new();
        private readonly List<SphereCmd> _spheres = new();
        private readonly List<CubeCmd> _cubes = new();
        private readonly List<TextCmd> _texts = new();

        private readonly List<(GameObject go, LineRenderer lr, Material mat)> _linePool = new();
        private readonly List<(GameObject go, Renderer rend, Material mat)> _spherePool = new();
        private readonly List<(GameObject go, Renderer rend, Material mat)> _cubePool = new();
        private readonly List<(GameObject go, TextMesh tm)> _textPool = new();

        private static readonly string _shader = "GUI/Text Shader";

        public void DrawLine(Vector3 start, Vector3 end, Color? color = null)
            => _lines.Add(new LineCmd { start = start, end = end, color = color ?? Color.white });

        public void DrawSphere(Vector3 position, float radius = 0.5f, Color? color = null)
            => _spheres.Add(new SphereCmd { position = position, radius = radius, color = color ?? Color.white });

        public void DrawCube(Vector3 position, float size = 0.5f, Color? color = null)
            => _cubes.Add(new CubeCmd { position = position, size = size, color = color ?? Color.white });

        public void DrawText(string text, Vector3 position, Color? color = null)
            => _texts.Add(new TextCmd { text = text, position = position, color = color ?? Color.white });

        private void LateUpdate()
        {
            FlushLines();
            FlushMeshes(_spheres, _spherePool, PrimitiveType.Sphere,
                (cmd) => (cmd.position, Vector3.one * cmd.radius * 2f, cmd.color));
            FlushMeshes(_cubes, _cubePool, PrimitiveType.Cube,
                (cmd) => (cmd.position, Vector3.one * cmd.size * 2f, cmd.color));
            FlushTexts();

            _lines.Clear();
            _spheres.Clear();
            _cubes.Clear();
            _texts.Clear();
        }

        private void FlushLines()
        {
            while (_linePool.Count < _lines.Count)
            {
                var go = new GameObject("DebugLine");
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = lr.endWidth = 0.05f;
                var mat = new Material(Shader.Find(_shader));
                lr.material = mat;
                _linePool.Add((go, lr, mat));
            }

            for (int i = 0; i < _lines.Count; i++)
            {
                var (go, lr, mat) = _linePool[i];
                var cmd = _lines[i];
                go.SetActive(true);
                lr.SetPosition(0, cmd.start);
                lr.SetPosition(1, cmd.end);
                mat.color = cmd.color;
            }

            for (int i = _lines.Count; i < _linePool.Count; i++)
                _linePool[i].go.SetActive(false);
        }

        private void FlushMeshes<T>(
            List<T> cmds,
            List<(GameObject go, Renderer rend, Material mat)> pool,
            PrimitiveType primitive,
            System.Func<T, (Vector3 pos, Vector3 scale, Color color)> unpack)
        {
            while (pool.Count < cmds.Count)
            {
                var go = GameObject.CreatePrimitive(primitive);
                var rend = go.GetComponent<Renderer>();
                var mat = new Material(Shader.Find(_shader));
                rend.material = mat;
                go.GetComponent<Collider>().enabled = false;
                pool.Add((go, rend, mat));
            }

            for (int i = 0; i < cmds.Count; i++)
            {
                var (go, rend, mat) = pool[i];
                var (pos, scale, color) = unpack(cmds[i]);
                go.SetActive(true);
                go.transform.position = pos;
                go.transform.localScale = scale;
                mat.color = color;
            }

            for (int i = cmds.Count; i < pool.Count; i++)
                pool[i].go.SetActive(false);
        }

        private void FlushTexts()
        {
            while (_textPool.Count < _texts.Count)
            {
                var go = new GameObject("DebugText");
                var tm = go.AddComponent<TextMesh>();
                tm.fontSize = 32;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                go.transform.localScale = Vector3.one * 0.2f;
                _textPool.Add((go, tm));
            }

            var cam = Camera.main;
            for (int i = 0; i < _texts.Count; i++)
            {
                var (go, tm) = _textPool[i];
                var cmd = _texts[i];
                go.SetActive(true);
                tm.text = cmd.text;
                tm.color = cmd.color;
                go.transform.position = cmd.position;
                if (cam != null)
                    go.transform.rotation = Quaternion.LookRotation(
                        cmd.position - cam.transform.position);
            }

            for (int i = _texts.Count; i < _textPool.Count; i++)
                _textPool[i].go.SetActive(false);
        }
    }
}