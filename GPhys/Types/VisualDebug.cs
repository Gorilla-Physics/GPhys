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

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace GPhys.Types
{
    public class VisualDebug : Singleton<VisualDebug>
    {
        public Dictionary<string, SphereDebug> sphereDebugs = new Dictionary<string, SphereDebug>();
        public Dictionary<string, LineDebug> lineDebugs = new Dictionary<string, LineDebug>();
        public Dictionary<string, TextDebug> textDebugs = new Dictionary<string, TextDebug>();

        public class TextDebug
        {
            public GameObject textObj;
            public float duration;
            public float startTime;

            public TextDebug(GameObject obj, float dur)
            {
                textObj = obj;
                duration = dur;
                startTime = Time.time;
            }
        }

        public class LineDebug
        {
            public GameObject lineObj;
            public float duration;
            public float startTime;

            public LineDebug(GameObject obj, float dur)
            {
                lineObj = obj;
                duration = dur;
                startTime = Time.time;
            }
        }

        public class SphereDebug
        {
            public GameObject sphereObj;
            public float duration;
            public float startTime;

            public SphereDebug(GameObject obj, float dur)
            {
                sphereObj = obj;
                duration = dur;
                startTime = Time.time;
            }
        }

        private void Update()
        {
            List<string> keysToRemove = new List<string>();

            foreach (var kvp in sphereDebugs)
            {
                var debug = kvp.Value;
                if (Time.time - debug.startTime > debug.duration)
                {
                    Destroy(debug.sphereObj);
                    keysToRemove.Add(kvp.Key);
                }
            }
            foreach (var kvp in lineDebugs)
            {
                var debug = kvp.Value;
                if (Time.time - debug.startTime > debug.duration)
                {
                    Destroy(debug.lineObj);
                    keysToRemove.Add(kvp.Key);
                }
            }

            foreach (var key in keysToRemove)
            {
                sphereDebugs.Remove(key);
            }
        }

        public void DrawSphere(string key, Vector3 position, float radius = 0.5f, Color? color = null, float duration = 1f)
        {
            if (sphereDebugs.ContainsKey(key))
            {
                var debug = sphereDebugs[key];
                debug.sphereObj.transform.position = position;
                debug.startTime = Time.time;
            }
            else
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.transform.position = position;
                sphere.transform.localScale = Vector3.one * radius * 2f;
                if (color.HasValue)
                {
                    var mat = new Material(Shader.Find("GUI/Text Shader"));
                    mat.color = color.Value;
                    sphere.GetComponent<Renderer>().material = mat;
                }

                sphere.GetComponent<Collider>().enabled = false;

                sphereDebugs.Add(key, new SphereDebug(sphere, duration));
            }
        }

        public void DrawLine(string key, Vector3 start, Vector3 end, Color? color = null, float duration = 1f)
        {
            if (lineDebugs.ContainsKey(key))
            {
                var debug = lineDebugs[key];
                var line = debug.lineObj.GetComponent<LineRenderer>();
                line.SetPosition(0, start);
                line.SetPosition(1, end);
                debug.startTime = Time.time;
            }
            else
            {
                GameObject lineObj = new GameObject("DebugLine");
                var line = lineObj.AddComponent<LineRenderer>();
                line.positionCount = 2;
                line.SetPosition(0, start);
                line.SetPosition(1, end);
                line.startWidth = 0.05f;
                line.endWidth = 0.05f;
                if (color.HasValue)
                {
                    line.material = new Material(Shader.Find("GUI/Text Shader"));
                    line.material.color = color.Value;
                }
                else
                {
                    line.material = new Material(Shader.Find("GUI/Text Shader"));
                    line.material.color = Color.white;
                }
                lineDebugs.Add(key, new LineDebug(lineObj, duration));
            }
        }

        public void DrawText(string key, string text, Vector3 position, Color? color = null, float duration = 1f)
        {
            if (textDebugs.ContainsKey(key))
            {
                var debug = textDebugs[key];
                var tm = debug.textObj.GetComponent<TextMesh>();
                tm.text = text;
                debug.textObj.transform.position = position;
                debug.startTime = Time.time;

                debug.textObj.transform.rotation = Quaternion.LookRotation(debug.textObj.transform.position - Camera.main.transform.position);
                if (color.HasValue)
                    tm.color = color.Value;
            }
            else
            {
                GameObject textObj = new GameObject("DebugText");
                var tm = textObj.AddComponent<TextMesh>();
                tm.text = text;
                tm.fontSize = 32;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.color = color ?? Color.white;
                textObj.transform.position = position;
                textObj.transform.localScale = Vector3.one * 0.2f;
                textDebugs.Add(key, new TextDebug(textObj, duration));
            }
        }
    }
}
