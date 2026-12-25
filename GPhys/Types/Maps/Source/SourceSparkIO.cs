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
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        // server/EnvSpark.cpp:31-34
        private const uint SparkStartOn = 64, SparkGlow = 128, SparkSilent = 256, SparkDirectional = 512;
        private const float SparkNeverThink = -1f;

        internal sealed class SparkFx
        {
            internal float Delay, NextThink;
            internal int Magnitude = 1, Trail = 1, Count;
            internal bool Thinking;
            internal Vector3 Direction;
        }

        private readonly List<Actor> sparks = new();
        private Material sparkGlowMaterial;

        // server/EnvSpark.cpp:62-99: the constructor defaults magnitude and trail to 1, spawn sets the first think time.
        private void BindSpark(Actor actor)
        {
            var keys = actor.Entity.Keys;
            var spark = new SparkFx
            {
                Magnitude = (int)keys.Number("Magnitude", 1f),
                Trail = (int)keys.Number("TrailLength", 1f),
                Delay = Mathf.Max(0f, keys.Number("MaxDelay")),
                Thinking = actor.Entity.HasFlag(SparkStartOn),
                NextThink = Time.time + .1f + Random.Range(0f, 1.5f)
            };
            actor.Spark = spark;
            sparks.Add(actor);
        }

        private void UpdateSparks()
        {
            float now = Time.time;
            foreach (var actor in sparks)
            {
                var spark = actor.Spark;
                if (spark == null || actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                if (spark.Thinking && spark.NextThink >= 0f && now >= spark.NextThink) SparkThink(actor, spark);
            }
        }

        // server/EnvSpark.cpp:117-136 CEnvSpark::SparkThink
        private void SparkThink(Actor actor, SparkFx spark)
        {
            spark.NextThink = Time.time + .1f + Random.Range(0f, spark.Delay);
            Vector3 center = actor.Object.transform.position;
            Vector3 direction = actor.Entity.HasFlag(SparkDirectional) ? actor.Object.transform.forward : Vector3.zero;
            spark.Direction = direction;
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Sparks(center, spark.Magnitude, spark.Trail, direction);
            if (!actor.Entity.HasFlag(SparkSilent)) PlaySparkSound(actor, center);
            spark.Count++;
            Fire(actor, "OnSpark", actor.Object, "", actor.Object);
            if (actor.Entity.HasFlag(SparkGlow)) DrawSparkGlow(center);
        }

        // server/EnvSpark.cpp:21-29 DoSpark plays the DoSpark script sound on the entity.
        private void PlaySparkSound(Actor actor, Vector3 position)
        {
            var clip = loadSound?.Invoke("DoSpark");
            if (!clip) return;
            var obj = new GameObject("Source spark sound");
            obj.transform.SetParent(transform, false);
            obj.transform.position = position;
            var source = obj.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 1f;
            source.maxDistance = 4096f * SourceBsp.Units;
            source.mute = RouteSound(actor.Object, source, clip, 140);
            source.Play();
            Destroy(obj, clip.length + .1f);
        }

        // server/EnvSpark.cpp:131-135: a glow sprite on sprites/glow01.vmt for 0.2 s at scale 1.5.
        private void DrawSparkGlow(Vector3 position)
        {
            if (!sparkGlowMaterial && visualGeometry != null) sparkGlowMaterial = visualGeometry.MapVisual("sprites/glow01", ".spr");
            if (!sparkGlowMaterial) return;
            var obj = new GameObject("Source spark glow");
            obj.transform.SetParent(transform, false);
            obj.transform.position = position;
            obj.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = sparkGlowMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            sparkGlowMaterial.SetFloat("_SourceUnlit", 1);
            sparkGlowMaterial.SetFloat("_Cull", (float)CullMode.Off);
            obj.AddComponent<Billboard>().flipLookat = true;
            var texture = sparkGlowMaterial.GetTexture(GoldSrcGeometry.BaseMap);
            var size = texture ? new Vector2(texture.width, texture.height) : Vector2.one;
            obj.transform.localScale = new Vector3(size.x, size.y, 1f) * (1.5f * SourceBsp.Units);
            Destroy(obj, .2f);
        }

        // server/EnvSpark.cpp:141-193 inputs; ToggleSpark only looks at the next think time, like the SDK.
        // SparkOnce sets TICK_NEVER_THINK, which stops thinking even while the think function stays set.
        private bool SparkInput(Actor actor, string input)
        {
            var spark = actor.Spark;
            if (spark == null) return false;
            switch (input)
            {
                case "startspark":
                    StartSpark(spark);
                    return true;
                case "stopspark":
                    spark.Thinking = false;
                    return true;
                case "togglespark":
                    if (spark.NextThink == SparkNeverThink) StartSpark(spark);
                    else spark.Thinking = false;
                    return true;
                case "sparkonce":
                    SparkThink(actor, spark);
                    spark.NextThink = SparkNeverThink;
                    return true;
                default:
                    return false;
            }
        }

        // server/EnvSpark.cpp:149-153
        private static void StartSpark(SparkFx spark)
        {
            spark.Thinking = true;
            spark.NextThink = Time.time;
        }
    }
}
