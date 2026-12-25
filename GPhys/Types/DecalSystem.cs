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

using GPhys.Abstracts;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using SurfaceType = GPhys.Types.ImpactSoundManager.SurfaceType;

namespace GPhys.Types
{
    public static class DecalSystem
    {
        public static GameObject bulletHolePrefab;
        public static float bulletHoleLifetime = 100f;
        public static GameObject bulletHoleBloodPrefab;
        internal const string BloodGroup = "blood";

        public static int MaxActiveDecals
        {
            get => GPBDecal.MaxDecals;
            set => GPBDecal.MaxDecals = value;
        }

        public static GameObject Project(RaycastHit hit, string texture, float size = .1f, int v = 0) =>
            Project(hit, PrecacheAsset<Texture>(texture), size, bulletHoleLifetime);

        public static GameObject Project(RaycastHit hit, string texture, bool removeGrayBackground, float size = .1f) =>
            Project(hit, PrecacheAsset<Texture>(texture), removeGrayBackground, size, bulletHoleLifetime);

        public static GameObject Project(RaycastHit hit, Texture texture, float size = .1f, float lifetime = 100f) =>
            Project(hit, texture, BulletDecals.GetSurface(hit.collider) != SurfaceType.Glass, size, lifetime);

        public static GameObject Project(RaycastHit hit, Texture texture, bool removeGrayBackground,
            float size = .1f, float lifetime = 10f) =>
            Project(hit, texture, removeGrayBackground, TextureGroup(texture), size, lifetime);

        public static GameObject Project(RaycastHit hit, Texture texture, bool removeGrayBackground, string group,
            float size = .1f, float lifetime = 10f) =>
            Project(hit.collider, hit.point, hit.normal, GetTextureMaterial(texture, TextureBlend.Alpha,
                    removeGrayBackground || BulletDecals.GetSurface(hit.collider) == SurfaceType.Metal),
                Vector2.one * size, lifetime, 0f, 0f, (Color32)Color.white, group: group);

        public static GameObject Project(RaycastHit hit, Material material, float size = .1f, float lifetime = 100f) =>
            Project(hit.collider, hit.point, hit.normal, material, Vector2.one * size, lifetime);

        public static GameObject Project(Collider receiver, Vector3 point, Vector3 normal, Material material,
            Vector2 size, float lifetime = 100f, float depth = 0f, float roll = 0f) =>
            Project(receiver, point, normal, material, size, lifetime, depth, roll, null);

        public static GameObject Project(RaycastHit hit, Material material, string group, float size = .1f, float lifetime = 100f) =>
            Project(hit.collider, hit.point, hit.normal, material, Vector2.one * size, lifetime, 0f, 0f, null, group: group);

        public static GameObject ProjectLight(Collider receiver, Vector3 point, Vector3 normal, Material material, float size) =>
            Project(receiver, point, normal, material, Vector2.one * size, 0f, size * .5f, 0f, null, persistent: true, nearbyReceivers: false);

        // source decals only land on the brush they hit, so anything the filter turns down stays clean.
        internal static GameObject ProjectScorch(RaycastHit hit, float size, System.Predicate<Collider> canMark)
        {
            var texture = PrecacheAsset<Texture>("scorch" + Random.Range(1, 4));
            bool removeGray = BulletDecals.GetSurface(hit.collider) != SurfaceType.Glass;
            return Project(hit.collider, hit.point, hit.normal, GetTextureMaterial(texture, TextureBlend.Alpha, removeGray),
                Vector2.one * size, bulletHoleLifetime, 0f, 0f, (Color32)Color.white, group: "scorch", canMark: canMark);
        }

        public static Material CreateLightMaterial(Texture glow)
        {
            var shared = GetTextureMaterial(glow, TextureBlend.Alpha, false);
            if (shared == null) return null;
            var material = new Material(shared) { name = glow.name + " light" };
            if (material.HasProperty("_MaxAge")) material.SetFloat("_MaxAge", 1e9f);
            return material;
        }

