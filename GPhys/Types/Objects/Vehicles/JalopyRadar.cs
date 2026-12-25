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
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.Vehicles
{
    // client/hl2/hud_radar.cpp. the little green screen on the jalopy's dash.
    internal sealed class JalopyRadar : MonoBehaviour
    {
        internal const int MaxContacts = 24;
        // radar_range, and the /2.15 that pins far away stuff to the outer ring instead of the bezel.
        private const float Range = 3000f * Jalopy.HU, Ring = 1f / 2.15f;
        private const float FadeTime = 1f, IconSize = 32f / 128f, Pixel = 1f / 128f;
        private const int MaxGhost = 25;

        private struct Blip
        {
            internal Vector3 At;
            internal RadarContact Type;
            internal float Dies;
        }

        private sealed class Icon
        {
            internal GameObject Object;
            internal Material Material;
        }

        private readonly List<Blip> blips = new();
        private readonly List<Icon> icons = new();
        private readonly Dictionary<RadarContact, Texture> pictures = new();
        private Transform car;
        private Mesh quad;
        private Material template;
        private float ghost, ghostStart, ghostStop = float.MaxValue;
        private int drawn;

        internal int Contacts => blips.Count;
        internal int Drawn => drawn;

        internal void Setup(Transform car, Transform lowerLeft, Transform upperRight, MeshRenderer stamp)
        {
            this.car = car;
            quad = GetComponent<MeshFilter>() ? GetComponent<MeshFilter>().sharedMesh : null;
            template = stamp ? stamp.sharedMaterial : null;
            ghostStart = Time.time + 1f;
            if (!lowerLeft || !upperRight) return;
            // SpawnRadarPanel stretches the screen between these two and calls it a day.
            Vector3 across = upperRight.position - lowerLeft.position;
            Vector3 right = car.right * Mathf.Sign(Vector3.Dot(across, car.right));
            float wide = Vector3.Dot(across, right);
            Vector3 up = across - right * wide;
            float tall = up.magnitude;
            if (wide < .01f || tall < .01f) return;
            var facing = Quaternion.LookRotation(Vector3.Cross(right, up / tall), up / tall);
            transform.SetPositionAndRotation(lowerLeft.position + across * .5f - facing * Vector3.forward * .001f, facing);
            Vector3 parent = transform.parent ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(wide / parent.x, tall / parent.y, 1f / parent.z);
        }

        internal void Clear()
        {
            blips.Clear();
            Hide(0);
        }

        // AddRadarContact. somebody who moved is a brand new dot, the old one fades out behind them.
        internal void Add(Vector3 at, RadarContact type, float life)
        {
            for (int i = 0; i < blips.Count; i++)
            {
                if (blips[i].At != at) continue;
                blips[i] = new Blip { At = at, Type = blips[i].Type, Dies = Time.time + life };
                return;
            }
            if (blips.Count < MaxContacts) blips.Add(new Blip { At = at, Type = type, Dies = Time.time + life });
        }

        internal static Vector2 Place(Vector3 at, Vector3 centre, Transform car, out float distance)
        {
            Vector3 away = at - centre;
            Vector3 ahead = Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
            Vector2 flat = new Vector2(Vector3.Dot(away, Vector3.Cross(Vector3.up, ahead)), Vector3.Dot(away, ahead)) / Range;
            distance = Mathf.Min(flat.magnitude, 1f);
            return Vector2.ClampMagnitude(flat, 1f) * Ring;
        }

        internal void Paint(Vector3 centre)
        {
            Haunt();
            drawn = 0;
            for (int i = blips.Count - 1; i >= 0; i--)
                if (Time.time >= blips[i].Dies) blips.RemoveAt(i);
            foreach (var blip in blips)
            {
                var picture = Picture(blip.Type);
                if (!picture) continue;
                float alpha = 90f, left = blip.Dies - Time.time;
                if (left < FadeTime) alpha = Mathf.Max(10f, alpha * left / FadeTime);
                Vector2 at = Place(blip.At, centre, car, out float distance);
                float size = Mathf.Lerp(1f, .75f, distance) * IconSize;
                if (blip.Type == RadarContact.LargeEnemy) size *= 2f;
                Stamp(picture, at, Vector2.one * size, alpha + Random.Range(0, 31));
                if (distance >= 1f || ghost < 1f) continue;
                Vector2 smear = new(Random.Range(1, 5), Random.Range(1, 5)), nudge = new(Random.Range(-1, 2), Random.Range(-1, 2));
                Vector2 grown = Vector2.one * size + (smear + nudge) * Pixel;
                Vector2 corner = at + new Vector2(-size, size) * .5f + new Vector2(nudge.x - smear.x, smear.y - nudge.y) * Pixel;
                Stamp(picture, corner + new Vector2(grown.x, -grown.y) * .5f, grown, ghost);
            }
            Hide(drawn);
        }

        // the crt "ghosting". fades in, hangs around for a second or two, fades out, repeat.
        private void Haunt()
        {
            float step = Time.deltaTime * 60f;
            if (Time.time > ghostStart)
            {
                ghost = Mathf.Min(MaxGhost, ghost + step);
                if (ghost < MaxGhost) return;
                ghostStart = float.MaxValue;
                ghostStop = Time.time + Random.Range(1f, 2f);
            }
            else if (Time.time > ghostStop)
            {
                ghost = Mathf.Max(0f, ghost - step);
                if (ghost > 0f) return;
                ghostStart = Time.time + Random.Range(2f, 3f);
                ghostStop = float.MaxValue;
            }
        }

        private Texture Picture(RadarContact type)
        {
            if (pictures.TryGetValue(type, out var picture)) return picture;
            string name = type switch
            {
                RadarContact.Generic => "icon_lambda",
                RadarContact.MagnussonRdu => "icon_buster",
                RadarContact.Dog => "icon_dog",
                RadarContact.AllyInstallation => "icon_base",
                RadarContact.Enemy or RadarContact.LargeEnemy => "icon_strider",
                _ => null
            };
            picture = name == null ? null : PrecacheAsset<Texture2D>(name);
            if (name != null && !picture) Log.Warn($"[Jalopy] the bundle has no {name}, that one won't show up on the radar.");
            return pictures[type] = picture;
        }

        // vgui cuts everything off at the edge of the panel, so we do too.
        private void Stamp(Texture picture, Vector2 at, Vector2 size, float alpha)
        {
            Vector2 low = Vector2.Max(at - size * .5f, Vector2.one * -.5f), high = Vector2.Min(at + size * .5f, Vector2.one * .5f);
            Vector2 seen = high - low;
            if (seen.x <= 0f || seen.y <= 0f || !template || !quad) return;
            if (drawn == icons.Count) icons.Add(Create());
            var icon = icons[drawn];
            var pose = icon.Object.transform;
            Vector2 middle = (low + high) * .5f;
            pose.localPosition = new Vector3(middle.x, middle.y, -.0005f);
            pose.localScale = new Vector3(seen.x, seen.y, 1f);
            icon.Material.SetTexture("_BaseTex", picture);
            icon.Material.SetTextureScale("_BaseTex", seen / size);
            icon.Material.SetTextureOffset("_BaseTex", (low - (at - size * .5f)) / size);
            icon.Material.SetColor("_Colour", new Color(1f, 1f, 1f, alpha / 255f));
            if (!icon.Object.activeSelf) icon.Object.SetActive(true);
            drawn++;
        }

        private Icon Create()
        {
            var obj = new GameObject("radar contact") { layer = gameObject.layer };
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = quad;
            var material = new Material(template) { renderQueue = template.renderQueue + 1 + icons.Count };
            // the screen has scanlines, the icons don't.
            material.SetTexture("_OverlayTex", Texture2D.blackTexture);
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return new Icon { Object = obj, Material = material };
        }

        private void Hide(int from)
        {
            for (int i = from; i < icons.Count; i++)
                if (icons[i].Object && icons[i].Object.activeSelf) icons[i].Object.SetActive(false);
        }

        private void OnDestroy()
        {
            foreach (var icon in icons) if (icon.Material) Destroy(icon.Material);
        }
    }
}
