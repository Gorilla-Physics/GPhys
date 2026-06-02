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
using System.Diagnostics;
using UnityEngine;

namespace GPhys.Types
{
    public class VisualDebug : Singleton<VisualDebug>
    {
        private Dictionary<string, MeshDebug> meshDebugs = new Dictionary<string, MeshDebug>();
        private Dictionary<string, LineDebug> lineDebugs = new Dictionary<string, LineDebug>();
        private Dictionary<string, TextDebug> textDebugs = new Dictionary<string, TextDebug>();

        private class TextDebug
        {
            public GameObject textObj;
            public int lastFrameUsed;
        }

        private class LineDebug
        {
            public GameObject lineObj;
            public int lastFrameUsed;
        }

        private class MeshDebug
        {
            public GameObject sphereObj;
            public int lastFrameUsed;
        }

        private void LateUpdate()
        {
            int currentFrame = Time.frameCount;
            List<string> keysToRemove = new List<string>();

            foreach (var kvp in meshDebugs)
            {
                if (kvp.Value.lastFrameUsed < currentFrame)
                {
                    Destroy(kvp.Value.sphereObj);
                    keysToRemove.Add(kvp.Key);
                }
            }
            foreach (var key in keysToRemove)
                meshDebugs.Remove(key);

            keysToRemove.Clear();

            foreach (var kvp in lineDebugs)
            {
                if (kvp.Value.lastFrameUsed < currentFrame)
                {
                    Destroy(kvp.Value.lineObj);
                    keysToRemove.Add(kvp.Key);
                }
            }
            foreach (var key in keysToRemove)
                lineDebugs.Remove(key);

            keysToRemove.Clear();

            foreach (var kvp in textDebugs)
            {
                if (kvp.Value.lastFrameUsed < currentFrame)
                {
                    Destroy(kvp.Value.textObj);
                    keysToRemove.Add(kvp.Key);
                }
            }
            foreach (var key in keysToRemove)
                textDebugs.Remove(key);
        }

        public void DrawSphere(Vector3 position, float radius = 0.5f, Color? color = null)
        {
            var stackTrace = new StackTrace(true);
            var frame = stackTrace.GetFrame(1);
            var method = frame.GetMethod();
            string typeName = method.DeclaringType != null ? method.DeclaringType.FullName : "UnknownType";
            string methodName = method.Name;
            int lineNumber = frame.GetFileLineNumber();
            string key = $"{typeName}.{methodName}.{lineNumber}";

            if (meshDebugs.ContainsKey(key))
            {
                var debug = meshDebugs[key];
                debug.sphereObj.transform.position = position;
                debug.sphereObj.transform.localScale = Vector3.one * radius * 2f;
                debug.lastFrameUsed = Time.frameCount;
                if (color.HasValue)
                    debug.sphereObj.GetComponent<Renderer>().material.color = color.Value;
            }
            else
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.transform.position = position;
                sphere.transform.localScale = Vector3.one * radius * 2f;
                var mat = new Material(Shader.Find("GUI/Text Shader"));
                mat.color = color ?? Color.white;
                sphere.GetComponent<Renderer>().material = mat;
                sphere.GetComponent<Collider>().enabled = false;

                meshDebugs.Add(key, new MeshDebug { sphereObj = sphere, lastFrameUsed = Time.frameCount });
            }
        }

        public void DrawCube(Vector3 position, float radius, Color? color = null)
        {
            var stackTrace = new StackTrace(true);
            var frame = stackTrace.GetFrame(1);
            var method = frame.GetMethod();
            string typeName = method.DeclaringType != null ? method.DeclaringType.FullName : "UnknownType";
            string methodName = method.Name;
            int lineNumber = frame.GetFileLineNumber();
            string key = $"{typeName}.{methodName}.{lineNumber}";
            if (meshDebugs.ContainsKey(key))
            {
                var debug = meshDebugs[key];
                debug.sphereObj.transform.position = position;
                debug.sphereObj.transform.localScale = Vector3.one * radius * 2f;
                debug.lastFrameUsed = Time.frameCount;
                if (color.HasValue)
                    debug.sphereObj.GetComponent<Renderer>().material.color = color.Value;
            }
            else
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.position = position;
                cube.transform.localScale = Vector3.one * radius * 2f;
                var mat = new Material(Shader.Find("GUI/Text Shader"));
                mat.color = color ?? Color.white;
                cube.GetComponent<Renderer>().material = mat;
                cube.GetComponent<Collider>().enabled = false;
                meshDebugs.Add(key, new MeshDebug { sphereObj = cube, lastFrameUsed = Time.frameCount });
            }
        }

        public void DrawLine(Vector3 start, Vector3 end, Color? color = null)
        {
            var stackTrace = new StackTrace(true);
            var frame = stackTrace.GetFrame(1);
            var method = frame.GetMethod();
            string typeName = method.DeclaringType != null ? method.DeclaringType.FullName : "UnknownType";
            string methodName = method.Name;
            int lineNumber = frame.GetFileLineNumber();
            string key = $"{typeName}.{methodName}.{lineNumber}";

            if (lineDebugs.ContainsKey(key))
            {
                var debug = lineDebugs[key];
                var line = debug.lineObj.GetComponent<LineRenderer>();
                line.SetPosition(0, start);
                line.SetPosition(1, end);
                debug.lastFrameUsed = Time.frameCount;
                if (color.HasValue)
                    line.material.color = color.Value;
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
                line.material = new Material(Shader.Find("GUI/Text Shader"));
                line.material.color = color ?? Color.white;
                lineDebugs.Add(key, new LineDebug { lineObj = lineObj, lastFrameUsed = Time.frameCount });
            }
        }

        public void DrawText(string text, Vector3 position, Color? color = null)
        {
            var stackTrace = new StackTrace(true);
            var frame = stackTrace.GetFrame(1);
            var method = frame.GetMethod();
            string typeName = method.DeclaringType != null ? method.DeclaringType.FullName : "UnknownType";
            string methodName = method.Name;
            int lineNumber = frame.GetFileLineNumber();
            string key = $"{typeName}.{methodName}.{lineNumber}";

            if (textDebugs.ContainsKey(key))
            {
                var debug = textDebugs[key];
                var tm = debug.textObj.GetComponent<TextMesh>();
                tm.text = text;
                debug.textObj.transform.position = position;
                debug.lastFrameUsed = Time.frameCount;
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
                textDebugs.Add(key, new TextDebug { textObj = textObj, lastFrameUsed = Time.frameCount });
            }
        }
    }
}