        // 14 parameters. FOURTEEN. good morning to me i guess
        private static GameObject Project(Collider receiver, Vector3 point, Vector3 normal, Material material,
            Vector2 size, float lifetime, float depth, float roll, Color32? vertexColor, Transform playerModel = null,
            Vector3 shotDirection = default, string group = null, bool persistent = false, bool nearbyReceivers = true,
            System.Predicate<Collider> canMark = null)
        {
            if (material == null || MaxActiveDecals <= 0 || !float.IsFinite(size.x) || !float.IsFinite(size.y) ||
                size.x <= 0f || size.y <= 0f || !float.IsFinite(normal.sqrMagnitude) || normal.sqrMagnitude < .0001f)
                return null;
            normal.Normalize();
            if (!float.IsFinite(depth) || depth <= 0f) depth = Mathf.Min(size.x, size.y);
            if (receiver == null)
            {
                receiver = FindSurface(point, normal, depth);
                if (receiver == null) return null;
            }

            if (!float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z)) return null;
            var projection = group == PaintGroup
                ? new DecalProjection(point, normal, size, depth, roll, shotDirection, minFacingCosine: .001f)
                : new DecalProjection(point, normal, size, depth, roll, shotDirection);
            var owner = new GameObject("Projected decal").AddComponent<DecalInstance>();
            owner.transform.SetParent(receiver.transform, false);
            owner.Initialize(group);
            owner.VertexColor = vertexColor;
            owner.Persistent = persistent;
            var renderers = new Dictionary<Renderer, bool>();
            ProjectOntoReceiver(owner, receiver, projection, material, renderers, playerModel, primary: true);
            if (nearbyReceivers)
                foreach (var nearby in projection.FindReceivers())
                    if (nearby != receiver && (canMark == null || canMark(nearby)))
                        ProjectOntoReceiver(owner, nearby, projection, material, renderers);
            owner.IsCollecting = false;
            owner.CompleteProjection();
            if (owner.Cancelled) return null;

            if (lifetime > 0f) Object.Destroy(owner.gameObject, lifetime);
            return owner.gameObject;
        }

        public static void CreateBulletHole(RaycastHit hit, bool isBlood = false) =>
            CreateBulletHole(hit.collider, hit.point, hit.normal, isBlood);

        public static void CreateBulletHole(RaycastHit hit, Vector3 shotDirection) =>
            CreateShotMarks(hit.collider, hit.point, hit.normal, shotDirection);

        internal static void CreateShotMarks(Collider collider, Vector3 point, Vector3 normal, Vector3 shotDirection,
            Transform projectile = null, SurfaceType? surface = null)
        {
            var npc = collider != null ? collider.GetComponentInParent<GNPC>() : null;
            var struck = point;
            var markDirection = shotDirection;
            if (npc != null && BulletDecals.CanBleed(npc))
                SnapToSkin(npc, collider, ref point, ref normal, ref markDirection);
            CreateBulletHole(collider, point, normal, surface: surface, shotDirection: markDirection);
            VRRig rig = null;
            var target = npc != null ? npc.transform : BulletDecals.FindPlayer(collider, out rig);
            if (target == null || npc != null && !BulletDecals.CanBleed(npc)) return;

            // some of them bring their own blood.
            if (npc != null && npc.PaintBlood(struck, shotDirection)) return;

            var avatar = rig != null ? rig.transform : null;
            if (!BulletDecals.TryFindBloodReceiver(point, shotDirection, target, projectile, out var receiver, avatar))
                return;

            // whoever is standing behind can have a loose collider too.
            Vector3 behind = receiver.point, behindNormal = receiver.normal, behindDirection = shotDirection;
            var bystander = receiver.collider.GetComponentInParent<GNPC>();
            if (bystander != null)
                SnapToSkin(bystander, receiver.collider, ref behind, ref behindNormal, ref behindDirection);

            bool alien = BulletDecals.IsAntlion(npc);
            string name = alien ? $"yblood{Random.Range(1, 7)}" : $"blood{Random.Range(1, 9)}";
            var texture = PrecacheAsset<Texture>(BulletDecals.TextureRoot + name + ".png");
            bool removeGray = BulletDecals.GetSurface(receiver.collider) != SurfaceType.Glass;
            Project(receiver.collider, behind, behindNormal, GetTextureMaterial(texture, TextureBlend.BloodColor, removeGray),
                Vector2.one * .45f, bulletHoleLifetime, 0f, Random.Range(0f, 360f), BulletDecals.GetBloodTint(npc),
                shotDirection: behindDirection, group: BloodGroup);
        }

        // hulls and hitboxes have air in them. move the hit to the skin you can see, unless the collider is already a mesh.
        private static void SnapToSkin(GNPC npc, Collider collider, ref Vector3 point, ref Vector3 normal, ref Vector3 direction)
        {
            if (collider is MeshCollider) return;
            for (var part = collider.transform; part != null; part = part.parent)
            {
                if (part.TryGetComponent<MeshRenderer>(out var solid) && solid.enabled) return;
                if (part == npc.transform) break;
            }

            var way = direction.sqrMagnitude > .0001f ? direction.normalized : -normal.normalized;
            var search = new DecalSkinSearch(point, way);
            foreach (var skin in npc.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!IsVisibleSkin(skin) || skin.TryGetComponent<MeshCollider>(out _)) continue;
                var pose = GetSkinPose(skin);
                search.Add(DecalMeshData.FromCpu(pose.Bake()), skin.transform.localToWorldMatrix);
                pose.ReleaseIfUnused();
            }
            if (!search.Find(out var onSkin, out var skinNormal)) return;

