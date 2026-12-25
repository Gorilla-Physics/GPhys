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
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.StandFamily
{
    internal static class GenewormEffects
    {
        internal const string EffectsPath = "assets/bundledassets/gphys/models/bettergeneworm/effects/";
        private const string DebrisPath = "assets/bundledassets/gphys/audio/debris/";

        internal const float BallSmokeWidth = 64f;    
        internal const float BossGlowWidth = 64f;     
        internal const float Tele1Width = 80f;        
        internal const float BigSpitWidth = 32f;      
        internal const float XSpark4Width = 32f;      

        private const float GlowIntensity = 1f;

        internal static Material Cloud, Orifice, Spit, Teleport, Beam, Spark;

        private static readonly Dictionary<string, Material> tinted = new();
        private static readonly Dictionary<Color, Mesh> quads = new();
        private static bool precached;

        internal static void Precache()
        {
            if (precached) return;
            precached = true;
            var plugin = Plugin.Instance;
            Cloud = plugin.LoadAsset<Material>(EffectsPath + "geneworm cloud.mat");        
            Orifice = plugin.LoadAsset<Material>(EffectsPath + "geneworm orfice.mat");     
            Spit = plugin.LoadAsset<Material>(EffectsPath + "geneworm spit.mat");          
            Teleport = plugin.LoadAsset<Material>(EffectsPath + "geneworm teleport.mat");  
            Beam = plugin.LoadAsset<Material>(EffectsPath + "geneworm beam.mat");          
            Spark = plugin.LoadAsset<Material>(EffectsPath + "geneworm spark.mat");        
        }

        internal static Material Glow(Material basis)
        {
            if (!basis) return null;
            if (tinted.TryGetValue(basis.name, out var found) && found) return found;
            var material = new Material(basis) { name = basis.name + " Glow" };
            material.SetColor("_Tint", Color.white * GlowIntensity);
            tinted[basis.name] = material;
            return material;
        }

        internal static Mesh Quad() => Quad(Color.white);

        internal static Mesh Quad(Color colour)
        {
            if (quads.TryGetValue(colour, out var found) && found) return found;
            var mesh = new Mesh { name = "GeneWormSpriteQuad" };
            mesh.SetVertices(new List<Vector3>
            {
                new(-.5f, -.5f, 0f), new(-.5f, .5f, 0f), new(.5f, .5f, 0f), new(.5f, -.5f, 0f)
            });
            mesh.SetUVs(0, new List<Vector2> { new(0f, 0f), new(0f, 1f), new(1f, 1f), new(1f, 0f) });
            mesh.SetColors(new List<Color> { colour, colour, colour, colour });
            mesh.SetNormals(new List<Vector3>
            {
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward
            });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            quads[colour] = mesh;
            return mesh;
        }

        internal static GameObject Sprite(string name, Material material, float units,
            Transform parent, Color32? colour = null)
        {
            var obj = new GameObject(name);
            if (parent) obj.transform.SetParent(parent, false);
            SetUnitScale(obj.transform, units);
            var shade = colour.HasValue ? (Color)colour.Value : Color.white;
            obj.AddComponent<MeshFilter>().sharedMesh = Quad(shade);
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Glow(material);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            obj.AddComponent<Billboard>();
            return obj;
        }

        internal static void SetUnitScale(Transform sprite, float units)
        {
            var parent = sprite.parent;
            float divisor = 1f;
            if (parent)
            {
                var scale = parent.lossyScale;
                divisor = Mathf.Max(.0001f, Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)));
            }
            sprite.localScale = Vector3.one * (units * Geneworm.Unit / divisor);
        }

        internal static Light ELight(GameObject host, float radius, Color32 colour, float intensity = 2f)
        {
            var light = host.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = radius * Geneworm.Unit;
            light.color = colour;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        internal static void Spray(GNPC owner, Vector3 origin, Vector3 direction, int count, float speed)
        {
            Precache();
            if (!Spit || !owner || count <= 0) return;
            for (int i = 0; i < count; i++)
            {
                var shard = Sprite("GeneWormSpit", Spit, BigSpitWidth * Random.Range(.6f, 1.2f), null,
                    new Color32(0, 255, 0, 255));
                shard.transform.position = origin;
                if (owner.gameObject.scene != shard.scene)
                    SceneManager.MoveGameObjectToScene(shard, owner.gameObject.scene);
                var drift = shard.AddComponent<Drift>();
                drift.velocity = (direction + Random.insideUnitSphere * .5f).normalized *
                    (speed * Random.Range(.5f, 1.3f));
                Object.Destroy(shard, Random.Range(.3f, .8f));
            }
        }

        internal static void Sparks(GNPC owner, Vector3 point)
        {
            Precache();
            if (!Spark || !owner) return;
            var flash = Sprite("GeneWormSpark", Spark, XSpark4Width * 1.5f, null);
            flash.transform.position = point;
            if (owner.gameObject.scene != flash.scene)
                SceneManager.MoveGameObjectToScene(flash, owner.gameObject.scene);
            Object.Destroy(flash, .12f);

            for (int i = 0; i < 4; i++)
            {
                var streak = Sprite("GeneWormSpark", Spark, XSpark4Width * .5f, null);
                streak.transform.position = point;
                if (owner.gameObject.scene != streak.scene)
                    SceneManager.MoveGameObjectToScene(streak, owner.gameObject.scene);
                streak.AddComponent<Drift>().velocity = Random.onUnitSphere * (160f * Geneworm.Unit);
                Object.Destroy(streak, Random.Range(.15f, .35f));
            }
        }

        internal static AudioClip Debris(string name) =>
            Plugin.Instance.LoadAsset<AudioClip>(DebrisPath + name + ".wav");

        internal sealed class Drift : MonoBehaviour
        {
            internal Vector3 velocity;

            private void Update()
            {
                velocity += Physics.gravity * (.35f * Time.deltaTime);
                transform.position += velocity * Time.deltaTime;
            }
        }
    }
}
