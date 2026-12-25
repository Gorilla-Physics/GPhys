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
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcGeometry : IDisposable
    {
        internal const string GraphName = "Shader Graphs/GoldSrc BSP";
        internal const string GraphPath = "Assets/BundledAssets/GPhys/Shaders/GoldSrc BSP.shadergraph";
        internal const string SkyBrushPath = "Assets/BundledAssets/GPhys/Shaders/GoldSrc Sky Brush.shader";
        internal static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        internal static readonly int LightMap = Shader.PropertyToID("_BspLightMap");
        private static readonly int LightScale = Shader.PropertyToID("_BspLightScale");
        private static readonly int Opacity = Shader.PropertyToID("_BspOpacity");
        private static AssetBundle shaderBundle;
        private static Shader mapShader;
        internal static Shader SkyBrushShader;
        private readonly List<Object> assets = new();
        private readonly List<MeshRenderer> skyBrushes = new();
        private readonly Dictionary<(int Texture, int Page, byte Opacity, bool Additive), Material> materials = new();
        private Shader brushShader;
        internal readonly GameObject Root;
        internal readonly Dictionary<MapEntity, GameObject> Brushes = new();
        internal GoldSrcSky Skybox { get; private set; }
        internal GoldSrcLightmaps Lightmaps { get; private set; }
        internal readonly Dictionary<Collider, int[]> ProbeFaces = new();

        private GoldSrcGeometry()
        {
            Root = new GameObject("mapparent") { isStatic = true };
        }

        internal static GoldSrcGeometry Build(GoldSrcBsp bsp, string[] gameDirectories, Shader shader)
        {
            if (!shader || !shader.isSupported)
                throw new InvalidOperationException("The GoldSrc BSP Shader Graph is unavailable.");
            var geometry = new GoldSrcGeometry();
            try
            {
                geometry.BuildMap(bsp, gameDirectories, shader);
                return geometry;
            }
            catch
            {
                geometry.Dispose();
                throw;
            }
        }

        internal static Shader LoadShader()
        {
            if (mapShader) return mapShader;
            using var resource = typeof(GoldSrcGeometry).Assembly.GetManifestResourceStream("GPhys.GoldSrcBspShader");
            if (resource == null) throw new InvalidOperationException("Missing GoldSrc BSP shader bundle.");
            using var bytes = new MemoryStream();
            resource.CopyTo(bytes);
            if (!shaderBundle) shaderBundle = AssetBundle.LoadFromMemory(bytes.ToArray());
            if (shaderBundle) SkyBrushShader = shaderBundle.LoadAsset<Shader>(SkyBrushPath);
            return mapShader = shaderBundle ? shaderBundle.LoadAsset<Shader>(GraphPath) : null;
        }

        private void BuildMap(GoldSrcBsp bsp, string[] directories, Shader shader)
        {
            brushShader = shader;
            var packed = new GoldSrcLightmaps(bsp);
            Lightmaps = packed;
            var regions = new GoldSrcLightmaps.Region[bsp.Surfaces.Length];
            for (int i = 0; i < bsp.Surfaces.Length; i++)
                regions[i] = packed.Add(bsp.Surfaces[i]);
            var lightmaps = packed.Upload(Own);
            var textures = new Texture2D[bsp.Textures.Length];
            float lightScale = bsp.Colours.Overbright
                ? (QualitySettings.activeColorSpace == ColorSpace.Linear ? Mathf.GammaToLinearSpace(2f) : 2f)
                : 1f;
            var animated = new List<(Material Material, Texture2D[] Frames)>();
            var sequences = Enumerable.Range(0, bsp.TextureNames.Length)
                .Where(index => bsp.Textures[index] != null && IsAnimationFrame(bsp.TextureNames[index]))
                .GroupBy(index =>
                {
                    string name = bsp.TextureNames[index];
                    return (name.Substring(2).ToLowerInvariant(), char.IsDigit(name[1]));
                })
                .Select(group => group.OrderBy(index => char.ToUpperInvariant(bsp.TextureNames[index][1])).ToArray())
                .Where(frames => frames.Length > 1)
                .SelectMany(frames => frames.Select(index => (Index: index, Frames: frames)))
                .ToDictionary(frame => frame.Index, frame => frame.Frames);

            Texture2D TextureFor(int index)
            {
                if (!textures[index]) textures[index] = Upload(bsp.Textures[index], bsp.TextureNames[index], TextureWrapMode.Repeat);
                return textures[index];
            }

            var alternateFrames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < textures.Length; i++)
                if (bsp.Textures[i] != null && bsp.TextureNames[i] is string name && name.Length > 2 &&
                    name[0] == '+' && char.ToUpperInvariant(name[1]) == 'A')
                    alternateFrames.TryAdd(name.Substring(2), i);
            Texture2D AlternateFor(int index)
            {
                if (index < 0 || index >= textures.Length || !IsAnimationFrame(bsp.TextureNames[index])) return null;
                return alternateFrames.TryGetValue(bsp.TextureNames[index].Substring(2), out int frame) ? TextureFor(frame) : null;
            }

            Material MaterialFor(int texture, int page, byte opacity, bool additive)
            {
                var key = (texture, page, opacity, additive);
                if (materials.TryGetValue(key, out var found)) return found;
                var source = texture >= 0 && texture < textures.Length ? bsp.Textures[texture] : null;
                var material = Own(new Material(shader));
                if (source == null)
                {
                    material.name = "Missing BSP texture";
                    material.SetTexture(BaseMap, Texture2D.grayTexture);
                }
                else
                {
                    material.name = bsp.TextureNames[texture];
                    if (sequences.TryGetValue(texture, out var sequence))
                    {
                        var frames = sequence.Select(TextureFor).ToArray();
                        animated.Add((material, frames));
                        material.SetTexture(BaseMap, frames[0]);
                    }
                    else material.SetTexture(BaseMap, TextureFor(texture));
                }
                material.SetTexture(LightMap, page < 0 ? Texture2D.whiteTexture : lightmaps[page]);
                material.SetFloat(LightScale, page < 0 ? 1f : lightScale);
                ConfigureBrushMaterial(material, opacity, additive);
                materials.Add(key, material);
                return material;
            }

            var world = bsp.Models[0];
            var worldPlanes = new Dictionary<(Vector3Int Normal, int Offset), List<Bounds>>();
            for (int i = world.FirstFace; i < world.FirstFace + world.FaceCount; i++)
            {
                var face = bsp.Surfaces[i];
                var plane = PlaneKey(face, Vector3.zero);
                if (!worldPlanes.TryGetValue(plane, out var bounds)) worldPlanes.Add(plane, bounds = new List<Bounds>());
                bounds.Add(FaceBounds(face, Vector3.zero));
            }
            AddBrush(world, null, bsp, regions, MaterialFor, AlternateFor, worldPlanes);
            foreach (var entity in bsp.Entities)
            {
                string model = entity.Get("model");
                if (model.Length > 1 && model[0] == '*' && int.TryParse(model.Substring(1), out int index) &&
                    index > 0 && index < bsp.Models.Length)
                    AddBrush(bsp.Models[index], entity, bsp, regions, MaterialFor, AlternateFor, worldPlanes);
            }
            if (animated.Count != 0) Root.AddComponent<GoldSrcTextureAnimation>().Sequences = animated;

            Skybox = LoadSkybox(bsp.World.Get("skyname"), directories, bsp.Colours.Texture, shader);
        }

        internal void AddMapDecals(GoldSrcBsp bsp, string[] directories)
        {
            Physics.SyncTransforms();
            using var wads = new GoldSrcWads(directories, "decals.wad", bsp.Colours.Texture);
            var textures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
            var meshes = new Dictionary<Mesh, DecalMeshData>();
            var workspace = new DecalProjection.Workspace();
            var directions = new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
            foreach (var entity in bsp.Entities)
            {
                if (entity.ClassName != "infodecal" || !entity.TryGetOrigin(out var origin)) continue;
                string name = entity.Get("texture");
                if (!textures.TryGetValue(name, out var texture))
                {
                    var source = wads.Load(name, decal: true);
                    texture = source == null ? null : Upload(source, name, TextureWrapMode.Clamp);
                    textures.Add(name, texture);
                }
                if (!texture) continue;
                var position = GoldSrcBsp.ToWorld(origin);
                RaycastHit surface = default;
                float nearest = float.PositiveInfinity;
                foreach (var direction in directions)
                {
                    if (!Physics.Raycast(position + direction * .12f, -direction, out var hit, .24f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || !ProbeFaces.ContainsKey(hit.collider)) continue;
                    float distance = (position - hit.point).sqrMagnitude;
                    if (distance >= nearest) continue;
                    surface = hit;
                    nearest = distance;
                }
                if (!surface.collider || !surface.collider.TryGetComponent<MeshFilter>(out var filter) ||
                    !surface.collider.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                var sourceMesh = filter.sharedMesh;
                if (!meshes.TryGetValue(sourceMesh, out var data)) meshes.Add(sourceMesh, data = DecalMeshData.FromCpu(sourceMesh));
                Vector2 size = new Vector2(texture.width, texture.height) * GoldSrcBsp.UnitsToMetres;
                var projection = new DecalProjection(surface.point, surface.normal, size, .02f, 0f);
                var receiver = surface.collider.transform;
                var surfaceMaterials = renderer.sharedMaterials;
                GameObject decal = null;
                for (int i = 0; i < surfaceMaterials.Length; i++)
                {
                    Mesh mesh = projection.Build(data, receiver.localToWorldMatrix, receiver.worldToLocalMatrix,
                        i, 1, null, workspace: workspace, useChunks: true);
                    if (!mesh) continue;
                    if (!decal)
                    {
                        decal = new GameObject("BSP decal " + name);
                        decal.transform.SetParent(receiver, false);
                        decal.transform.localPosition = receiver.InverseTransformVector(surface.normal * .0015f);
                        Brushes.Add(entity, decal);
                    }
                    var piece = new GameObject("Decal surface");
                    piece.transform.SetParent(decal.transform, false);
                    piece.AddComponent<MeshFilter>().sharedMesh = Own(mesh);
                    var visual = piece.AddComponent<MeshRenderer>();
                    var material = Own(new Material(brushShader) { name = name });
                    ConfigureBrushMaterial(material, 255, false, blendAlpha: true);
                    material.SetTexture(BaseMap, texture);
                    material.SetTexture(LightMap, surfaceMaterials[i].GetTexture(LightMap));
                    material.SetFloat(LightScale, surfaceMaterials[i].GetFloat(LightScale));
                    material.renderQueue = (int)RenderQueue.Transparent - 20;
                    visual.sharedMaterial = material;
                    visual.lightProbeUsage = LightProbeUsage.Off;
                    visual.shadowCastingMode = ShadowCastingMode.Off;
                    visual.enabled = entity.Get("targetname").Length == 0;
                }
            }
        }

        private void AddBrush(GoldSrcBsp.GoldSrcModel model, MapEntity entity, GoldSrcBsp bsp,
            GoldSrcLightmaps.Region[] regions, Func<int, int, byte, bool, Material> materialFor, Func<int, Texture2D> alternateFor,
            Dictionary<(Vector3Int Normal, int Offset), List<Bounds>> worldPlanes)
        {
            string name = entity?.ClassName ?? "worldspawn";
            if (GoldSrcActor.IsVolume(name) || name is "func_mortar_field" or "func_monsterclip" or "env_bubbles" or "trigger_transition" or "trigger_endsection")
            {
                if (model.FaceCount > 0)
                {
                    var volume = new GameObject(name);
                    volume.transform.SetParent(Root.transform, false);
                    if (entity.TryGetOrigin(out var position)) volume.transform.localPosition = GoldSrcBsp.ToWorld(position);
                    var bounds = new Bounds(bsp.Surfaces[model.FirstFace].Points[0], Vector3.zero);
                    for (int i = model.FirstFace; i < model.FirstFace + model.FaceCount; i++)
                        foreach (var point in bsp.Surfaces[i].Points) bounds.Encapsulate(point);
                    var box = volume.AddComponent<BoxCollider>();
                    box.center = bounds.center;
                    box.size = bounds.size;
                    box.isTrigger = true;
                    if (name is "trigger_transition" or "func_monsterclip" or "trigger_endsection")
                        GoldSrcEntityIO.AssignPlayerTriggerLayer(volume);
                    Brushes.Add(entity, volume);
                }
                return;
            }
            if (name.StartsWith("trigger_", StringComparison.Ordinal)) return;
            Vector3 translation = entity != null && entity.TryGetOrigin(out var rawOrigin) ? GoldSrcBsp.ToWorld(rawOrigin) : Vector3.zero;
            bool solid = name is not ("func_illusionary" or "func_water");
            if ((name == "func_conveyor" && entity.HasFlag(2)) ||
                ((name is "func_tracktrain" or "func_door" or "func_door_rotating") && entity.HasFlag(8))) solid = false;
            int.TryParse(entity?.Get("rendermode"), out int mode);
            byte opacity = 255;
            if (mode is 1 or 2 or 3 or 5 && byte.TryParse(entity.Get("renderamt"), out byte amount))
                opacity = amount;
            bool additive = mode is 3 or 5;
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var textureUv = new List<Vector2>();
            var lightUv = new List<Vector2>();
            var submeshes = new Dictionary<(int Texture, int Page), List<int>>();
            var collisionPositions = new List<Vector3>();
            var collisionUvs = new List<Vector2>();
            var collisionPages = new List<int>();
            var collision = new List<int>();
            var skyPoints = new List<Vector3>();
            var skyIndices = new List<int>();
            for (int i = model.FirstFace; i < model.FirstFace + model.FaceCount; i++)
            {
                var face = bsp.Surfaces[i];
                string texture = face.Texture >= 0 && face.Texture < bsp.TextureNames.Length
                    ? bsp.TextureNames[face.Texture] ?? string.Empty : string.Empty;
                if (!GetWinding(face, out bool reverse, out var center, out var centerUv)) continue;
                bool sky = texture.StartsWith("sky", StringComparison.OrdinalIgnoreCase);
                bool liquid = texture.StartsWith("!", StringComparison.Ordinal);
                var region = regions[i];
                if (solid && !liquid && !IsClip(texture, "origin"))
                {
                    int before = collision.Count / 3;
                    AddTriangles(collision, collisionPositions.Count, face.Points.Length, reverse);
                    collisionPositions.AddRange(face.Points);
                    foreach (var uv in face.UV) collisionUvs.Add(region.GetUv(uv));
                    if (face.Points.Length > 3)
                    {
                        collisionPositions.Add(center);
                        collisionUvs.Add(region.GetUv(centerUv));
                    }
                    for (int tri = before; tri < collision.Count / 3; tri++) collisionPages.Add(region.Page);
                }
                if (sky && opacity != 0)
                {
                    AddTriangles(skyIndices, skyPoints.Count, face.Points.Length, reverse);
                    skyPoints.AddRange(face.Points);
                    if (face.Points.Length > 3) skyPoints.Add(center);
                }
                if (opacity == 0 || sky || IsClip(texture, "clip") || IsClip(texture, "origin") || IsClip(texture, "hint") ||
                    IsClip(texture, "skip") || IsClip(texture, "null") || IsClip(texture, "aaatrigger")) continue;

                var key = (face.Texture, region.Page);
                if (!submeshes.TryGetValue(key, out var triangles)) submeshes.Add(key, triangles = new List<int>());
                AddTriangles(triangles, positions.Count, face.Points.Length, reverse);
                var pixels = face.Texture >= 0 && face.Texture < bsp.Textures.Length ? bsp.Textures[face.Texture] : null;
                int width = pixels?.Width ?? 64, height = pixels?.Height ?? 64;
                bool overlay = name == "func_illusionary" && (mode is 2 or 4 or 5 || texture.StartsWith("{", StringComparison.Ordinal));
                if (!overlay && name is "func_wall" or "func_wall_toggle" or "func_illusionary" &&
                    worldPlanes.TryGetValue(PlaneKey(face, translation), out var backingFaces))
                {
                    var bounds = FaceBounds(face, translation);
                    overlay = backingFaces.Exists(backing => backing.Intersects(bounds));
                }
                Vector3 bias = overlay ? face.Normal * .002f : Vector3.zero;
                for (int p = 0; p < face.Points.Length; p++)
                {
                    positions.Add(face.Points[p] + bias);
                    normals.Add(face.Normal);
                    textureUv.Add(new Vector2(face.UV[p].x / width, 1f - face.UV[p].y / height));
                    lightUv.Add(region.GetUv(face.UV[p]));
                }
                if (face.Points.Length > 3)
                {
                    positions.Add(center + bias);
                    normals.Add(face.Normal);
                    textureUv.Add(new Vector2(centerUv.x / width, 1f - centerUv.y / height));
                    lightUv.Add(region.GetUv(centerUv));
                }
            }

            if (positions.Count == 0 && collision.Count == 0 && skyIndices.Count == 0) return;
            var brush = new GameObject(name) { isStatic = true };
            brush.transform.SetParent(Root.transform, false);
            if (entity != null) Brushes.Add(entity, brush);
            if (entity != null && entity.TryGetOrigin(out var origin))
                brush.transform.localPosition = GoldSrcBsp.ToWorld(origin);
            if (name == "func_rotating" && entity.TryGetVector("spawnorigin", out var pivot) && pivot != Vector3.zero)
                brush.transform.localPosition = GoldSrcBsp.ToWorld(pivot);
            if ((name is "func_train" or "func_rotating" or "func_door_rotating" or "func_rot_button" or "func_pendulum" or
                "func_tank" or "func_tanklaser" or "func_tankrocket" or "func_tankmortar") &&
                entity.TryGetBrushRotation(out var initialRotation))
                brush.transform.localRotation = initialRotation;
            if (skyIndices.Count != 0)
            {
                var opening = new GameObject("BSP sky brush") { isStatic = true };
                opening.transform.SetParent(brush.transform, false);
                var mesh = NewMesh("BSP sky brush", skyPoints);
                mesh.SetTriangles(skyIndices, 0);
                opening.AddComponent<MeshFilter>().sharedMesh = mesh;
                var surface = opening.AddComponent<MeshRenderer>();
                surface.shadowCastingMode = ShadowCastingMode.Off;
                surface.lightProbeUsage = LightProbeUsage.Off;
                skyBrushes.Add(surface);
            }
            if (positions.Count != 0)
            {
                var mesh = NewMesh(name, positions);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, textureUv);
                mesh.SetUVs(1, lightUv);
                mesh.subMeshCount = submeshes.Count;
                var meshMaterials = new Material[submeshes.Count];
                var alternates = name == "func_wall" && entity.Get("targetname").Length != 0
                    ? new Dictionary<int, Texture2D>() : null;
                int index = 0;
                foreach (var part in submeshes)
                {
                    mesh.SetTriangles(part.Value, index, false);
                    if (alternates != null && alternateFor(part.Key.Texture) is Texture2D frame && frame)
                        alternates.Add(index, frame);
                    meshMaterials[index++] = materialFor(part.Key.Texture, part.Key.Page, opacity, additive);
                }
                mesh.RecalculateBounds();
                brush.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = brush.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.sharedMaterials = meshMaterials;
                if (alternates?.Count > 0) brush.AddComponent<GoldSrcWallTexture>().Alternates = alternates;
            }
            if (collision.Count != 0)
            {
                var mesh = NewMesh(name + " collision", collisionPositions);
                mesh.SetUVs(1, collisionUvs);
                mesh.SetTriangles(collision, 0);
                var collider = brush.AddComponent<MeshCollider>();
                collider.sharedMesh = mesh;
                ProbeFaces.Add(collider, collisionPages.ToArray());
            }
        }

        private static (Vector3Int Normal, int Offset) PlaneKey(GoldSrcBsp.GoldSrcSurface face, Vector3 translation) =>
            (Vector3Int.RoundToInt(face.Normal * 4096f), Mathf.RoundToInt(Vector3.Dot(face.Normal, face.Points[0] + translation) * 2048f));

        private static Bounds FaceBounds(GoldSrcBsp.GoldSrcSurface face, Vector3 translation)
        {
            var bounds = new Bounds(face.Points[0] + translation, Vector3.zero);
            foreach (var point in face.Points) bounds.Encapsulate(point + translation);
            return bounds;
        }

        internal static void ConfigureBrushMaterial(Material material, byte opacity, bool additive, bool blendAlpha = false)
        {
            bool transparent = opacity < 255 || additive || blendAlpha;
            material.SetFloat(Opacity, opacity / 255f);
            material.SetFloat("_Surface", transparent ? 1 : 0);
            material.SetFloat("_Blend", additive ? 2 : 0);
            material.SetFloat("_AlphaClip", transparent ? 0 : 1);
            material.SetFloat("_AlphaToMask", 0);
            material.SetFloat("_ZWrite", transparent ? 0 : 1);
            material.SetFloat("_SrcBlend", (int)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
            var destination = additive ? BlendMode.One : transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero;
            material.SetFloat("_DstBlend", (int)destination);
            material.SetFloat("_SrcBlendAlpha", (int)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (int)destination);
            if (transparent)
            {
                material.DisableKeyword("_ALPHATEST_ON");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            else material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", transparent ? "Transparent" : "TransparentCutout");
            material.renderQueue = (int)(transparent ? RenderQueue.Transparent : RenderQueue.AlphaTest);
            material.SetShaderPassEnabled("DepthOnly", !transparent);
        }

        private static bool IsClip(string texture, string clip) => texture.Equals(clip, StringComparison.OrdinalIgnoreCase);
        private static bool IsAnimationFrame(string name) => name != null && name.Length > 2 && name[0] == '+' &&
            (name[1] is >= '0' and <= '9' || char.ToUpperInvariant(name[1]) is >= 'A' and <= 'J');

        private static bool GetWinding(GoldSrcBsp.GoldSrcSurface face, out bool reverse, out Vector3 center, out Vector2 uv)
        {
            var points = face.Points;
            center = Vector3.zero;
            uv = Vector2.zero;
            for (int i = 0; i < points.Length; i++)
            {
                center += points[i];
                uv += face.UV[i];
            }
            center /= points.Length;
            uv /= points.Length;
            float area = 0f;
            for (int i = 0; i < points.Length; i++)
                area += Vector3.Dot(Vector3.Cross(points[i] - center, points[(i + 1) % points.Length] - center), face.Normal);
            reverse = area < 0f;
            return Mathf.Abs(area) > 1e-10f;
        }

        private static void AddTriangles(List<int> indices, int start, int count, bool reverse)
        {
            if (count == 3)
            {
                indices.Add(start);
                indices.Add(start + (reverse ? 2 : 1));
                indices.Add(start + (reverse ? 1 : 2));
                return;
            }
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                indices.Add(start + count);
                indices.Add(start + (reverse ? next : i));
                indices.Add(start + (reverse ? i : next));
            }
        }

        private Mesh NewMesh(string name, List<Vector3> positions)
        {
            var mesh = Own(new Mesh { name = name, indexFormat = positions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 });
            mesh.SetVertices(positions);
            return mesh;
        }

        private Texture2D Upload(GoldSrcTexture pixels, string name, TextureWrapMode wrap)
        {
            var texture = Own(new Texture2D(pixels.Width, pixels.Height, TextureFormat.RGBA32, pixels.Mips.Length, false)
            {
                name = name,
                filterMode = pixels.Mips.Length > 1 ? FilterMode.Trilinear : FilterMode.Bilinear,
                wrapMode = wrap,
                anisoLevel = 4
            });
            for (int i = 0; i < pixels.Mips.Length; i++) texture.SetPixelData(pixels.Mips[i], i);
            texture.Apply(false, true);
            return texture;
        }

        private GoldSrcSky LoadSkybox(string name, string[] directories, byte[] colourCurve, Shader shader)
        {
            if (string.IsNullOrEmpty(name)) name = "desert";
            var sides = new[] { ("bk", Vector3.forward, 0), ("ft", Vector3.back, 0), ("rt", Vector3.right, 0),
                ("lf", Vector3.left, 0), ("up", Vector3.up, 1), ("dn", Vector3.down, -1) };
            var images = ReadFaces(name);
            if (images == null && name != "desert")
            {
                name = "desert";
                images = ReadFaces(name);
            }
            if (images == null) name = "fallback";

            GoldSrcTexture[] ReadFaces(string skyName)
            {
                if (skyName.IndexOfAny(new[] { '/', '\\', ':' }) >= 0) return null;
                try
                {
                    var loaded = new GoldSrcTexture[sides.Length];
                    for (int i = 0; i < sides.Length; i++)
                    {
                        var (suffix, _, turn) = sides[i];
                        var path = directories.Select(dir => Path.Combine(dir, "gfx", "env", skyName + suffix + ".tga"))
                            .FirstOrDefault(File.Exists);
                        if (path == null)
                        {
                            Log.Warn($"[GoldSrc] Sky '{skyName}' is missing face '{suffix}'.");
                            return null;
                        }
                        loaded[i] = GoldSrcTexture.ReadTga(path, colourCurve, turn);
                    }
                    return loaded;
                }
                catch (Exception error) when (error is IOException or InvalidDataException)
                {
                    Log.Warn($"[GoldSrc] Could not load sky '{skyName}': {error.Message}");
                    return null;
                }
            }

            try
            {
                var sky = new GameObject("BSP sky");
                sky.transform.SetParent(Root.transform, false);
                var component = sky.AddComponent<GoldSrcSky>();
                component.TextureName = name;
                if (skyBrushes.Count != 0 && SkyBrushShader && SkyBrushShader.isSupported)
                {
                    var material = Own(new Material(SkyBrushShader) { name = name + " BSP sky brushes" });
                    string[] faces = { "_North", "_South", "_East", "_West", "_Up", "_Down" };
                    for (int i = 0; i < faces.Length; i++)
                        material.SetTexture(faces[i], images == null ? Texture2D.grayTexture :
                            Upload(images[i], name + sides[i].Item1, TextureWrapMode.Clamp));
                    foreach (var brush in skyBrushes) brush.sharedMaterial = material;
                    component.UsesBrushes = true;
                    return component;
                }
                foreach (var brush in skyBrushes) brush.enabled = false;
                var vertices = new List<Vector3>(24);
                var uv = new List<Vector2>(24);
                var materials = new Material[6];
                for (int i = 0; i < sides.Length; i++)
                {
                    var (suffix, direction, _) = sides[i];
                    Vector3 up = direction == Vector3.up ? Vector3.back : direction == Vector3.down ? Vector3.forward : Vector3.up;
                    Vector3 right = Vector3.Cross(up, direction);
                    vertices.Add(direction - right - up);
                    vertices.Add(direction + right - up);
                    vertices.Add(direction + right + up);
                    vertices.Add(direction - right + up);
                    uv.Add(Vector2.zero);
                    uv.Add(Vector2.right);
                    uv.Add(Vector2.one);
                    uv.Add(Vector2.up);
                    var material = materials[i] = Own(new Material(shader) { name = name + suffix });
                    ConfigureBrushMaterial(material, 255, false);
                    material.SetTexture(BaseMap, images == null ? Texture2D.grayTexture :
                        Upload(images[i], name + suffix, TextureWrapMode.Clamp));
                    material.SetTexture(LightMap, Texture2D.whiteTexture);
                    material.SetFloat("_ZWrite", 0);
                    material.renderQueue = (int)RenderQueue.Background;
                    material.SetShaderPassEnabled("DepthOnly", false);
                    material.SetShaderPassEnabled("DepthNormals", false);
                    material.SetShaderPassEnabled("DepthNormalsOnly", false);
                    material.SetShaderPassEnabled("MotionVectors", false);
                }
                var mesh = NewMesh(name, vertices);
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = sides.Length;
                for (int i = 0; i < sides.Length; i++)
                {
                    int first = i * 4;
                    mesh.SetTriangles(new[] { first, first + 2, first + 1, first, first + 3, first + 2 }, i, false);
                }
                mesh.RecalculateBounds();
                sky.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = sky.AddComponent<MeshRenderer>();
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.sharedMaterials = materials;
                return component;
            }
            catch (InvalidDataException error)
            {
                Log.Warn($"[GoldSrc] Could not load skybox '{name}': {error.Message}");
                return null;
            }
        }

        private T Own<T>(T asset) where T : Object
        {
            assets.Add(asset);
            return asset;
        }

        public void Dispose()
        {
            Release(Root);
            foreach (var asset in assets) Release(asset);
            assets.Clear();
        }

        private static void Release(Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Object.Destroy(value);
            else Object.DestroyImmediate(value);
        }
    }
}
