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

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        internal sealed class TeslaArc
        {
            internal Objects.Beam Beam;
            internal float Until;
        }

        internal sealed class TeslaFx
        {
            internal bool On;
            internal string SourceName = "", Sound = "", MaterialName = "";
            internal float Radius = 200f, ThickMin = 5f, ThickMax = 5f, LifeMin = .3f, LifeMax = .55f;
            internal float IntervalMin = .5f, IntervalMax = .5f, NextThink = -1f;
            internal int CountMin = 6, CountMax = 6, Shots, Beams;
            internal Color Color = Color.white;
            internal Material Material;
            internal readonly List<TeslaArc> Arcs = new();
        }

        private readonly List<Actor> teslaActors = new();

        // server/tesla.cpp:22-90 CTesla keys, defaults and material fallback.
        private void BindTesla(Actor actor)
        {
            var keys = actor.Entity.Keys;
            keys.TryGetVector("m_Color", out var rgb);
            var tesla = new TeslaFx
            {
                SourceName = keys.Get("m_SourceEntityName"),
                Sound = keys.Get("m_SoundName"),
                MaterialName = keys.Get("texture"),
                Color = new Color(rgb.x / 255f, rgb.y / 255f, rgb.z / 255f, rgb.x + rgb.y + rgb.z > 0f ? 1f : 0f),
                Radius = keys.Number("m_flRadius", 200f),
                ThickMin = keys.Number("thick_min", 5f),
                ThickMax = keys.Number("thick_max", 5f),
                LifeMin = keys.Number("lifetime_min", .3f),
                LifeMax = keys.Number("lifetime_max", .55f),
                IntervalMin = keys.Number("interval_min", .5f),
                IntervalMax = keys.Number("interval_max", .5f),
                CountMin = Mathf.Max(1, (int)keys.Number("beamcount_min", 6f)),
                CountMax = Mathf.Max(1, (int)keys.Number("beamcount_max", 6f)),
                On = keys.Number("m_bOn", 1f) != 0f
            };
            if (tesla.Color.a <= 0f) tesla.Color = Color.white;
            if (tesla.MaterialName.Length == 0) tesla.MaterialName = "sprites/physbeam";
            if (tesla.MaterialName.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase))
                tesla.MaterialName = tesla.MaterialName.Substring(0, tesla.MaterialName.Length - 4);
            if (tesla.LifeMax < tesla.LifeMin) tesla.LifeMax = tesla.LifeMin;
            if (tesla.ThickMax < tesla.ThickMin) tesla.ThickMax = tesla.ThickMin;
            if (tesla.IntervalMax < tesla.IntervalMin) tesla.IntervalMax = tesla.IntervalMin;
            if (tesla.CountMax < tesla.CountMin) tesla.CountMax = tesla.CountMin;
            actor.Tesla = tesla;
            teslaActors.Add(actor);
            if (tesla.On) tesla.NextThink = Time.time + UnityEngine.Random.Range(tesla.IntervalMin, tesla.IntervalMax);
        }

        private void BindTeslaVisual(Actor actor)
        {
            var tesla = actor.Tesla;
            if (tesla == null || tesla.Material || actor.Removed || visualGeometry == null || !actor.Object) return;
            var material = visualGeometry.BeamVisual(tesla.MaterialName);
            if (!material) return;
            material.SetFloat("_SourceUnlit", 1);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_Opacity", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0);
            material.renderQueue = (int)RenderQueue.Transparent;
            tesla.Material = material;
        }

        // server/tesla.cpp:143-170 InputTurnOn, InputTurnOff, InputDoSpark
        private bool TeslaInput(Actor actor, string input)
        {
            var tesla = actor.Tesla;
            if (tesla == null) return false;
            switch (input)
            {
                case "turnon":
                    tesla.On = true;
                    tesla.NextThink = Time.time + UnityEngine.Random.Range(tesla.IntervalMin, tesla.IntervalMax);
                    return true;
                case "turnoff":
                    tesla.On = false;
                    tesla.NextThink = -1f;
                    return true;
                case "dospark":
                    TeslaShoot(actor, tesla);
                    return true;
                default:
                    return false;
            }
        }

        private void UpdateTeslas()
        {
            float now = Time.time;
            foreach (var actor in teslaActors)
            {
                var tesla = actor.Tesla;
                if (tesla == null || actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                if (!tesla.On)
                {
                    tesla.NextThink = -1f;
                    continue;
                }
                if (tesla.NextThink < 0f) tesla.NextThink = now + UnityEngine.Random.Range(tesla.IntervalMin, tesla.IntervalMax);
                if (now < tesla.NextThink) continue;
                tesla.NextThink = now + UnityEngine.Random.Range(tesla.IntervalMin, tesla.IntervalMax);
                TeslaShoot(actor, tesla);
            }
        }

        // server/tesla.cpp:114-141 and client/c_tesla.cpp: arcs from the source to random points on a sphere.
        private void TeslaShoot(Actor actor, TeslaFx tesla)
        {
            tesla.Shots++;
            Vector3 origin = actor.Object.transform.position;
            Vector3 source = origin;
            if (tesla.SourceName.Length > 0)
            {
                var found = Find(tesla.SourceName);
                if (found?.Object) source = found.Object.transform.position;
                else source = origin;
            }
            int count = UnityEngine.Random.Range(tesla.CountMin, tesla.CountMax + 1);
            float radius = tesla.Radius * SourceBsp.Units;
            var fx = HL2FXLibrary.Ready ? HL2FXLibrary.Instance : null;
            for (int i = 0; i < count; i++)
            {
                tesla.Beams++;
                Vector3 end = source + UnityEngine.Random.onUnitSphere * radius;
                float thick = UnityEngine.Random.Range(tesla.ThickMin, tesla.ThickMax) * SourceBsp.Units;
                float life = UnityEngine.Random.Range(tesla.LifeMin, tesla.LifeMax);
                if (fx != null) fx.Sparks(end, 1, 5, Vector3.zero);
                if (!tesla.Material) continue;
                TeslaArc slot = null;
                foreach (var candidate in tesla.Arcs)
                    if (candidate.Until <= Time.time) { slot = candidate; break; }
                if (slot == null && tesla.Arcs.Count < 48)
                {
                    var obj = new GameObject("source tesla arc");
                    obj.transform.SetParent(actor.Object.transform, false);
                    obj.AddComponent<LineRenderer>();
                    slot = new TeslaArc { Beam = obj.AddComponent<Objects.Beam>() };
                    tesla.Arcs.Add(slot);
                }
                if (slot == null || !slot.Beam) continue;
                slot.Until = Time.time + life;
                slot.Beam.beamInfo = new Objects.Beam.BeamInfo_t
                {
                    m_nType = Objects.Beam.BeamInfo_t.BeamType.TE_BEAMSPLINE,
                    m_pStartEnt = null,
                    m_pEndEnt = null,
                    m_vecStart = source,
                    m_vecEnd = end,
                    m_nModel = tesla.Material,
                    m_flLife = life,
                    m_flWidth = thick,
                    m_flEndWidth = thick,
                    m_flFadeLength = 0f,
                    m_flAmplitude = 0f,
                    m_flSpeed = 0f,
                    m_flDamping = 1f,
                    m_flScale = 1f,
                    m_Color = tesla.Color
                };
                slot.Beam.Activate(slot.Beam.beamInfo);
            }
            if (tesla.Sound.Length > 0 && actor.Object)
            {
                if (!actor.Sound)
                {
                    var clip = loadSound?.Invoke(tesla.Sound);
                    if (clip)
                    {
                        actor.Sound = actor.Object.AddComponent<AudioSource>();
                        actor.Sound.clip = clip;
                        actor.Sound.spatialBlend = 1f;
                        actor.Sound.maxDistance = 50f;
                        actor.Sound.playOnAwake = false;
                    }
                }
                if (actor.Sound && actor.Sound.clip) actor.Sound.PlayOneShot(actor.Sound.clip, .6f);
            }
        }
    }
}
