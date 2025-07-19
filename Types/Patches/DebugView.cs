using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace GPhys.Types.Patches
{
    [HarmonyPatch]
    public static class DebugView
    {
        public static bool enableDebug = false;

        [HarmonyTargetMethods]
        public static IEnumerable<MethodBase> TargetMethods()
        {
            var debugType = typeof(Debug);
            foreach (var method in debugType.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (method.Name.StartsWith("Draw"))
                    yield return method;
            }
        }

        [HarmonyPrefix]
        public static bool Prefix(MethodBase __originalMethod, object[] __args)
        {
            if (!enableDebug)
                return true;    

            string methodName = __originalMethod.Name;

            if (methodName == "DrawRay")
            {
                Vector3 start = (Vector3)__args[0];
                Vector3 dir = (Vector3)__args[1];
                Color color = __args.Length > 2 && __args[2] is Color ? (Color)__args[2] : Color.white;

                CreateLinePrimitive(start, start + dir, color);
            }
            else if (methodName == "DrawLine")
            {
                Vector3 start = (Vector3)__args[0];
                Vector3 end = (Vector3)__args[1];
                Color color = __args.Length > 2 && __args[2] is Color ? (Color)__args[2] : Color.white;

                CreateLinePrimitive(start, end, color);
            }

            return false;    
        }

        private static void CreateLinePrimitive(Vector3 start, Vector3 end, Color color)
        {
            GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Vector3 direction = end - start;
            float length = direction.magnitude;

            line.transform.position = start + direction / 2f;
            line.transform.up = direction.normalized;
            line.transform.localScale = new Vector3(0.05f, length / 2f, 0.05f);

            var renderer = line.GetComponent<Renderer>();
            if (renderer != null)
            {
                Material mat = new Material(Shader.Find("GUI/Text Shader"));
                mat.color = color;
                renderer.material = mat;
            }

            GameObject.Destroy(line, 0.5f);   
        }
    }
}
