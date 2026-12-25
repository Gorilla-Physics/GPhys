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
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceDynamicLighting : MonoBehaviour
    {
        private const int Capacity = 16;
        private static readonly int Count = Shader.PropertyToID("_SourceDynamicCount");
        private static readonly int Positions = Shader.PropertyToID("_SourceLightPositions");
        private static readonly int Colors = Shader.PropertyToID("_SourceLightColors");
        private static readonly int Cones = Shader.PropertyToID("_SourceLightCones");
        private readonly List<Light> lights = new();
        private readonly Light[] closest = new Light[Capacity];
        private readonly float[] distances = new float[Capacity];
        private readonly Vector4[] positions = new Vector4[Capacity], colors = new Vector4[Capacity], cones = new Vector4[Capacity];

        internal static bool Supports(string kind, bool noBakedLighting) =>
            kind is "newlight_point" or "newlight_spot" or "light_dynamic" ||
            noBakedLighting && (kind is "light" or "light_spot");

        internal Emitter Add(SourceBsp.Entity entity, Transform transform)
        {
            var emitter = new Emitter(entity, transform);
            Add(emitter.UnityLight);
            return emitter;
        }

        internal void Add(Light light) => lights.Add(light);

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Bind;
            RenderPipelineManager.endCameraRendering += Clear;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Bind;
            RenderPipelineManager.endCameraRendering -= Clear;
            Shader.SetGlobalFloat(Count, 0);
        }

        private void Bind(ScriptableRenderContext context, Camera camera)
        {
            int count = 0;
            Vector3 eye = camera.transform.position;
            foreach (var source in lights)
            {
                if (!source || !source.isActiveAndEnabled || source.range <= 0 || source.intensity <= 0) continue;
                float distance = (source.transform.position - eye).sqrMagnitude;
                float limit = source.range + 20f;
                if (distance > limit * limit || count == Capacity && distance >= distances[count - 1]) continue;
                int slot = Mathf.Min(count, Capacity - 1);
                while (slot > 0 && distance < distances[slot - 1])
                {
                    closest[slot] = closest[slot - 1];
                    distances[slot] = distances[slot - 1];
                    slot--;
                }
                closest[slot] = source;
                distances[slot] = distance;
                count = Mathf.Min(count + 1, Capacity);
            }
            Shader.SetGlobalFloat(Count, count);
            if (count == 0) return;
            for (int i = 0; i < count; i++)
            {
                var light = closest[i];
                var at = light.transform.position;
                var direction = light.transform.forward;
                bool spot = light.type == LightType.Spot;
                float outer = spot ? Mathf.Cos(light.spotAngle * .5f * Mathf.Deg2Rad) : -1f;
                float inner = spot ? Mathf.Max(outer + .0001f, Mathf.Cos(light.innerSpotAngle * .5f * Mathf.Deg2Rad)) : -1f;
                var color = light.color.linear * light.intensity;
                positions[i] = new Vector4(at.x, at.y, at.z, 1f / (light.range * light.range));
                colors[i] = new Vector4(color.r, color.g, color.b, inner);
                cones[i] = new Vector4(direction.x, direction.y, direction.z, outer);
            }
            Shader.SetGlobalVectorArray(Positions, positions);
            Shader.SetGlobalVectorArray(Colors, colors);
            Shader.SetGlobalVectorArray(Cones, cones);
        }

        private static void Clear(ScriptableRenderContext context, Camera camera) => Shader.SetGlobalFloat(Count, 0);

        internal sealed class Emitter
        {
            internal Light UnityLight { get; }
            private readonly bool deferred;

            internal Emitter(SourceBsp.Entity entity, Transform transform)
            {
                var keys = entity.Keys;
                deferred = entity.Kind is "newlight_point" or "newlight_spot";
                transform.rotation = keys.Rotation;
                UnityLight = transform.gameObject.AddComponent<Light>();
                UnityLight.enabled = false;
                UnityLight.shadows = LightShadows.None;
                UnityLight.color = LoadColor(keys.Get(deferred ? "LightColor" : "_light"), Color.white);
                UnityLight.range = Mathf.Max(0, keys.Number(deferred ? "Range" : "distance", 256) * SourceBsp.Units);
                UnityLight.intensity = Scale(keys.Number(deferred ? "Intensity" : "brightness", deferred ? 1000 : 2));
                float outer = keys.Number(deferred ? "phi" : "_cone", entity.Kind == "light_spot" ? 45f : 0f);
                bool spot = entity.Kind is "newlight_spot" or "light_spot" || entity.Kind == "light_dynamic" && outer > 0;
                UnityLight.type = spot ? LightType.Spot : LightType.Point;
                if (spot)
                {
                    outer = Mathf.Clamp(outer > 0 ? outer : 45f, .1f, 89.5f);
                    float inner = keys.Number(deferred ? "theta" : "_inner_cone", outer * .75f);
                    UnityLight.spotAngle = outer * 2f;
                    UnityLight.innerSpotAngle = Mathf.Clamp(inner, 0, outer) * 2f;
                }
                UnityLight.enabled = keys.Number("Enabled", keys.Number("StartDisabled") == 0 ? 1 : 0) != 0;
            }

            internal bool Input(string input, string value)
            {
                switch (input)
                {
                    case "enable": case "turnon": UnityLight.enabled = true; return true;
                    case "disable": case "turnoff": UnityLight.enabled = false; return true;
                    case "toggle": UnityLight.enabled = !UnityLight.enabled; return true;
                    case "color": case "setlightcolor": UnityLight.color = LoadColor(value, UnityLight.color); return true;
                }
                if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) || !float.IsFinite(number))
                    return false;
                switch (input)
                {
                    case "brightness": case "setintensity": UnityLight.intensity = Scale(number); return true;
                    case "distance": case "setrange": UnityLight.range = Mathf.Max(0, number * SourceBsp.Units); return true;
                    default: return false;
                }
            }

            private float Scale(float intensity) => Mathf.Max(0, intensity) * (deferred ? SourceBsp.Units * SourceBsp.Units : 1f);

            private static Color LoadColor(string value, Color fallback) => SourceContent.TryVector(value, out var rgb) ?
                new Color(Mathf.Clamp01(rgb.x / 255), Mathf.Clamp01(rgb.y / 255), Mathf.Clamp01(rgb.z / 255)) : fallback;
        }
    }
}
