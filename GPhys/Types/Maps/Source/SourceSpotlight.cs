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

namespace GPhys.Types.Maps.Source
{
    using GPhys.Types.Objects;
    using UnityEngine;
    using UnityEngine.Rendering;

    internal sealed partial class SourceEntityIO
    {
        private void BindSpotlight(Actor actor)
        {
            var entity = actor.Entity;
            var material = visualGeometry.BeamVisual("sprites/glow_test02");
            if (!material) return;
            var keys = entity.Keys;
            var color = keys.TryGetVector("rendercolor", out var rgb) ? rgb / 255f : Vector3.one;
            material.SetFloat("_SourceUnlit", 1);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetVector("_SourceTint", color * keys.Number("HDRColorScale", 1));
            material.SetFloat("_Opacity", SourceSpotlight.Brightness);
            // FBEAM_SHADEOUT, the shaft runs out of light before it runs out of beam.
            material.SetFloat("_SourceTwoTextures", 1);
            material.SetTexture("_LayerMap", SourceSpotlight.ShadeOut);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0);
            material.renderQueue = (int)RenderQueue.Transparent;
            var obj = new GameObject("spotlight beam");
            obj.SetActive(false);
            obj.transform.SetParent(actor.Object.transform, false);
            var spot = actor.Spotlight = obj.AddComponent<SourceSpotlight>();
            spot.Line = obj.AddComponent<LineRenderer>();
            spot.Beam = obj.AddComponent<Beam>();
            spot.Beam.beamInfo = new Beam.BeamInfo_t
            {
                m_nType = Beam.BeamInfo_t.BeamType.TE_BEAMENTPOINT,
                m_pStartEnt = obj.transform,
                m_nModel = material,
                m_nSegments = SourceSpotlight.Pieces,
                m_Color = Color.white
            };
            float length = keys.Number("spotlightlength");
            float width = keys.Number("spotlightwidth");
            spot.Length = (length > 0 ? length : 500) * SourceBsp.Units;
            spot.Width = Mathf.Min(width > 0 ? width : 10, 102.3f) * SourceBsp.Units;
            spot.IgnoreSolid = keys.Number("IgnoreSolid") != 0;
            spot.MapRoot = transform;
            spot.Shaft = material;
            if (!entity.HasFlag(2))
            {
                var end = new GameObject("spotlight end");
                end.transform.SetParent(obj.transform, false);
                spot.End = end.AddComponent<Light>();
                spot.End.type = LightType.Point;
                spot.End.color = new Color(color.x, color.y, color.z);
                spot.End.shadows = LightShadows.None;
                if (!dynamicLights) dynamicLights = gameObject.AddComponent<SourceDynamicLighting>();
                dynamicLights.Add(spot.End);
            }
            if (entity.HasFlag(1)) SetSpotlight(actor, true);
        }

        private void SetSpotlight(Actor actor, bool on)
        {
            var spot = actor.Spotlight;
            if (spot.gameObject.activeSelf == on) return;
            if (on) spot.Aim();
            spot.gameObject.SetActive(on);
            if (on) spot.Line.textureMode = LineTextureMode.Stretch;
            Fire(actor, on ? "OnLightOn" : "OnLightOff", actor.Object);
        }
    }

    internal sealed class SourceSpotlight : MonoBehaviour
    {
        internal const float Brightness = 64f / 255f;
        internal const int Pieces = 64;
        private static Texture2D shadeOut;
        internal static Texture2D ShadeOut
        {
            get
            {
                if (shadeOut) return shadeOut;
                const int steps = 64;
                shadeOut = new Texture2D(steps, 1, TextureFormat.RGBA32, false, true)
                    { name = "beam shade out", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int i = 0; i < steps; i++)
                {
                    float left = 1f - i / (steps - 1f);
                    shadeOut.SetPixel(i, 0, new Color(left, left, left, 1f));
                }
                shadeOut.Apply(false, true);
                return shadeOut;
            }
        }

        internal Material Shaft;
        internal LineRenderer Line;
        internal Beam Beam;
        internal Transform MapRoot;
        internal Light End;
        internal float Length, Width;
        internal bool IgnoreSolid;
        private Vector3 origin, direction;
        private readonly RaycastHit[] hits = new RaycastHit[32];

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += FaceCamera;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= FaceCamera;

        // lampbeamproxy.cpp: stand right under the lamp and the flat shaft goes away before you can tell it's flat.
        private void FaceCamera(ScriptableRenderContext context, Camera camera)
        {
            if (Shaft) Shaft.SetFloat("_Opacity", Brightness * (1f - Mathf.Abs((transform.position - camera.transform.position).normalized.y)));
        }

        internal void Aim()
        {
            origin = transform.position;
            direction = transform.forward;
            // valve looks twice as far as the shaft shows, the rest only decides how wide it gets.
            float length = 2f * Length;
            if (!IgnoreSolid)
            {
                int count = Physics.RaycastNonAlloc(origin, direction, hits, length,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var hit = hits[i];
                    if (hit.distance < length && hit.collider is MeshCollider && hit.collider.transform.IsChildOf(MapRoot) &&
                        !hit.collider.attachedRigidbody) length = hit.distance;
                }
            }
            var point = origin + direction * length;
            float width = Width * length / Length;
            float shown = Mathf.Min(length, Length), part = shown / Mathf.Max(length, .001f);
            if (Shaft) Shaft.SetTextureScale(GoldSrc.GoldSrcGeometry.BaseMap, new Vector2(part, 1f));
            // DrawSegs hands the strip width * 2.
            Beam.beamInfo.m_vecEnd = origin + direction * shown;
            Beam.beamInfo.m_flWidth = 2f * Width;
            Beam.beamInfo.m_flEndWidth = 2f * Mathf.Lerp(Width, width, part);
            if (End)
            {
                End.transform.position = point;
                End.range = 1.8f * width;
                End.intensity = Mathf.Clamp01(2f - length / Length);
            }
        }

        private void FixedUpdate()
        {
            if (transform.position == origin && transform.forward == direction) return;
            Aim();
            Line.endWidth = Beam.beamInfo.m_flEndWidth;
        }
    }
}
