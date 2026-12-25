// GPhys - Gorilla Physics
// Authors the HL2FXLibrary assets in a copy of the GPhysUnity project (see Run.ps1):
//   * imports the HL2 effect textures extracted from hl2_textures_dir.vpk / hl2_misc_dir.vpk,
//   * makes one "HL2 Particle" material per Source vmt (blend mode, $ignorez, $depthblend, $alpha),
//   * saves Prefabs/HL2FX.prefab, the material set HL2FXLibrary.LoadMaterials() reads,
//   * strips every Shuriken particle system out of Gunship_P and adds its "exhaustl" attachment.
// It must not reference GPhys. Run with -executeMethod HL2FXAssets.Apply.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class HL2FXAssets
{
    const string Root = "Assets/BundledAssets/GPhys/Models/gunship/Effects";
    const string GunshipPrefab = "Assets/BundledAssets/GPhys/Prefabs/Gunship_P.prefab";
    const string LibraryPrefab = "Assets/BundledAssets/GPhys/Prefabs/HL2FX.prefab";

    // Mode: 0 translucent, 1 additive, 2 TransAlphaAdd (sprite rendermode 8).
    struct Vmt
    {
        public string name, texture; public int mode; public bool noZ; public float alpha, depthBlend;
        public Vmt(string name, string texture, int mode, bool noZ = false, float alpha = 1f, float depthBlend = 0f)
        { this.name = name; this.texture = texture; this.mode = mode; this.noZ = noZ; this.alpha = alpha; this.depthBlend = depthBlend; }
    }

    static readonly Vmt[] Materials =
    {
        new Vmt("gunshipmuzzle", "gunshipmuzzle", 2),                     // effects/gunshipmuzzle: Sprite, rendermode 8
        new Vmt("bluelaser1", "bluelaser1", 1),                           // sprites/bluelaser1: Sprite, rendermode 5
        new Vmt("blueblackflash", "blueblackflash", 2, noZ: true),        // effects/blueblackflash: rendermode 8, $ignorez
        new Vmt("combinemuzzle1", "combinemuzzle1", 1),                   // effects/combinemuzzle1: $additive $vertexcolor $vertexalpha
        new Vmt("combinemuzzle1_nocull", "combinemuzzle1", 1),            // effects/combinemuzzle1_nocull: + $nocull
        new Vmt("combinemuzzle2_nocull", "combinemuzzle2", 1),            // effects/combinemuzzle2_nocull
        new Vmt("ar2ground2", "ar2ground2", 1),                           // effects/ar2ground2: $additive
        new Vmt("spark", "spark", 1),                                     // effects/spark: $additive
        new Vmt("yellowflare_noz", "yellowflare", 1, noZ: true),          // effects/yellowflare_noz: $additive $ignorez
        new Vmt("particle_noisesphere", "particle_noisesphere", 0, depthBlend: 50f * 0.019f), // $translucent $depthblend
        new Vmt("particle_smokegrenade", "particle_smokegrenade", 0, alpha: 0.27f),         // $translucent, "srgb?$alpha" .27
        new Vmt("fire_embers1", "fire_embers1", 1),                       // effects/fire_embers1: $additive
        new Vmt("fire_embers2", "fire_embers2", 1),
        new Vmt("fire_cloud2", "fire_cloud2", 1),                         // effects/fire_cloud2: $additive
        new Vmt("fleck_cement1", "fleck_cement1", 0),                     // effects/fleck_cement1: $translucent
        new Vmt("fleck_cement2", "fleck_cement2", 0),
        new Vmt("light_glow02_add_noz", "light_glow02", 1, noZ: true),    // sprites/light_glow02_add_noz
        new Vmt("combinemuzzle2", "combinemuzzle2", 1),                   // effects/combinemuzzle2: ChopperMuzzleFlash
        new Vmt("strider_muzzle", "strider_muzzle", 1),
        new Vmt("muzzleflash1", "muzzleflash1", 1),                        // effects/muzzleflash1: C_RocketTrail flare
        new Vmt("muzzleflash2", "muzzleflash2", 1),                        // effects/muzzleflash2
        new Vmt("muzzleflash3", "muzzleflash3", 1),                        // effects/muzzleflash3
        new Vmt("muzzleflash4", "muzzleflash4", 1),                        // effects/muzzleflash4
        new Vmt("gunshiptracer", "gunshiptracer", 2),                     // effects/gunshiptracer: Sprite, rendermode 8
        new Vmt("flamelet1", "flamelet1", 1),                             // sprites/flamelet1-5: $additive $vertexcolor (CFireTrail)
        new Vmt("flamelet2", "flamelet2", 1),
        new Vmt("flamelet3", "flamelet3", 1),
        new Vmt("flamelet4", "flamelet4", 1),
        new Vmt("flamelet5", "flamelet5", 1),
    };

    public static void Apply()
    {
        var log = new StringBuilder();
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/HL2 Particle.shadergraph");
            var shaderNoZ = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/HL2 Particle NoZ.shadergraph");
            Require(shader != null && shaderNoZ != null, "HL2 Particle shader graphs did not import");
            foreach (var s in new[] { shader, shaderNoZ })
            {
                Require(!ShaderUtil.ShaderHasError(s), s.name + " has compile errors: " +
                    string.Join("; ", ShaderUtil.GetShaderMessages(s).Select(m => m.message)));
                foreach (var prop in new[] { "_MainTex", "_Tint", "_Mode", "_AlphaScale", "_DepthBlend" })
                    Require(s.FindPropertyIndex(prop) >= 0, s.name + " lacks " + prop);
            }

            // Textures
            var textures = new Dictionary<string, Texture2D>();
            foreach (var vmt in Materials)
            {
                if (textures.ContainsKey(vmt.texture)) continue;
                string path = $"{Root}/Textures/{vmt.texture}.png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                Require(importer != null, "Missing texture " + path);
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                textures[vmt.texture] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                log.AppendLine($"texture {path} {textures[vmt.texture].width}x{textures[vmt.texture].height}");
            }

            // Materials
            Directory.CreateDirectory(Root + "/Materials");
            var mats = new List<Material>();
            foreach (var vmt in Materials)
            {
                string path = $"{Root}/Materials/{vmt.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(vmt.noZ ? shaderNoZ : shader);
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = vmt.noZ ? shaderNoZ : shader;
                mat.SetTexture("_MainTex", textures[vmt.texture]);
                mat.SetColor("_Tint", Color.white);
                mat.SetFloat("_Mode", vmt.mode);
                mat.SetFloat("_AlphaScale", vmt.alpha);
                mat.SetFloat("_DepthBlend", vmt.depthBlend);
                EditorUtility.SetDirty(mat);
                mats.Add(mat);
                log.AppendLine($"material {path} mode {vmt.mode} noz {vmt.noZ} alpha {vmt.alpha} depthblend {vmt.depthBlend}");
            }
            AssetDatabase.SaveAssets();

            // HL2FX.prefab: one renderer per material, named after the vmt.
            var rig = new GameObject("HL2FX");
            for (int i = 0; i < Materials.Length; i++)
            {
                var child = new GameObject(Materials[i].name);
                child.transform.SetParent(rig.transform, false);
                child.AddComponent<MeshFilter>();
                var mr = child.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mats[i];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.enabled = false;
            }
            PrefabUtility.SaveAsPrefabAsset(rig, LibraryPrefab);
            UnityEngine.Object.DestroyImmediate(rig);
            log.AppendLine("saved " + LibraryPrefab);

            StripGunship(log);

            AssetDatabase.SaveAssets();
            File.WriteAllText("hl2fx-assets.txt", log.ToString() + "RESULT PASS\n");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            File.WriteAllText("hl2fx-assets.txt", log.ToString() + "RESULT FAIL\n" + e);
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    static string PathOf(Transform t, Transform root)
    {
        var parts = new List<string>();
        for (; t != null && t != root.parent; t = t.parent) parts.Insert(0, t.name);
        return string.Join("/", parts);
    }

    static void StripGunship(StringBuilder log)
    {
        var root = PrefabUtility.LoadPrefabContents(GunshipPrefab);
        try
        {
            var systems = root.GetComponentsInChildren<ParticleSystem>(true);
            log.AppendLine($"Gunship_P particle systems: {systems.Length}");
            foreach (var ps in systems)
                log.AppendLine("  " + PathOf(ps.transform, root.transform));

            // HL2's smoke trail follows the "exhaustl" attachment: put it where the old smoke trail
            // emitter (GunShip.smokeEffect, the "Steam" object) was.
            Transform smoke = root.transform.Find("Steam") ?? FindDeep(root.transform, "Steam"); // the root one, not deathAndPain/Falling/Steam
            Transform exhaust = FindDeep(root.transform, "exhaustl");
            if (exhaust == null && smoke != null)
            {
                exhaust = new GameObject("exhaustl").transform;
                exhaust.SetParent(smoke.parent, false);
                exhaust.SetPositionAndRotation(smoke.position, smoke.rotation);
                log.AppendLine("added exhaustl at " + PathOf(exhaust, root.transform));
            }

            // Remove each effect object outright where it is ours to remove and holds nothing but the
            // effect; otherwise strip the particle components and keep the object.
            // Objects GunShip.cs looks up by name stay, whatever they hold.
            var keep = new HashSet<string> { "Ilovevore123", "pewpewpart", "Steam", "exhaustl", "supercharge", "gibs", "ragdoll", "Machine", "RotorLoop", "Whine" };
            var allowed = new HashSet<Type> { typeof(Transform), typeof(ParticleSystem), typeof(ParticleSystemRenderer), typeof(Light) };
            bool OnlyEffect(GameObject go) => go.GetComponentsInChildren<Component>(true).All(c => c != null && allowed.Contains(c.GetType()))
                && go.GetComponentsInChildren<Transform>(true).All(t => !keep.Contains(t.name));
            // Ours: not from a nested prefab, an object added on top of one, or the root of a nested
            // effect prefab (the particle packs' vfx_* instances) placed inside this one.
            bool Removable(GameObject go) => !PrefabUtility.IsPartOfPrefabInstance(go) || PrefabUtility.IsAddedGameObjectOverride(go)
                || PrefabUtility.GetOutermostPrefabInstanceRoot(go) == go;

            foreach (var ps in systems)
            {
                if (ps == null) continue;
                var go = ps.gameObject;
                // Climb to the highest ancestor that is still only effect objects.
                var top = go;
                while (top.transform.parent != null && top.transform.parent != root.transform
                       && OnlyEffect(top.transform.parent.gameObject) && Removable(top.transform.parent.gameObject))
                    top = top.transform.parent.gameObject;

                if (OnlyEffect(top) && Removable(top))
                {
                    string where = PathOf(top.transform, root.transform);
                    UnityEngine.Object.DestroyImmediate(top);
                    log.AppendLine((top == null ? "removed " : "could not remove ") + where);
                }
                if (go != null && ps != null)
                {
                    log.AppendLine("stripped components from " + PathOf(go.transform, root.transform));
                    var r = go.GetComponent<ParticleSystemRenderer>();
                    UnityEngine.Object.DestroyImmediate(ps);
                    if (r != null) UnityEngine.Object.DestroyImmediate(r);
                }
            }

            int left = root.GetComponentsInChildren<ParticleSystem>(true).Length;
            Require(left == 0, $"{left} particle systems are still on Gunship_P");
            Require(root.GetComponentsInChildren<ParticleSystemRenderer>(true).Length == 0, "particle renderers are still on Gunship_P");
            foreach (var name in new[] { "pewpewpart", "Ilovevore123", "exhaustl", "gibs" })
                log.AppendLine($"bone {name}: {(FindDeep(root.transform, name) != null ? "ok" : "MISSING")}");

            PrefabUtility.SaveAsPrefabAsset(root, GunshipPrefab);
            log.AppendLine("saved " + GunshipPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var r = FindDeep(c, name);
            if (r != null) return r;
        }
        return null;
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
