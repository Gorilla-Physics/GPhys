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
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcLighting : MonoBehaviour
    {
        private static readonly Vector3[] Directions = { Vector3.down, Vector3.up, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        private static readonly int[] BandOne = { Shader.PropertyToID("unity_SHAr"), Shader.PropertyToID("unity_SHAg"), Shader.PropertyToID("unity_SHAb") };
        private static readonly int[] BandTwo = { Shader.PropertyToID("unity_SHBr"), Shader.PropertyToID("unity_SHBg"), Shader.PropertyToID("unity_SHBb") };
        private static readonly int BandThree = Shader.PropertyToID("unity_SHC");
        private const float ProbeSpacing = .75f;
        private readonly Dictionary<Vector3Int, SphericalHarmonicsL2> probes = new();
        private readonly Dictionary<Renderer, Receiver> receivers = new();
        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly List<GameObject> roots = new();
        private readonly List<Renderer> renderers = new();
        private readonly List<Renderer> expired = new();
        private MaterialPropertyBlock properties;
        private GoldSrcGeometry geometry;
        private int lightFrame = -1, lightRevision;
        private float nextScan, nextRefresh;
        private bool linear;

        private sealed class Receiver
        {
            internal readonly LightProbeUsage Usage;
            internal readonly MaterialPropertyBlock Original = new();
            internal Vector3Int Probe = new(int.MinValue, 0, 0);

            internal Receiver(Renderer renderer)
            {
                Usage = renderer.lightProbeUsage;
                renderer.GetPropertyBlock(Original);
            }
        }

        internal void Initialize(GoldSrcGeometry map)
        {
            geometry = map;
            properties = new MaterialPropertyBlock();
            linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        }

        internal void Track(GameObject root)
        {
            if (!root || root == gameObject) return;
            root.GetComponentsInChildren(false, renderers);
            foreach (var renderer in renderers)
            {
                if (renderer is not (MeshRenderer or SkinnedMeshRenderer) || !renderer.enabled ||
                    renderer.gameObject.isStatic || renderer.lightmapIndex is >= 0 and < 65534 ||
                    renderer.transform.GetComponentInParent<GoldSrcSky>() || receivers.ContainsKey(renderer)) continue;
                receivers.Add(renderer, new Receiver(renderer));
            }
        }

        private void Update()
        {
            if (geometry == null) return;
            int frame = Mathf.FloorToInt(Time.time * 10f);
            if (frame != lightFrame)
            {
                lightFrame = frame;
                geometry.Lightmaps.Refresh(frame);
            }
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .125f;
            if (lightRevision != geometry.Lightmaps.Revision)
            {
                lightRevision = geometry.Lightmaps.Revision;
                probes.Clear();
                foreach (var receiver in receivers.Values) receiver.Probe = new Vector3Int(int.MinValue, 0, 0);
            }
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + .65f;
                gameObject.scene.GetRootGameObjects(roots);
                foreach (var root in roots) Track(root);
                GameBindings.TrackPlayerLighting(this);
            }
            foreach (var item in receivers)
            {
                if (!item.Key)
                {
                    expired.Add(item.Key);
                    continue;
                }
                if (item.Key.gameObject.activeInHierarchy) UpdateReceiver(item.Key, item.Value);
            }
            foreach (var renderer in expired) receivers.Remove(renderer);
            expired.Clear();
        }

        private void UpdateReceiver(Renderer renderer, Receiver receiver)
        {
            var position = renderer.probeAnchor ? renderer.probeAnchor.position : renderer.bounds.center;
            var cell = Vector3Int.RoundToInt(position / ProbeSpacing);
            if (cell == receiver.Probe) return;
            receiver.Probe = cell;
            if (!probes.TryGetValue(cell, out var probe))
            {
                if (probes.Count >= 4096) probes.Clear();
                probe = Sample(position, out _);
                probes.Add(cell, probe);
            }

            renderer.GetPropertyBlock(properties);
            for (int channel = 0; channel < 3; channel++)
            {
                properties.SetVector(BandOne[channel], new Vector4(probe[channel, 3], probe[channel, 1], probe[channel, 2],
                    probe[channel, 0] - probe[channel, 6]));
                properties.SetVector(BandTwo[channel], new Vector4(probe[channel, 4], probe[channel, 5],
                    3f * probe[channel, 6], probe[channel, 7]));
            }
            properties.SetVector(BandThree, new Vector4(probe[0, 8], probe[1, 8], probe[2, 8], 1f));
            renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
            renderer.SetPropertyBlock(properties);
        }

        internal SphericalHarmonicsL2 Sample(Vector3 position, out int sampledFaces)
        {
            var probe = new SphericalHarmonicsL2();
            Color ambient = Color.clear;
            float total = 0f;
            sampledFaces = 0;
            foreach (var direction in Directions)
            {
                if (!TrySampleFace(position, direction, 18f, out var light, out float nearest)) continue;
                sampledFaces++;
                if (linear) light = light.linear;
                float weight = 1f / (1f + nearest * .35f);
                ambient += light * weight;
                total += weight;
                probe.AddDirectionalLight(direction, light, .12f * weight);
            }
            probe.AddAmbientLight(total > 0 ? ambient * (.78f / total) : new Color(.16f, .16f, .16f));
            return probe;
        }

        internal bool TrySampleGroundBrightness(Vector3 position, out float brightness)
        {
            brightness = 0f;
            if (geometry == null || !TrySampleFace(position + Vector3.up * .15f, Vector3.down, 1f, out var light, out _))
                return false;
            brightness = light.grayscale;
            return true;
        }

        private bool TrySampleFace(Vector3 position, Vector3 direction, float distance, out Color light, out float nearest)
        {
            int count = Physics.RaycastNonAlloc(position, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            nearest = float.PositiveInfinity;
            light = Color.clear;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || !geometry.ProbeFaces.TryGetValue(hit.collider, out var pages) ||
                    hit.triangleIndex < 0 || hit.triangleIndex >= pages.Length) continue;
                int page = pages[hit.triangleIndex];
                if (page < 0) continue;
                nearest = hit.distance;
                light = geometry.Lightmaps.Sample(page, hit.textureCoord2);
            }
            return !float.IsPositiveInfinity(nearest);
        }

        private void OnDisable()
        {
            foreach (var item in receivers)
            {
                if (!item.Key) continue;
                item.Key.lightProbeUsage = item.Value.Usage;
                item.Key.SetPropertyBlock(item.Value.Original);
            }
            receivers.Clear();
            probes.Clear();
        }
    }
}
