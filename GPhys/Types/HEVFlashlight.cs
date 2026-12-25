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
using UnityEngine.Rendering;

namespace GPhys.Types
{
    internal sealed class HEVFlashlight
    {
        internal const string TexturePath = "assets/bundledassets/gphys/icons/effects/flashlight001.png";
        private const float Range = 24f;
        private int receiverLayers;
        private RealtimeDecalProjector projector;
        private Material material;
        private bool warnedMissingShader;
        private Light spot;

        internal static bool UseSpotLight { get; set; }

        internal void Aim(Transform view, Texture2D texture)
        {
            if (view == null || texture == null)
            {
                Disable();
                return;
            }

            Vector3 forward = view.forward;
            Vector3 origin = view.position + forward * .06f;
            if (UseSpotLight)
            {
                if (projector != null && projector.enabled) projector.enabled = false;
                AimSpot(view, origin, texture);
                return;
            }
            if (spot != null && spot.enabled) spot.enabled = false;
            if (receiverLayers == 0) receiverLayers = LayerMask.GetMask("Default", "Gorilla Object", "NoMirror");
            if (!Physics.Raycast(origin, forward, out var hit, Range, receiverLayers, QueryTriggerInteraction.Ignore))
            {
                Disable();
                return;
            }

            if (material == null && !CreateMaterial(texture)) return;

            float diameter = Mathf.Clamp(hit.distance * .8f, .18f, 9f);
            float halfDepth = Mathf.Max(.1f, diameter * .5f);
            float near = Mathf.Max(0f, hit.distance - halfDepth);
            float far = Mathf.Min(Range, hit.distance + halfDepth);
            Vector3 start = origin + forward * near;
            var size = Vector2.one * diameter;
            if (projector == null)
            {
                projector = RealtimeDecalProjector.Create(material, start, view.rotation, size, far - near);
                projector.name = "HEV flashlight projection";
                projector.ReceiverLayers = receiverLayers;
            }

            if (projector.transform.parent != view) projector.transform.SetParent(view, false);
            projector.transform.SetPositionAndRotation(start, view.rotation);
            projector.Size = size;
            projector.Depth = far - near;
            if (!projector.enabled) projector.enabled = true;
        }

        private void AimSpot(Transform view, Vector3 origin, Texture2D texture)
        {
            if (spot == null)
            {
                var obj = new GameObject("HEV flashlight spot");
                spot = obj.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.renderMode = LightRenderMode.ForcePixel;
                spot.range = Range;
                spot.spotAngle = 42f;
                spot.innerSpotAngle = 16f;
                spot.intensity = 14f;
                spot.color = new Color(1f, .95f, .86f);
                spot.shadows = LightShadows.Soft;
                spot.shadowStrength = .85f;
                spot.shadowNearPlane = .1f;
                spot.cullingMask = ~0;
            }
            if (spot.cookie != texture) spot.cookie = texture;
            if (spot.transform.parent != view) spot.transform.SetParent(view, false);
            spot.transform.SetPositionAndRotation(origin, view.rotation);
            if (!spot.enabled) spot.enabled = true;
        }

        private bool CreateMaterial(Texture2D texture)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                if (!warnedMissingShader)
                {
                    warnedMissingShader = true;
                    Log.Warn("[HEVSuit] URP Unlit is unavailable for the flashlight projection.");
                }
                return false;
            }

            material = new Material(shader)
            {
                name = "HEV flashlight decal",
                mainTexture = texture,
                color = new Color(.65f, .65f, .65f, 1f),
                renderQueue = (int)RenderQueue.Transparent + 20
            };
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            return true;
        }

        internal void Disable()
        {
            if (projector != null && projector.enabled) projector.enabled = false;
            if (spot != null && spot.enabled) spot.enabled = false;
        }

        internal void Dispose()
        {
            Disable();
            if (projector != null) Object.Destroy(projector.gameObject);
            if (spot != null) Object.Destroy(spot.gameObject);
            spot = null;
            if (material != null) Object.Destroy(material);
            projector = null;
            material = null;
        }
    }
}
