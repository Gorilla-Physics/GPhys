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

using System.Collections;
using System.Collections.Generic;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.Types
{
    public static class HL2Props
    {
        public const float HU = 0.019f;
        private const string Root = "Assets/BundledAssets/GPhys/Models/HL2Props/";

        public const string Battery = "Items/battery";
        public const string HealthKit = "Items/healthkit";

        public static readonly string[] CityScannerGibs = { "Gibs/scanner_gib01", "Gibs/scanner_gib02", "Gibs/scanner_gib04", "Gibs/scanner_gib05" };
        public static readonly string[] ShieldScannerGibs =
            { "Gibs/shield_scanner_gib1", "Gibs/shield_scanner_gib2", "Gibs/shield_scanner_gib3", "Gibs/shield_scanner_gib4", "Gibs/shield_scanner_gib5", "Gibs/shield_scanner_gib6" };
        public static readonly string[] ChopperChunks = { "Gibs/helicopter_brokenpiece_01", "Gibs/helicopter_brokenpiece_02", "Gibs/helicopter_brokenpiece_03" };
        public const string ChopperCockpit = "Gibs/helicopter_brokenpiece_04_cockpit";
        public const string ChopperTail = "Gibs/helicopter_brokenpiece_05_tailfan";
        public const string ChopperBody = "Gibs/helicopter_brokenpiece_06_body";
        public static readonly string[] FloorTurretGibs =
            { "Gibs/floor_turret_gib1", "Gibs/floor_turret_gib2", "Gibs/floor_turret_gib3", "Gibs/floor_turret_gib4", "Gibs/floor_turret_gib5" };
        public static readonly string[] MetalChunks = { "Gibs/metal_gib1", "Gibs/metal_gib2", "Gibs/metal_gib3", "Gibs/metal_gib4", "Gibs/metal_gib5" };

        private static readonly HashSet<string> missing = new();

        static readonly HashSet<string> unreadable = new();

        static readonly Dictionary<string, string[]> materials = new()
        {
            [Battery] = new[] { "battery01" },
            [HealthKit] = new[] { "healthkit01" },
            ["AntlionGrub/antlion_grub_squashed"] = new[] { "Antlion_grub_squashed" },
            ["AntlionGrub/grub_nugget_small"] = new[] { "grub_nugget" },
            ["AntlionGrub/grub_nugget_medium"] = new[] { "grub_nugget" },
            ["AntlionGrub/grub_nugget_large"] = new[] { "grub_nugget" },
            ["Gibs/hgibs"] = new[] { "skull1" },
            ["Gibs/hgibs_rib"] = new[] { "rib" },
            ["Gibs/hgibs_scapula"] = new[] { "scapula" },
            ["Gibs/hgibs_spine"] = new[] { "spine" },
            ["Gibs/scanner_gib01"] = new[] { "scanner_sheet" },
            ["Gibs/scanner_gib02"] = new[] { "scanner_sheet" },
            ["Gibs/scanner_gib04"] = new[] { "scanner_sheet" },
            ["Gibs/scanner_gib05"] = new[] { "scanner_sheet" },
            ["Gibs/shield_scanner_gib1"] = new[] { "minelayer_sheet" },
            ["Gibs/shield_scanner_gib2"] = new[] { "minelayer_sheet" },
            ["Gibs/shield_scanner_gib3"] = new[] { "minelayer_sheet" },
            ["Gibs/shield_scanner_gib4"] = new[] { "minelayer_sheet" },
            ["Gibs/shield_scanner_gib5"] = new[] { "minelayer_sheet" },
            ["Gibs/shield_scanner_gib6"] = new[] { "minelayer_sheet" },
            ["Gibs/helicopter_brokenpiece_01"] = new[] { "combine_helicopter01" },
            ["Gibs/helicopter_brokenpiece_02"] = new[] { "combine_helicopter01" },
            ["Gibs/helicopter_brokenpiece_03"] = new[] { "combine_helicopter01" },
            ["Gibs/helicopter_brokenpiece_04_cockpit"] = new[] { "combine_helicopter01", "combine_helicopter02" },
            ["Gibs/helicopter_brokenpiece_05_tailfan"] = new[] { "combine_helicopter01" },
            ["Gibs/helicopter_brokenpiece_06_body"] = new[] { "helicopter_prop_01", "combine_helicopter01" },
            ["Gibs/floor_turret_gib1"] = new[] { "combine_gun002" },
            ["Gibs/floor_turret_gib2"] = new[] { "combine_gun002" },
            ["Gibs/floor_turret_gib3"] = new[] { "combine_gun002" },
            ["Gibs/floor_turret_gib4"] = new[] { "combine_gun002" },
            ["Gibs/floor_turret_gib5"] = new[] { "combine_gun002" },
            ["Gibs/metal_gib1"] = new[] { "metal_gibs" },
            ["Gibs/metal_gib2"] = new[] { "metal_gibs" },
            ["Gibs/metal_gib3"] = new[] { "metal_gibs" },
            ["Gibs/metal_gib4"] = new[] { "metal_gibs" },
            ["Gibs/metal_gib5"] = new[] { "metal_gibs" },
        };

        static Material LoadMaterial(string folder, string name)
        {
            var mat = PrecacheAsset<Material>(Root + folder + name + ".mat");
            if (!mat && unreadable.Add("mat:" + name)) Log.Warn($"[HL2Props] material {folder}{name} isn't in the bundle.");
            return mat;
        }

        static void ApplyMaterials(string path, GameObject obj)
        {
            if (!materials.TryGetValue(path, out var names)) return;
            int slash = path.LastIndexOf('/');
            string folder = slash >= 0 ? path.Substring(0, slash + 1) : "";
            foreach (var renderer in obj.GetComponentsInChildren<MeshRenderer>())
            {
                var current = renderer.sharedMaterials;
                var mats = new Material[Mathf.Max(current.Length, 1)];
                for (int i = 0; i < mats.Length; i++)
                {
                    string want = current.Length > i && current[i] && System.Array.IndexOf(names, current[i].name) >= 0
                        ? current[i].name : names[Mathf.Min(i, names.Length - 1)];
                    mats[i] = LoadMaterial(folder, want) ?? (current.Length > i ? current[i] : null);
                }
                renderer.sharedMaterials = mats;
            }
        }

        internal static void DressBaked(string assetPath, GameObject obj)
        {
            if (!assetPath.StartsWith(Root, System.StringComparison.OrdinalIgnoreCase)) return;
            string path = System.IO.Path.ChangeExtension(assetPath.Substring(Root.Length), null);
            foreach (string known in materials.Keys)
                if (known.Equals(path, System.StringComparison.OrdinalIgnoreCase)) { ApplyMaterials(known, obj); return; }
        }

        public static GameObject Model(string path)
        {
            if (missing.Contains(path)) return null;
            var model = PrecacheAsset<GameObject>(Root + path + ".obj");
            if (!model)
            {
                missing.Add(path);
                Log.Warn($"[HL2Props] {path} isn't in the bundle yet (rebuild it with Models/HL2Props).");
            }
            return model;
        }

        public static bool Has(string path) => Model(path) != null;

        public static GameObject Spawn(string path, Vector3 position, Quaternion rotation, float mass, string name = null,
            ImpactSoundManager.SurfaceType surface = ImpactSoundManager.SurfaceType.Metal, bool debris = false)
        {
            var model = Model(path);
            if (!model) return null;
            var obj = Object.Instantiate(model, position, rotation);
            obj.name = name ?? model.name;
            ApplyMaterials(path, obj);
            foreach (var old in obj.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(old);
            foreach (var filter in obj.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                if (!mesh.isReadable)
                {
                    var box = filter.gameObject.AddComponent<BoxCollider>();
                    box.center = mesh.bounds.center;
                    box.size = mesh.bounds.size;
                    if (unreadable.Add(path)) Log.Warn($"[HL2Props] {path} isn't Read/Write enabled in the bundle; using a box collider.");
                    continue;
                }
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                collider.convex = true;
            }
            var body = obj.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            if (debris)
            {
                obj.AddComponent<DebrisImpacts>().surface = surface;
                return obj;
            }
            var prop = obj.AddComponent<PhysicObject>();
            prop.rb = body;
            prop.surfaceType = surface;
            return obj;
        }

        public static List<GameObject> SpawnSpecificGibs(Bounds victim, Vector3 attackDir, float minVelocity, float maxVelocity,
            IEnumerable<string> models, Vector3 inheritVelocity = default, float lifetime = 25f)
        {
            var gibs = new List<GameObject>();
            foreach (var path in models)
            {
                Vector3 origin = new Vector3(Random.Range(victim.min.x, victim.max.x), Random.Range(victim.min.y, victim.max.y),
                    Random.Range(victim.min.z, victim.max.z)) + Vector3.up * HU;
                var gib = Spawn(path, origin, Random.rotation, 2f, debris: true);
                if (!gib) continue;

                Vector3 away = attackDir.sqrMagnitude > 1e-4f ? -attackDir.normalized : (origin - victim.center).normalized;
                if (away.sqrMagnitude < 1e-4f) away = Random.onUnitSphere;
                away += new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(-0.25f, 0.25f), Random.Range(-0.25f, 0.25f));
                Vector3 velocity = away * Random.Range(Mathf.Min(minVelocity, maxVelocity), Mathf.Max(minVelocity, maxVelocity)) * HU;
                velocity = Vector3.ClampMagnitude(velocity + inheritVelocity, 1500f * HU);

                var body = gib.GetComponent<Rigidbody>();
                body.linearVelocity = velocity;
                body.angularVelocity = Random.insideUnitSphere * (500f * Mathf.Deg2Rad);
                MakeDebris(gib);
                gib.AddComponent<HL2Gib>().lifetime = lifetime;
                gibs.Add(gib);
            }
            return gibs;
        }

        internal static void MakeDebris(GameObject gib)
        {
            var tagger = GorillaTagger.Instance;
            if (!tagger) return;
            var player = tagger.transform.root.GetComponentsInChildren<Collider>(true);
            foreach (var collider in gib.GetComponentsInChildren<Collider>())
                foreach (var other in player)
                    if (other && !other.isTrigger) Physics.IgnoreCollision(collider, other);
        }

        public sealed class DebrisImpacts : MonoBehaviour
        {
            public ImpactSoundManager.SurfaceType surface = ImpactSoundManager.SurfaceType.Metal;
            private AudioSource source;
            private float next, nextSpark;

            private void OnCollisionEnter(Collision collision)
            {
                if (surface == ImpactSoundManager.SurfaceType.Metal) RicManager.MetalContact(collision, GetComponent<Rigidbody>(), ref nextSpark, false);
                float speed = collision.relativeVelocity.magnitude;
                if (speed < 1f || Time.time < next) return;
                var clips = ImpactSoundManager.Instance?.GetSurfaceData(surface)
                    ?.GetSounds(speed > 4f ? ImpactSoundManager.ImpactType.ImpactHard : ImpactSoundManager.ImpactType.ImpactSoft);
                if (clips == null || clips.Length == 0) return;
                if (!source)
                {
                    source = gameObject.AddComponent<AudioSource>();
                    source.spatialBlend = 1f;
                    source.playOnAwake = false;
                    source.maxDistance = 40f;
                }
                source.pitch = Random.Range(0.95f, 1.05f);
                source.PlayOneShot(clips[Random.Range(0, clips.Length)], Mathf.Clamp01(speed / 8f));
                next = Time.time + 0.15f;
            }
        }

        public sealed class HL2Gib : MonoBehaviour
        {
            public float lifetime = 25f;

            private IEnumerator Start()
            {
                var body = GetComponent<Rigidbody>();
                float spawned = Time.time;
                while (body && body.linearVelocity.sqrMagnitude > 0.01f && Time.time - spawned < 30f)
                    yield return new WaitForSeconds(4f);
                yield return new WaitForSeconds(lifetime);
                yield return FadeOut(this, gameObject);
            }
        }

        internal static IEnumerator FadeOut(MonoBehaviour host, GameObject obj)
        {
            if (!obj) yield break;
            Vector3 scale = obj.transform.localScale;
            for (float t = 0f; t < 1f && obj; t += Time.deltaTime)
            {
                obj.transform.localScale = scale * (1f - t);
                yield return null;
            }
            if (obj) Object.Destroy(obj);
        }
    }
}