            point = onSkin;
            normal = skinNormal;
            // a shot that only grazes the skin would get aligned to whatever is behind it.
            direction = Vector3.Dot(way, skinNormal) < -.3f ? way : -skinNormal;
        }

        private static bool IsVisibleSkin(SkinnedMeshRenderer skin) =>
            skin.enabled && !skin.forceRenderingOff && skin.sharedMesh != null;

        private static bool HasVisibleSkin(GNPC npc)
        {
            foreach (var skin in npc.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (IsVisibleSkin(skin)) return true;
            return false;
        }

        private static DecalSkinPose GetSkinPose(SkinnedMeshRenderer skin)
        {
            if (!skin.TryGetComponent<DecalSkinPose>(out var pose)) pose = skin.gameObject.AddComponent<DecalSkinPose>();
            pose.Renderer = skin;
            return pose;
        }

        internal static void CreateBulletHole(Collider collider, Vector3 point, Vector3 normal, bool isBlood = false,
            SurfaceType? surface = null, Vector3 shotDirection = default) =>
            CreateImpact(collider, point, normal, isBlood ? bulletHoleBloodPrefab : bulletHolePrefab, isBlood, bulletHoleLifetime,
                surface, shotDirection);

        internal static GameObject ProjectMapBlood(Vector3 point, Vector3 normal, float size, float roll, int variant, Color32 tint)
        {
            var texture = PrecacheAsset<Texture>($"{BulletDecals.TextureRoot}blood{1 + Mathf.Abs(variant) % 8}.png");
            if (texture == null) return null;
            return Project(null, point, normal, GetTextureMaterial(texture, TextureBlend.BloodColor, true), Vector2.one * size, 0f,
                Mathf.Max(.25f, size * .5f), roll, tint, persistent: true);
        }

        public static void ProjectBlood(RaycastHit hit, Color colour, float size = .1f, float lifetime = 100f) =>
            Project(hit.collider, hit.point, hit.normal, GetTextureMaterial(null, TextureBlend.BloodColor, false),
                Vector2.one * size, lifetime, 0f, Random.Range(0f, 360f), colour, group: BloodGroup);

        internal static GameObject ProjectGore(Collider receiver, Vector3 point, Vector3 normal, float size, Color32 tint)
        {
            var texture = PrecacheAsset<Texture>($"{BulletDecals.TextureRoot}blood{Random.Range(1, 9)}.png");
            if (texture == null) return null;
            bool removeGray = receiver == null || BulletDecals.GetSurface(receiver) != SurfaceType.Glass;
            return Project(receiver, point, normal, GetTextureMaterial(texture, TextureBlend.BloodColor, removeGray),
                Vector2.one * size, bulletHoleLifetime * 3f, Mathf.Max(.15f, size * .5f), Random.Range(0f, 360f), tint);
        }

        internal static GameObject ProjectGibContact(Collider receiver, Vector3 point, Vector3 normal,
            float size, Color32 tint, bool alien)
        {
            string mark = alien ? $"yblood{Random.Range(1, 7)}" : $"blood{Random.Range(1, 9)}";
            var texture = PrecacheAsset<Texture>($"{BulletDecals.TextureRoot}{mark}.png");
            if (!texture) return null;
            bool removeGray = BulletDecals.GetSurface(receiver) != SurfaceType.Glass;
            return Project(receiver, point, normal, GetTextureMaterial(texture, TextureBlend.BloodColor, removeGray),
                Vector2.one * size, bulletHoleLifetime * 3f, .15f, Random.Range(0f, 360f), tint,
                nearbyReceivers: false);
        }

        internal const string PaintGroup = "paint";
        private sealed class PendingPaint
        {
            internal Vector3 Point;
            internal Vector3 Normal;
            internal float Radius;
            internal float Diameter;
            internal float Lifetime;
            internal Color32 Tint;
        }

        private static readonly Dictionary<MeshFilter, List<PendingPaint>> PendingPaintSplats = new();

        internal static bool ProjectPaint(Collider receiver, Vector3 point, Vector3 normal, float diameter, Color32 tint, float lifetime)
        {
            if (receiver == null || !float.IsFinite(diameter) || diameter <= 0f ||
                !float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z) ||
                !float.IsFinite(normal.sqrMagnitude) || normal.sqrMagnitude < .0001f) return false;
            Blobulator.BlobulatorSystem.NotifyPaintProjected(receiver, point, normal, diameter, tint, lifetime);
            if (Blobulator.PaintMapSystem.SplatNormalTexture == null)
                Blobulator.PaintMapSystem.SplatNormalTexture = PrecacheAsset<Texture>($"{BulletDecals.TextureRoot}gel_splatnormal.png");
            var splat = new PendingPaint { Point = point, Normal = normal, Radius = diameter * 0.5f, Diameter = diameter, Lifetime = lifetime, Tint = tint };
            if (Blobulator.PaintMapSystem.Paint(receiver, point, splat.Radius, tint)) return true;
            if (ProjectPaintFromReader(receiver, splat)) return true;
            return ProjectPaintDecal(receiver, point, normal, diameter, tint, lifetime) != null;
        }

        private static bool ProjectPaintFromReader(Collider receiver, PendingPaint splat)
        {
            var filter = Blobulator.PaintMapSystem.FindFilterNeedingGeometry(receiver);
            if (filter == null) return false;
            if (PendingPaintSplats.TryGetValue(filter, out var waiting))
            {
                waiting.Add(splat);
                return true;
            }
            var queued = new List<PendingPaint> { splat };
            PendingPaintSplats[filter] = queued;
            Mesh source = filter.sharedMesh;
            var renderer = filter.GetComponent<MeshRenderer>();
            bool batched = renderer != null && renderer.isPartOfStaticBatch;
            int first = batched ? renderer.subMeshStartIndex : 0;
            int count = batched ? renderer.sharedMaterials.Length : source.subMeshCount;
            DecalMeshReader.Read(source, geometry =>
            {
                PendingPaintSplats.Remove(filter);
                Blobulator.PaintMapReceiver map = null;
                if (geometry != null && filter != null)
                {
                    var vertices = geometry.Positions;
                    if (batched)
                    {
                        vertices = new Vector3[geometry.Positions.Length];
                        for (int i = 0; i < vertices.Length; i++) vertices[i] = filter.transform.InverseTransformPoint(geometry.Positions[i]);
                    }
                    var triangles = new List<int>();
                    for (int s = first; s < first + count && s < geometry.Submeshes.Length; s++) triangles.AddRange(geometry.Submeshes[s]);
                    map = Blobulator.PaintMapSystem.Register(filter, vertices, triangles.ToArray());
                }
                foreach (var paint in queued)
                {
                    if (map != null && Blobulator.PaintMapSystem.Paint(map, paint.Point, paint.Radius, paint.Tint)) continue;
                    var target = receiver != null ? receiver : (filter != null ? filter.GetComponent<Collider>() : null);
                    if (target != null) ProjectPaintDecal(target, paint.Point, paint.Normal, paint.Diameter, paint.Tint, paint.Lifetime);
                }
            }, cacheReadable: true);
            return true;
        }

        private static GameObject ProjectPaintDecal(Collider receiver, Vector3 point, Vector3 normal, float size, Color32 tint, float lifetime)
        {
            string first = Random.value < .7f ? "004" : "003";
            string second = first == "004" ? "003" : "004";
            var texture = PrecacheAsset<Texture>($"{BulletDecals.TextureRoot}gel_splatter{first}.png");
            if (texture == null)
            {
                Log.Warn($"gel_splatter{first}.png is missing from the bundle, using gel_splatter{second}.png");
                texture = PrecacheAsset<Texture>($"{BulletDecals.TextureRoot}gel_splatter{second}.png");
            }
            if (texture == null)
            {
                Log.Warn("neither gel_splatter004.png nor gel_splatter003.png is in the bundle, no gel decal");
                return null;
            }
            var material = Blobulator.PaintMapSystem.GetSplatMaterial(texture) ??
                GetTextureMaterial(texture, TextureBlend.BloodColor, false);
            return Project(receiver, point, normal, material,
                Vector2.one * size, lifetime, Mathf.Max(.1f, size), Random.Range(0f, 360f), tint, group: PaintGroup,
                nearbyReceivers: true);
        }

        internal static Material GoreBloodMaterial(int variant) =>
            GetTextureMaterial(PrecacheAsset<Texture>($"{BulletDecals.TextureRoot}blood{1 + Mathf.Abs(variant) % 8}.png"),
                TextureBlend.BloodColor, true);

        internal static void CreateImpact(Collider collider, Vector3 point, Vector3 normal, GameObject prefab,
            bool isBlood, float lifetime, SurfaceType? surface = null, Vector3 shotDirection = default)
        {
            if (normal.sqrMagnitude < .0001f) return;
            if (collider == null)
                collider = FindSurface(point, normal.normalized, .15f);

            var hitSurface = surface ?? BulletDecals.GetSurface(collider);
            var mark = BulletDecals.Select(collider, hitSurface, isBlood);
            if (mark.Folder == null) return;
            bool flesh = mark.Tint.HasValue || mark.Folder == "alienflesh";
            string group = flesh ? BloodGroup : mark.Folder;
            VRRig rig = null;
            var player = flesh ? BulletDecals.FindPlayer(collider, out rig) : null;
            var playerModel = rig != null ? rig.transform : player;
            var texture = collider != null
                ? PrecacheAsset<Texture>($"{BulletDecals.TextureRoot}{mark.Folder}/{mark.Prefix}{Random.Range(1, 6)}.png")
                : null;
            var blend = mark.Folder == "glass" ? TextureBlend.Glass :
                mark.Folder == "metal" ? TextureBlend.Metal :
                mark.Tint.HasValue ? TextureBlend.BloodColor : TextureBlend.Alpha;
            bool removeGray = flesh || hitSurface != SurfaceType.Glass;
            var material = GetTextureMaterial(texture, blend, removeGray);
            var renderer = prefab != null ? prefab.GetComponentInChildren<MeshRenderer>(true) : null;
            var size = flesh ? Vector2.one * .15f : Vector2.one * .075f;
            if (!flesh && renderer != null)
            {
                var scale = renderer.transform.lossyScale;
                var root = prefab.transform.lossyScale;
                size = new Vector2(Mathf.Abs(scale.x / root.x), Mathf.Abs(scale.y / root.y));
            }

            if (material != null)
                Project(collider, point, normal, material, size, lifetime, player != null ? .28f : 0f, Random.Range(0f, 360f),
                    mark.Tint ?? (Color32)Color.white, playerModel, shotDirection, group);
            else if (flesh && GPBDecal.BloodMaterial != null)
                Project(collider, point, normal, GPBDecal.BloodMaterial, size, lifetime, player != null ? .28f : 0f, 0f,
                    null, playerModel, shotDirection, group);
            else if (renderer != null)
                Project(collider, point, normal, renderer.sharedMaterial, size, lifetime, 0f, 0f,
                    null, playerModel, shotDirection, group);

            if (prefab != null && renderer == null)
            {
                var effect = Object.Instantiate(prefab, point, Quaternion.FromToRotation(Vector3.forward, normal));
                if (collider != null) effect.transform.SetParent(collider.transform, true);
                Object.Destroy(effect, lifetime);
            }
        }

        private static string TextureGroup(Texture texture)
        {
            if (texture == null) return null;
            var name = texture.name;
            if (name.StartsWith("blood", System.StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("yblood", System.StringComparison.OrdinalIgnoreCase))
                return BloodGroup;
            if (name.StartsWith("scorch", System.StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("smscorch", System.StringComparison.OrdinalIgnoreCase))
                return "scorch";
            return null;
        }

        private enum TextureBlend { Alpha, BloodColor, Glass, Metal }
        private const string DecalShaderPath = "assets/bundledassets/gphys/shaders/dec.shadergraph";
        private const string DecalShaderName = "Shader Graphs/Dec";
        private static Shader decalShader;
        private static readonly Dictionary<(Texture, TextureBlend, bool), Material> TextureMaterials = new();

        private static Material GetTextureMaterial(Texture texture, TextureBlend blend, bool removeGrayBackground)
        {
            if (texture == null) return null;
            var key = (texture, blend, blend != TextureBlend.Glass && removeGrayBackground);
            if (TextureMaterials.TryGetValue(key, out var cached) && cached != null) return cached;

            if (blend != TextureBlend.Glass && GetDecalShader() is Shader graph)
            {
                var decal = new Material(graph) { name = texture.name + " decal", renderQueue = (int)RenderQueue.Transparent + 10 };
                decal.SetTexture("_Texture2D", texture);
                decal.SetInt("_RemoveGrayBackground", removeGrayBackground ? 1 : 0);
                decal.SetInt("_UseVertexBloodColor", blend == TextureBlend.BloodColor ? 1 : 0);
                if (blend == TextureBlend.Metal)
                    decal.SetFloat("_GrayDarknessScale", QualitySettings.activeColorSpace == ColorSpace.Linear ? .47f : .20f);
                TextureMaterials[key] = decal;
                return decal;
            }

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            var material = new Material(shader) { name = texture.name + " decal", renderQueue = (int)RenderQueue.Transparent + 10 };
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Smoothness", 0.145f);
            // make workflow mode metallic, and use alpha clipping

            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (blend == TextureBlend.BloodColor)
            {
                material.EnableKeyword("_COLORCOLOR_ON");
            }
            else if (blend == TextureBlend.Glass)
            {
                float factor = QualitySettings.activeColorSpace == ColorSpace.Linear ? .5f / Mathf.GammaToLinearSpace(.5f) : 1f;
                material.SetVector("_BaseColor", new Vector4(factor, factor, factor, 1f));
                material.SetFloat("_SrcBlend", (float)BlendMode.DstColor);
                material.SetFloat("_DstBlend", (float)BlendMode.SrcColor);
                material.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero);
                material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            }
            TextureMaterials[key] = material;
            return material;
        }

        private static Shader GetDecalShader()
        {
            if (decalShader != null) return decalShader;
            var mainBundle = Plugin.Instance?.AssetBundle;
            var loaded = mainBundle != null ? mainBundle.LoadAsset<Shader>(DecalShaderPath) : null;
            if (IsProjectionGraph(loaded)) return decalShader = loaded;
            loaded = Shader.Find(DecalShaderName);
            if (IsProjectionGraph(loaded)) return decalShader = loaded;

            using var resource = typeof(DecalSystem).Assembly.GetManifestResourceStream("GPhys.ProjectedDecalShader");
            if (resource != null)
            {
                using var data = new MemoryStream();
                resource.CopyTo(data);
                var bundle = AssetBundle.LoadFromMemory(data.ToArray());
                if (bundle != null)
                {
                    loaded = bundle.LoadAsset<Shader>(DecalShaderPath);
                    if (IsProjectionGraph(loaded)) decalShader = loaded;
                    bundle.Unload(false);
                }
            }
            return decalShader;
        }

        private static bool IsProjectionGraph(Shader shader) =>
            shader != null && shader.isSupported && shader.FindPropertyIndex("_UseVertexBloodColor") >= 0 &&
            shader.FindPropertyIndex("_GrayDarknessScale") >= 0;

        private static Collider FindSurface(Vector3 point, Vector3 normal, float depth)
        {
            float reach = Mathf.Max(.02f, depth * .5f);
            return Physics.Raycast(point + normal * reach, -normal, out var hit, reach * 2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.collider : null;
        }

        private static void ProjectOntoReceiver(DecalInstance owner, Collider receiver, DecalProjection projection, Material material,
            Dictionary<Renderer, bool> renderers, Transform playerModel = null, bool primary = false)
        {
            if (receiver != null && receiver.GetComponentInParent<GPhys.Types.Objects.Ep3Blob>() != null) return;
            if (playerModel != null)
            {
                foreach (var renderer in playerModel.GetComponentsInChildren<Renderer>())
                    TrySurface(renderer);
                return;
            }

            for (Transform ancestor = receiver.transform; ancestor != null; ancestor = ancestor.parent)
            {
                if (TrySurface(ancestor.GetComponent<SkinnedMeshRenderer>()) ||
                    TrySurface(ancestor.GetComponent<MeshRenderer>()))
                    return;
                if (receiver.attachedRigidbody != null && ancestor == receiver.attachedRigidbody.transform) break;
            }

            Transform group = receiver.attachedRigidbody != null ? receiver.attachedRigidbody.transform : receiver.transform;
            bool found = false;
            foreach (var renderer in group.GetComponentsInChildren<Renderer>())
                found |= TrySurface(renderer);
            if (found) return;

            var npc = receiver.GetComponentInParent<GNPC>();
            if (npc != null && npc.transform != group && group.IsChildOf(npc.transform))
            {
                foreach (var skinned in npc.GetComponentsInChildren<SkinnedMeshRenderer>())
                    if (!skinned.transform.IsChildOf(group))
                        found |= TrySurface(skinned);
                if (found) return;
            }

            if (receiver.attachedRigidbody != null)
            {
                foreach (var skinned in group.root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (skinned.rootBone != null && receiver.transform.IsChildOf(skinned.rootBone))
                        found |= TrySurface(skinned);
                }
                if (found) return;
            }

            if (receiver is MeshCollider meshCollider && meshCollider.sharedMesh != null)
                ProjectMesh(owner, receiver.transform, null, meshCollider.sharedMesh, receiver.transform.localToWorldMatrix,
                    projection, material, 0, meshCollider.sharedMesh.subMeshCount, meshCollider);
            else if (receiver is BoxCollider box)
            {
                // nobody can see the box, so a mark on it just floats.
                if (npc != null && HasVisibleSkin(npc)) return;
                var footprint = owner.CreateFootprint();
                var mesh = projection.Build(BoxGeometry,
                    box.transform.localToWorldMatrix * Matrix4x4.TRS(box.center, Quaternion.identity, box.size),
                    box.transform.worldToLocalMatrix, 0, 1, null, footprint);
                AddPiece(owner, box.transform, null, null, mesh, material, footprint, collider: box);
            }
            else if (receiver is TerrainCollider terrain && terrain.terrainData != null)
            {
                var worldToTerrain = terrain.transform.worldToLocalMatrix;
                var geometry = TerrainGeometry(terrain, projection.WorldBounds, worldToTerrain);
                if (geometry != null)
                {
                    var footprint = owner.CreateFootprint();
                    var mesh = projection.Build(geometry, terrain.transform.localToWorldMatrix, worldToTerrain, 0, 1, null, footprint);
                    AddPiece(owner, terrain.transform, null, null, mesh, material, footprint, collider: terrain);
                }
            }

            bool TrySurface(Renderer renderer)
            {
                if (renderer == null) return false;
                if (renderers.TryGetValue(renderer, out bool projected)) return projected;
                projected = TryRenderer(owner, renderer, projection, material, primary);
                renderers.Add(renderer, projected);
                return projected;
            }
        }

        private static bool TryRenderer(DecalInstance owner, Renderer renderer, DecalProjection projection, Material material,
            bool alignSkin)
        {
            if (!renderer.enabled || renderer.forceRenderingOff || renderer.GetComponent<DecalPiece>() != null ||
                renderer.GetComponent<RealtimeDecalMesh>() != null ||
                renderer.GetComponentInParent<Blobulator.PaintMapReceiver>()?.Shell == renderer.gameObject)
                return false;

            if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
            {
                if (!skinned.bounds.Intersects(alignSkin ? projection.SkinSearchBounds : projection.WorldBounds)) return false;
                var pose = GetSkinPose(skinned);
                var baked = pose.Bake();
                var bindings = new List<DecalSkinVertex>();
                var footprint = owner.CreateFootprint();
                var geometry = DecalMeshData.FromCpu(baked);
                var meshToWorld = skinned.transform.localToWorldMatrix;
                var worldToSkin = skinned.transform.worldToLocalMatrix;
                var mesh = alignSkin ? projection.BuildOnSkin(geometry, meshToWorld, worldToSkin, bindings, footprint) :
                    projection.Build(geometry, meshToWorld, worldToSkin, 0, baked.subMeshCount, bindings, footprint);
                AddPiece(owner, skinned.transform, skinned, skinned.sharedMesh, mesh, material, footprint, pose, bindings);
                pose.ReleaseIfUnused();
                return mesh != null;
            }

            if (renderer is not MeshRenderer meshRenderer || !renderer.bounds.Intersects(projection.WorldBounds) ||
                !renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null)
                return false;

            Mesh source = filter.sharedMesh;
            int firstSubmesh = meshRenderer.isPartOfStaticBatch ? meshRenderer.subMeshStartIndex : 0;
            int submeshCount = meshRenderer.isPartOfStaticBatch ? meshRenderer.sharedMaterials.Length : source.subMeshCount;
            ProjectMesh(owner, renderer.transform, renderer, source, renderer.localToWorldMatrix, projection, material,
                firstSubmesh, submeshCount);
            return true;
        }

        private static void ProjectMesh(DecalInstance owner, Transform parent, Renderer renderer, Mesh source,
            Matrix4x4 meshToWorld, DecalProjection projection, Material material, int firstSubmesh, int submeshCount,
            Collider collider = null)
        {
            Matrix4x4 worldToParentAtHit = parent.worldToLocalMatrix;
            owner.Pending++;
            DecalMeshReader.Read(source, geometry =>
            {
                if (owner == null || owner.Cancelled) return;
                try
                {
                    if (geometry != null && parent != null && material != null && source != null)
                    {
                        var footprint = owner.CreateFootprint();
                        var mesh = projection.Build(geometry, meshToWorld, worldToParentAtHit, firstSubmesh, submeshCount, null, footprint);
                        AddPiece(owner, parent, renderer, source, mesh, material, footprint, collider: collider);
                    }
                }
                finally
                {
                    owner.Pending--;
                    owner.CompleteProjection();
                }
            });
        }

        private static void AddPiece(DecalInstance owner, Transform parent, Renderer receiver, Mesh source, Mesh mesh,
            Material material, DecalFootprint footprint, DecalSkinPose pose = null, List<DecalSkinVertex> bindings = null,
            Collider collider = null)
        {
            if (mesh == null) return;
            if (owner.VertexColor is Color32 color)
            {
                var colors = new Color32[mesh.vertexCount];
                System.Array.Fill(colors, color);
                mesh.colors32 = colors;
            }
            var piece = new GameObject("Decal mesh", typeof(MeshFilter), typeof(MeshRenderer), typeof(DecalPiece));
            piece.layer = receiver != null ? receiver.gameObject.layer : parent.gameObject.layer;
            piece.transform.SetParent(parent == owner.transform.parent ? owner.transform : parent, false);
            piece.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = piece.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            if (receiver != null) renderer.renderingLayerMask = receiver.renderingLayerMask;
            var lifetime = piece.GetComponent<DecalPiece>();
            lifetime.Owner = owner;
            lifetime.Mesh = mesh;
            lifetime.Receiver = receiver;
            lifetime.ContactSurface = receiver != null ? (Object)receiver : collider;
            lifetime.Footprint = footprint;
            lifetime.MeshFilter = receiver is MeshRenderer ? receiver.GetComponent<MeshFilter>() : null;
            lifetime.Source = source;
            lifetime.DecalRenderer = renderer;
            lifetime.Skin = pose;
            lifetime.Bindings = bindings;
            if (pose != null) pose.Retain(lifetime);
            owner.Add(lifetime);
        }

        internal static readonly DecalMeshData BoxGeometry = new(new[]
        {
            new Vector3(-.5f, -.5f, -.5f), new Vector3(.5f, -.5f, -.5f),
            new Vector3(.5f, .5f, -.5f), new Vector3(-.5f, .5f, -.5f),
            new Vector3(-.5f, -.5f, .5f), new Vector3(.5f, -.5f, .5f),
            new Vector3(.5f, .5f, .5f), new Vector3(-.5f, .5f, .5f)
        }, new[]
        {
            new[] { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 4, 7, 0, 7, 3,
                1, 2, 6, 1, 6, 5, 0, 1, 5, 0, 5, 4, 3, 7, 6, 3, 6, 2 }
        });

        internal static DecalMeshData TerrainGeometry(TerrainCollider terrain, Bounds world, Matrix4x4 worldToTerrain)
        {
            var data = terrain.terrainData;
            var terrainToWorld = terrain.transform.localToWorldMatrix;
            var down = terrainToWorld.MultiplyVector(Vector3.down);
            Vector3 extents = world.extents;
            var x = worldToTerrain.MultiplyVector(Vector3.right * extents.x);
            var y = worldToTerrain.MultiplyVector(Vector3.up * extents.y);
            var z = worldToTerrain.MultiplyVector(Vector3.forward * extents.z);
            Vector3 center = worldToTerrain.MultiplyPoint3x4(world.center);
            float extentX = Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x);
            float extentZ = Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z);
            Vector3 scale = data.heightmapScale;
            int resolution = data.heightmapResolution;
            int last = resolution - 1;
            int minX = Mathf.Clamp(Mathf.FloorToInt((center.x - extentX) / scale.x), 0, last);
            int minZ = Mathf.Clamp(Mathf.FloorToInt((center.z - extentZ) / scale.z), 0, last);
            int width = Mathf.Clamp(Mathf.CeilToInt((center.x + extentX) / scale.x), 0, last) - minX + 1;
            int height = Mathf.Clamp(Mathf.CeilToInt((center.z + extentZ) / scale.z), 0, last) - minZ + 1;
            if (width < 2 || height < 2) return null;

            var heights = data.GetHeights(minX, minZ, width, height);
            var positions = new Vector3[width * height];
            var vertexIds = new int[positions.Length];
            var indices = new List<int>();
            for (int row = 0; row < height; row++)
            for (int col = 0; col < width; col++)
            {
                int index = row * width + col;
                vertexIds[index] = (minZ + row) * resolution + minX + col;
                positions[index] = new Vector3((minX + col) * scale.x, heights[row, col] * scale.y, (minZ + row) * scale.z);
                if (row == height - 1 || col == width - 1 || data.IsHole(minX + col, minZ + row)) continue;

                float a = heights[row, col] * scale.y;
                float b = heights[row, col + 1] * scale.y;
                float c = heights[row + 1, col] * scale.y;
                float d = heights[row + 1, col + 1] * scale.y;
                float diagonalAD = (a + d) * .5f;
                float diagonalBC = (b + c) * .5f;
                bool splitAD = false;
                if (Mathf.Abs(diagonalAD - diagonalBC) > .0001f)
                {
                    float top = Mathf.Max(diagonalAD, diagonalBC) + .02f;
                    var cellCenter = new Vector3((minX + col + .5f) * scale.x, top, (minZ + row + .5f) * scale.z);
                    var ray = new Ray(terrainToWorld.MultiplyPoint3x4(cellCenter), down.normalized);
                    float distance = (top - Mathf.Min(diagonalAD, diagonalBC) + .02f) * down.magnitude;
                    if (terrain.Raycast(ray, out var hit, distance))
                    {
                        float heightAtCenter = worldToTerrain.MultiplyPoint3x4(hit.point).y;
                        splitAD = Mathf.Abs(heightAtCenter - diagonalAD) < Mathf.Abs(heightAtCenter - diagonalBC);
                    }
                }

                indices.Add(index);
                indices.Add(index + width);
                indices.Add(splitAD ? index + width + 1 : index + 1);
                indices.Add(splitAD ? index : index + 1);
                indices.Add(splitAD ? index + width + 1 : index + width);
                indices.Add(splitAD ? index + 1 : index + width + 1);
            }
            return new DecalMeshData(positions, new[] { indices.ToArray() }, vertexIds: vertexIds);
        }
    }
}
