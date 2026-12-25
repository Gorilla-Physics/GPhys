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
using System.Linq;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceGeometry : IDisposable
    {
        internal GameObject Root { get; } = new("Source map");
        internal GameObject SkyRoot { get; }
        internal Dictionary<SourceBsp.Entity, GameObject> Props { get; } = new();
        internal Dictionary<int, GameObject> Brushes { get; } = new();
        internal bool Episodic { get; }
        internal Material Skybox { get; }
        internal float SkyDistance { get; private set; }
        internal int DisplacementCount { get; private set; }
        internal int StitchedTerrainVertices { get; private set; }
        internal int LightmapCount => lightmaps.Pages.Count;
        internal int TextureCount => content.DecodedTextures;
        internal int PropCount => props.Loaded;
        internal int MissingMaterials => content.MissingMaterials;
        internal SourceAmbientLighting Ambient { get; }
        internal SourceSurfaceProperties Surfaces { get; }
        internal SourceWaterPhysics WaterPhysics { get; }

        private readonly List<Object> assets = new();
        private const float UnbakedAmbient = .18f;
        private readonly Dictionary<(string Name, int Page, bool Bump, string Probe, bool Unbaked, bool Sky), Material> materials = new();
        private Texture2D ambientLightmap;
        private readonly SourceBsp bsp;
        private readonly SourceContent content;
        private readonly SourcePropModels props;
        private readonly Shader shader;
        private readonly Shader surfaceShader;
        private readonly SourceFog fog;
        internal int WaterSurfaceCount { get; private set; }
        internal int BumpChartCount => lightmaps.BumpChartCount;
        internal bool HasMapCubemaps => content.HasMapCubemaps;
        internal int CubemapCount => content.DecodedCubemaps;
        internal readonly List<(MeshCollider Hull, Vector4 Color, Vector2 Range)> WaterHulls = new();
        private readonly Dictionary<GameObject, List<(Vector3 Center, SourceContent.SurfaceMaterial Material)>> waterFaces = new();
        private readonly Dictionary<string, AudioClip> sounds = new(StringComparer.OrdinalIgnoreCase);
        private readonly LightAtlas lightmaps;

        internal SourceGeometry(SourceBsp bsp, string[] mounts, Shader shader, Shader surfaceShader, Shader skyShader = null)
        {
            this.bsp = bsp;
            Episodic = mounts.Length > 0 && (mounts[0].Contains("episodic", StringComparison.OrdinalIgnoreCase) ||
                mounts[0].Contains("ep2", StringComparison.OrdinalIgnoreCase));
            this.shader = shader ? shader : throw new InvalidOperationException("The map shader is unavailable.");
            this.surfaceShader = surfaceShader && surfaceShader.isSupported ? surfaceShader : null;
            fog = new SourceFog(bsp.Entities);
            lightmaps = new LightAtlas(bsp, Own);
            try
            {
                Ambient = Root.AddComponent<SourceAmbientLighting>();
                Ambient.Initialize(bsp, style => lightmaps.IsOn(style), () => lightmaps.Revision);
                content = new SourceContent(bsp.Pak, mounts, Own);
                proxies = Root.AddComponent<SourceMaterialProxies>();
                proxies.Initialize(content, Own);
                Surfaces = new SourceSurfaceProperties(content);
                WaterPhysics = new SourceWaterPhysics(Surfaces);
                props = new SourcePropModels(content, this);
                Vector3 skyOrigin = bsp.SkyCamera?.Position ?? Vector3.zero;
                float scale = Mathf.Clamp(bsp.SkyCamera?.Keys.Number("scale", 16f) ?? 1f, 1f, 256f);
                if (bsp.SkyFaces.Count != 0)
                {
                    SkyRoot = new GameObject("3D skybox");
                    SkyRoot.transform.SetParent(Root.transform, false);
                    SkyRoot.transform.localScale = Vector3.one * scale;
                    SkyRoot.transform.localPosition = -skyOrigin * scale;
                }

                ReadOverlays(bsp.Overlays, 45, 64);
                ReadOverlays(bsp.WaterOverlays, 50, 256);
                var world = bsp.Models[0];
                var playable = new GameObject("World geometry");
                playable.transform.SetParent(Root.transform, false);
                BuildModel(playable, world, false, false);
                BuildSolid(playable, bsp.WorldBrushes(), true);
                BuildWaterHulls(playable, world);
                if (SkyRoot) BuildModel(SkyRoot, world, true, false);
                var built = new HashSet<int>();
                foreach (var entity in bsp.Entities)
                {
                    string name = entity.Keys.Get("model");
                    if (!name.StartsWith("*") || !int.TryParse(name.Substring(1), out int modelIndex) ||
                        modelIndex <= 0 || modelIndex >= bsp.Models.Length || IsToolEntity(entity.Kind) || !built.Add(modelIndex))
                        continue;
                    var model = bsp.Models[modelIndex];
                    var origin = entity.Keys.TryGetOrigin(out _) ? entity.Origin : model.Origin;
                    bool volume = entity.Kind.StartsWith("trigger_", StringComparison.Ordinal);
                    bool sky = !volume && SkyRoot && bsp.AreaAt(origin) == bsp.AreaAt(bsp.SkyCamera.Origin);
                    var brush = new GameObject(entity.Kind);
                    brush.transform.SetParent(sky ? SkyRoot.transform : Root.transform, false);
                    entity.Keys.TryGetBrushRotation(out var rotation);
                    brush.transform.SetLocalPositionAndRotation(SourceBsp.World(origin), rotation);
                    Brushes.Add(modelIndex, brush);
                    if (volume)
                    {
                        BuildTrigger(brush, model);
                        continue;
                    }
                    bool hidden = entity.Keys.Number("rendermode") == 10;
                    bool door = entity.Kind is "func_door" or "func_door_rotating";
                    bool compound = SourceEntityIO.IsMover(entity.Kind) || entity.Kind is "func_physbox" or "func_physbox_multiplayer";
                    bool vehicleClip = entity.Kind == "func_vehicleclip";
                    bool physicsClip = entity.Kind == "func_clip_vphysics" || vehicleClip;
                    BuildModel(brush, model, sky, hidden || physicsClip, modelIndex);
                    ConfigureRenderMode(brush, entity);
                    if (sky) continue;
                    if (physicsClip)
                    {
                        BuildBrushCollision(brush, bsp.ModelBrushes(model));
                        if (vehicleClip) SourceCollision.SetVehicleClip(brush);
                        else SourceCollision.Set(brush, SourceMask.Physics);
                        continue;
                    }
                    if (entity.Kind == "func_illusionary" || IsNonSolidBrush(entity.Kind))
                    {
                        foreach (var collider in brush.GetComponentsInChildren<Collider>()) collider.enabled = false;
                        continue;
                    }
                    BuildWaterHulls(brush, model);
                    var solid = bsp.ModelBrushes(model).Where(index => (bsp.Brushes[index].Contents & SourceBsp.Water) == 0 &&
                        SourceCollision.Contents(bsp.Brushes[index].Contents) != SourceMask.None);
                    if (compound)
                    {
                        foreach (int index in solid)
                            if (BuildBrushCollision(brush, new[] { index }) is { } shape)
                            {
                                shape.convex = true;
                                if (door && entity.HasFlag(8)) shape.isTrigger = true;
                            }
                    }
                    else BuildSolid(brush, solid, false);
                    if (door && entity.HasFlag(4)) SourceCollision.Set(brush, SourceMask.All & ~SourceMask.Player);
                    if (SourceEntityIO.IsMover(entity.Kind))
                        brush.AddComponent<Rigidbody>().isKinematic = true;
                }
                receivers.Clear();
                BuildWorldClips();
                BuildDetails(skyArea: SkyRoot ? bsp.AreaAt(bsp.SkyCamera.Origin) : -1);
                int skyArea = SkyRoot ? bsp.AreaAt(bsp.SkyCamera.Origin) : -1;
                foreach (var prop in bsp.Props)
                {
                    bool sky = SkyRoot && (prop.InSky || skyArea > 0 && bsp.AreaAt(prop.Origin) == skyArea);
                    var obj = props.Spawn(prop.Model, prop.Skin, sky ? SkyRoot.transform : Root.transform, prop.Origin, prop.Angles, !sky && prop.Solid != 0, prop.Solid, baked: prop);
                    if (obj && prop.NoShadow) SourceCollision.DisableShadows(obj);
                }
                foreach (var entity in bsp.Entities)
                {
                    string pickupModel = SourceEntityIO.PickupModel(entity.Kind);
                    if (pickupModel == null && !entity.Kind.StartsWith("prop_", StringComparison.Ordinal) &&
                        entity.Kind is not ("generic_actor" or "cycler" or "cycler_actor" or "npc_furniture" or "monster_furniture" or
                            "monster_generic" or "npc_puppet" or "npc_advisor" or "phys_magnet" or "physics_cannister")) continue;
                    bool sky = skyArea > 0 && bsp.AreaAt(entity.Origin) == skyArea;
                    entity.Keys.TryGetVector("angles", out var angles);
                    string model = entity.Keys.Get("model");
                    var prop = props.Spawn(model.Length == 0 ? pickupModel ?? "" : model, (int)entity.Keys.Number("skin"),
                        sky ? SkyRoot.transform : Root.transform, entity.Origin, angles, pickupModel == null && !sky && entity.Kind != "prop_ragdoll" &&
                        entity.Keys.Number("solid", 6) != 0 && !model.Equals("models/blackout.mdl", StringComparison.OrdinalIgnoreCase),
                        (int)entity.Keys.Number("solid", 6), entity.Kind.StartsWith("prop_physics", StringComparison.Ordinal) ||
                        entity.Kind is "prop_door_rotating" or "prop_vehicle_jeep" or "prop_vehicle_airboat" or "prop_vehicle_apc" or "phys_magnet" or "physics_cannister", entity.Kind == "prop_ragdoll");
                    if (prop)
                    {
                        if (entity.Keys.TryGetBrushRotation(out var rotation)) prop.transform.localRotation = rotation;
                        prop.transform.localScale = Vector3.one * Mathf.Clamp(entity.Keys.Number("modelscale", 1f), .01f, 100f);
                        if (sky && prop.TryGetComponent<Renderer>(out var renderer)) IncludeInSky(renderer);
                        SourceCollision.ConfigureProp(prop, entity);
                        Props.Add(entity, prop);
                        ConfigureRenderMode(prop, entity);
                    }
                }
                Skybox = BuildSkybox(bsp.Entities.FirstOrDefault(entity => entity.Kind == "worldspawn")?.Keys.Get("skyname"), skyShader);
                lightmaps.Upload();
                waterFaces.Clear();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private void BuildTrigger(GameObject root, SourceBsp.Model model)
        {
            GoldSrcEntityIO.AssignPlayerTriggerLayer(root);
            root.AddComponent<Rigidbody>().isKinematic = true;
            foreach (int index in bsp.ModelBrushes(model))
            {
                var collider = BuildBrushCollision(root, new[] { index });
                if (!collider) continue;
                collider.convex = true;
                collider.isTrigger = true;
            }
            if (!root.GetComponent<MeshCollider>())
            {
                var volume = root.AddComponent<BoxCollider>();
                var min = SourceBsp.World(model.Min);
                var max = SourceBsp.World(model.Max);
                volume.center = (min + max) * .5f;
                volume.size = max - min;
                volume.isTrigger = true;
            }
        }

        private const float Modulate2xMode = 1, ModulateMode = 2, CloudMode = 3, RefractMode = 4, WindowMode = 5, MonitorMode = 6, CoreMode = 7;
        internal bool NeedsSceneColor { get; private set; }
        internal readonly HashSet<Collider> SeeThrough = new();

        private void ConfigureRenderMode(GameObject obj, SourceBsp.Entity entity)
        {
            if (!surfaceShader || !obj.TryGetComponent<MeshRenderer>(out var renderer)) return;
            int mode = (int)entity.Keys.Number("rendermode");
            if (mode == 10) { renderer.enabled = false; return; }
            bool tinted = entity.Keys.TryGetVector("rendercolor", out var tint) && tint != Vector3.one * 255f;
            if (mode == 0 && !tinted) return;
            var shared = renderer.sharedMaterials;
            for (int i = 0; i < shared.Length; i++)
            {
                var material = Own(new Material(shared[i]));
                shared[i] = material;
                if (tinted) material.SetVector("_SourceTint", tint / 255f);
                if (mode == 0 || material.GetFloat("_SourceMode") is ModulateMode or Modulate2xMode) continue;
                // brushes and models don't care which mode it is, that part only means something to sprites.
                bool solid = material.GetFloat("_ZWrite") > .5f;
                float amount = Mathf.Clamp01(entity.Keys.Number("renderamt", 255f) / 255f);
                material.SetFloat("_Opacity", material.GetFloat("_Opacity") * amount);
                if (solid)
                {
                    material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    material.SetFloat("_ZWrite", amount < 1f ? 0 : 1);
                }
                else if (material.GetFloat("_SrcBlend") == (float)BlendMode.One)
                    material.SetFloat("_SourcePremultiplyOpacity", 1f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            renderer.sharedMaterials = shared;
        }

        internal void IncludeInSky(Renderer renderer)
        {
            var bounds = renderer.bounds;
            SkyDistance = Mathf.Max(SkyDistance, bounds.center.magnitude + bounds.extents.magnitude);
        }

        internal static bool IsNonSolidBrush(string kind) => kind is "func_precipitation" or "func_dustmotes" or "func_dustcloud" or
            "func_smokevolume" or "func_clip_vphysics" or "func_vehicleclip" or "func_fish_pool" or "func_buyzone" or "func_bomb_target" or
            "func_hostage_rescue" or "func_nobuild" or "func_no_defuse" or "func_respawnroom" or "func_regenerate" or "func_capturezone" or
            "func_nav_blocker" or "func_nav_avoid" or "func_nav_prefer" or "func_nav_avoidance_obstacle" or "func_combine_ball_spawner" or
            "func_friction" or "func_ladder" or "func_traincontrols" or "func_water_analog" or "func_proprrespawnzone" or
            "env_bubbles" or "game_zone_player" or "func_tfbase" or "func_achievement" or "func_flagdetectionzone" or
            "func_croc" or "func_passtime_goal" or "func_upgradestation" or "func_powerupvolume" or "func_suggested_build";

        internal static bool IsNonSolidMaterial(string material)
        {
            string name = material.Replace('\\', '/').ToLowerInvariant();
            int slash = name.LastIndexOf('/');
            string leaf = slash >= 0 ? name.Substring(slash + 1) : name;
            return name.Contains("tools/") && leaf is "toolsnpcclip" or "toolsblockbullets" or "toolsblockbullets2" or "toolsblock_los" or
                "toolsblocklight" or "toolshint" or "toolsskip" or "toolstrigger" or "toolsareaportal" or "toolsoccluder" or "toolsfog" or
                "toolsinvisibleladder" or "toolsdotted" or "toolsskyfog" or "toolsblockbright";
        }

        private static bool IsToolEntity(string kind) => kind is "npc_heli_avoidbox" or "npc_heli_nobomb" or "func_areaportal" or "func_areaportalwindow" or
            "func_occluder" or "func_viscluster" or "func_detail" or
            "func_portal_bumper" or "func_portal_detector" or "func_noportal_volume";

        internal static bool IsVisibleFace(int flags, string material)
        {
            if ((flags & (SourceBsp.Sky | SourceBsp.Invisible | SourceBsp.Trigger | SourceBsp.Hint)) != 0) return false;
            if (material.Contains('\\')) material = material.Replace('\\', '/');
            var name = material.AsSpan();
            if (name.StartsWith("materials/", StringComparison.OrdinalIgnoreCase)) name = name.Slice(10);
            if (name.StartsWith("maps/", StringComparison.OrdinalIgnoreCase))
            {
                int slash = name.Slice(5).IndexOf('/');
                if (slash >= 0) name = name.Slice(6 + slash);
            }
            // toolsblack is the one tool texture you are meant to see. the g-man stands in a room made of it.
            return !name.StartsWith("tools/", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("tools/toolsblack", StringComparison.OrdinalIgnoreCase);
        }

        private void BuildModel(GameObject target, SourceBsp.Model model, bool sky, bool hidden, int modelIndex = 0)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var blend = new List<Color32>();
            var uv = new List<Vector2>();
            var lightUv = new List<Vector2>();
            var batches = new Dictionary<(string Name, int Page, bool Bump, string Probe), List<int>>();
            // unity sorts whole renderers. one giant world mesh means every window in the map gets sorted as a single window.
            var panes = new Dictionary<(string Name, int Page, bool Bump, string Probe, int Plane, Vector3Int Cell), List<int>>();
            var overlays = new HashSet<Overlay>();
            var solid = new List<int>();
            var special = new Dictionary<SourceMask, List<int>>();

            for (int i = 0; i < model.FaceCount; i++)
            {
                int faceIndex = model.FirstFace + i;
                if (modelIndex == 0 && bsp.SkyFaces.Contains(faceIndex) != sky) continue;
                var face = SourceBsp.Index(bsp.Faces, faceIndex);
                if (face.Surface < 0) continue;
                var surface = SourceBsp.Index(bsp.Surfaces, face.Surface);
                var info = SourceBsp.Index(bsp.Materials, surface.Material);
                var points = bsp.Polygon(face);
                if (points.Length < 3) continue;
                var plane = SourceBsp.Index(bsp.Planes, face.Plane);
                Vector3 normal = SourceBsp.Direction(plane.Normal);
                bool visible = !hidden && IsVisibleFace(surface.Flags, info.Name);
                var appearance = visible ? content.Material(info.Name) : default;
                if (appearance.Water && (normal.y > 0) != (appearance.Number("$abovewater", 1) != 0))
                    normal = -normal;
                bool liquid = (surface.Flags & 8) != 0 || appearance.Water;
                // only the ground bumps get their collision from here. everything else is brushes, half of which have no faces.
                bool collidable = !sky && !liquid && face.Displacement >= 0 && !IsNonSolidMaterial(info.Name);
                var mask = SourceMask.All;
                if (collidable)
                {
                    var disp = SourceBsp.Index(bsp.Displacements, face.Displacement);
                    mask = SourceCollision.Contents(disp.Contents, disp.CollisionFlags);
                }
                collidable &= mask != SourceMask.None;
                if (!visible && !collidable) continue;
                var collision = solid;
                if (collidable && mask != SourceMask.All && !special.TryGetValue(mask, out collision))
                    special.Add(mask, collision = new List<int>());

                int first = vertices.Count;
                Vector3[] flat = points;
                int side = 0;
                int displacementVertex = 0;
                bool reverseGrid = false;
                if (face.Displacement >= 0 && points.Length == 4)
                {
                    var displacement = SourceBsp.Index(bsp.Displacements, face.Displacement);
                    displacementVertex = displacement.Vertex;
                    (flat, points, side) = Displace(points, displacement);
                    if (side > 0)
                    {
                        DisplacementCount++;
                        reverseGrid = Vector3.Dot(Vector3.Cross(SourceBsp.Direction(flat[1] - flat[0]),
                            SourceBsp.Direction(flat[side] - flat[0])), normal) < 0;
                    }
                }
                var region = visible ? lightmaps.Add(face, surface.Flags, appearance.Normal || appearance.Normal2,
                    this.surfaceShader && (appearance.Normal || appearance.Normal2)) : default;
                Vector3 axisS = SourceBsp.Direction(surface.Texture.U);
                Vector3 axisT = SourceBsp.Direction(surface.Texture.V);
                if (visible && appearance.Water) WaterSurfaceCount++;
                for (int j = 0; j < points.Length; j++)
                {
                    Vector3 vertexNormal = normal;
                    int col = side > 0 ? j % side : 0, row = side > 0 ? j / side : 0;
                    if (side > 0)
                    {
                        Vector3 dx = points[row * side + Mathf.Min(col + 1, side - 1)] - points[row * side + Mathf.Max(col - 1, 0)];
                        Vector3 dy = points[Mathf.Min(row + 1, side - 1) * side + col] - points[Mathf.Max(row - 1, 0) * side + col];
                        Vector3 slope = Vector3.Cross(SourceBsp.Direction(dx), SourceBsp.Direction(dy)).normalized;
                        if (slope.sqrMagnitude > 0f) vertexNormal = reverseGrid ? -slope : slope;
                    }
                    Vector3 tangent = Vector3.ProjectOnPlane(axisS, vertexNormal).normalized;
                    if (tangent.sqrMagnitude == 0f) tangent = Vector3.Cross(axisT.normalized, vertexNormal);
                    float hand = Vector3.Dot(Vector3.Cross(vertexNormal, tangent), axisT) < 0f ? -1f : 1f;
                    vertices.Add(SourceBsp.World(points[j]));
                    normals.Add(vertexNormal);
                    tangents.Add(new Vector4(tangent.x, tangent.y, tangent.z, hand));
                    byte alpha = side > 0 ? (byte)Mathf.Clamp(Mathf.RoundToInt(bsp.DisplacementVertices[displacementVertex + j].Alpha), 0, 255) : (byte)0;
                    blend.Add(new Color32(255, 255, 255, alpha));
                    var texture = surface.Texture.Project(flat[j]);
                    uv.Add(new Vector2(texture.x / info.Width, texture.y / info.Height));
                    Vector2 luxel = side > 0 ? new Vector2(col * (region.Width - 1f), row * (region.Height - 1f)) / (side - 1f) :
                        surface.Light.Project(flat[j]) - face.LightMin;
                    lightUv.Add(region.Uv(luxel));
                }
                receivers.TryGetValue(faceIndex, out var decals);
                List<int> indices = null;
                if (visible)
                {
                    Vector3 center = (flat[0] + flat[flat.Length / 2]) * .5f;
                    if (!sky && appearance.Water && appearance.Number("$abovewater", 1) != 0)
                    {
                        if (!waterFaces.TryGetValue(target, out var faces))
                            waterFaces.Add(target, faces = new List<(Vector3, SourceContent.SurfaceMaterial)>());
                        faces.Add((SourceBsp.World(center), appearance));
                    }
                    string probe = null;
                    if (this.surfaceShader && (appearance.Environment != null || appearance.Water))
                        probe = content.SelectCubemap(appearance.Environment, bsp.Cubemaps,
                            center + (modelIndex == 0 ? Vector3.zero : model.Origin), bsp.HasHdrLighting);
                    var key = (info.Name, region.Page, region.Bump, probe);
                    if (modelIndex == 0 && appearance.Transparent && !appearance.Water)
                    {
                        const float cell = 256f;
                        var pane = (info.Name, region.Page, region.Bump, probe, face.Plane, Vector3Int.FloorToInt(center / cell));
                        if (!panes.TryGetValue(pane, out indices)) panes.Add(pane, indices = new List<int>());
                    }
                    else if (!batches.TryGetValue(key, out indices)) batches.Add(key, indices = new List<int>());
                }
                if (side > 0)
                {
                    for (int y = 0; y < side - 1; y++)
                        for (int x = 0; x < side - 1; x++)
                        {
                            int a = first + y * side + x, b = a + 1, c = a + side, d = c + 1;
                            if (((x + y) & 1) == 0) { Triangle(a, b, d); Triangle(a, d, c); }
                            else { Triangle(a, b, c); Triangle(b, d, c); }
                        }
                }
                else
                {
                    for (int v = 1; v + 1 < points.Length; v++) Triangle(first, first + v, first + v + 1);
                }

                void Triangle(int a, int b, int c)
                {
                    Vector3 cross = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                    if (cross.sqrMagnitude < 1e-14f) return;
                    if (side > 0 ? reverseGrid : Vector3.Dot(cross, normal) < 0f) (b, c) = (c, b);
                    if (indices != null)
                    {
                        indices.Add(a); indices.Add(b); indices.Add(c);
                        if (decals != null)
                            foreach (var decal in decals)
                            {
                                overlays.Add(decal);
                                decal.Clip(a, b, c, vertices, lightUv, region.Page);
                            }
                    }
                    if (collidable) { collision.Add(a); collision.Add(b); collision.Add(c); }
                }
            }

            if (batches.Count != 0)
            {
                var mesh = Own(new Mesh { indexFormat = IndexFormat.UInt32, name = target.name + " render mesh" });
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetTangents(tangents);
                mesh.SetColors(blend);
                mesh.SetUVs(0, uv);
                mesh.SetUVs(1, lightUv);
                mesh.subMeshCount = batches.Count;
                int slot = 0;
                var shared = new Material[batches.Count];
                foreach (var (key, indices) in batches)
                {
                    shared[slot] = SurfaceMaterial(key.Name, key.Page, key.Bump, key.Probe, key.Page < 0, sky);
                    mesh.SetTriangles(indices, slot++, false);
                }
                mesh.RecalculateBounds();
                target.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = target.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = shared;
                Ambient.ExcludeBrush(renderer);
                if (sky) IncludeInSky(renderer);
            }
            foreach (var (pane, indices) in panes)
            {
                var obj = new GameObject(pane.Name);
                obj.transform.SetParent(target.transform, false);
                var slots = new Dictionary<int, int>();
                var order = new List<int>();
                var triangles = new int[indices.Count];
                for (int i = 0; i < triangles.Length; i++)
                {
                    if (!slots.TryGetValue(indices[i], out triangles[i]))
                    {
                        slots.Add(indices[i], triangles[i] = order.Count);
                        order.Add(indices[i]);
                    }
                }
                var mesh = Own(new Mesh { name = pane.Name });
                mesh.SetVertices(order.ConvertAll(index => vertices[index]));
                mesh.SetNormals(order.ConvertAll(index => normals[index]));
                mesh.SetTangents(order.ConvertAll(index => tangents[index]));
                mesh.SetColors(order.ConvertAll(index => blend[index]));
                mesh.SetUVs(0, order.ConvertAll(index => uv[index]));
                mesh.SetUVs(1, order.ConvertAll(index => lightUv[index]));
                mesh.SetTriangles(triangles, 0);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = SurfaceMaterial(pane.Name, pane.Page, pane.Bump, pane.Probe, pane.Page < 0, sky);
                Ambient.ExcludeBrush(renderer);
                if (sky) IncludeInSky(renderer);
            }
            foreach (var overlay in overlays) BuildOverlay(target, overlay, sky);
            if (solid.Count != 0)
            {
                var mesh = Own(new Mesh { indexFormat = IndexFormat.UInt32, name = target.name + " collision" });
                mesh.SetVertices(vertices);
                mesh.SetUVs(1, lightUv);
                mesh.SetTriangles(solid, 0);
                target.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            foreach (var group in special)
            {
                var part = new GameObject("collision " + group.Key) { isStatic = modelIndex == 0 };
                part.transform.SetParent(target.transform, false);
                var mesh = Own(new Mesh { indexFormat = IndexFormat.UInt32, name = part.name });
                mesh.SetVertices(group.Value.Select(index => vertices[index]).ToList());
                mesh.SetTriangles(Enumerable.Range(0, group.Value.Count).ToArray(), 0);
                part.AddComponent<MeshCollider>().sharedMesh = mesh;
                SourceCollision.Set(part, group.Key);
            }
            if (modelIndex == 0 && !sky) target.isStatic = true;
        }

        private (Vector3[] Flat, Vector3[] Raised, int Side) Displace(Vector3[] corners, SourceBsp.Displacement disp)
        {
            if (disp.Power is < 2 or > 4) return (corners, corners, 0);
            int start = 0;
            for (int i = 1; i < corners.Length; i++)
                if ((corners[i] - disp.Start).sqrMagnitude < (corners[start] - disp.Start).sqrMagnitude)
                    start = i;
            int edge = 1 << disp.Power, side = edge + 1;
            if (disp.Vertex < 0 || disp.Vertex > bsp.DisplacementVertices.Length - side * side) return (corners, corners, 0);
            var flat = new Vector3[side * side];
            var raised = new Vector3[flat.Length];
            for (int y = 0; y < side; y++)
            {
                Vector3 left = Vector3.Lerp(corners[start], corners[(start + 1) % 4], y / (float)edge);
                Vector3 right = Vector3.Lerp(corners[(start + 3) % 4], corners[(start + 2) % 4], y / (float)edge);
                for (int x = 0; x < side; x++)
                {
                    int i = y * side + x;
                    var vertex = SourceBsp.Index(bsp.DisplacementVertices, disp.Vertex + i);
                    flat[i] = Vector3.Lerp(left, right, x / (float)edge);
                    raised[i] = flat[i] + vertex.Direction * vertex.Distance;
                }
            }
            StitchedTerrainVertices += StitchDisplacementEdges(raised, side, disp.AllowedVertices);
            return (flat, raised, side);
        }

        internal static int StitchDisplacementEdges(Vector3[] positions, int side, uint[] allowed)
        {
            if (allowed == null || !IsAllowed(0) || !IsAllowed(side - 1) ||
                !IsAllowed(side * (side - 1)) || !IsAllowed(side * side - 1)) return 0;
            return Stitch(0, 1) + Stitch(0, side) + Stitch(side - 1, side) + Stitch(side * (side - 1), 1);

            bool IsAllowed(int index) => (allowed[index >> 5] & (1u << (index & 31))) != 0;

            int Stitch(int start, int step)
            {
                int anchor = 0, stitched = 0;
                for (int end = 1; end < side; end++)
                {
                    if (!IsAllowed(start + end * step)) continue;
                    for (int at = anchor + 1; at < end; at++)
                    {
                        positions[start + at * step] = Vector3.Lerp(positions[start + anchor * step],
                            positions[start + end * step], (at - anchor) / (float)(end - anchor));
                        stitched++;
                    }
                    anchor = end;
                }
                return stitched;
            }
        }

        // the compiler bins every face you can't see, so an invisible wall has no faces at all. the brushes still know about it.
        private void BuildSolid(GameObject target, IEnumerable<int> brushes, bool world)
        {
            const int glass = 2 | SourceCollision.Grate;
            foreach (var group in brushes.GroupBy(index => (Mask: SourceCollision.Contents(bsp.Brushes[index].Contents),
                Clear: (bsp.Brushes[index].Contents & glass) != 0 && (bsp.Brushes[index].Contents & 1) == 0)))
            {
                var (mask, clear) = group.Key;
                if (mask == SourceMask.None) continue;
                var part = target;
                if (mask != SourceMask.All || clear && world)
                {
                    part = new GameObject((clear ? "glass " : "") + "collision " + mask) { isStatic = world };
                    part.transform.SetParent(target.transform, false);
                }
                var collider = BuildBrushCollision(part, group, world);
                if (!collider)
                {
                    if (part != target) Object.Destroy(part);
                    continue;
                }
                if (clear) SeeThrough.Add(collider);
                SourceCollision.Set(part, mask);
            }
        }

        private void BuildWorldClips()
        {
            foreach (var group in bsp.ClipBrushes().GroupBy(i => SourceCollision.Contents(bsp.Brushes[i].Contents)))
            {
                var clips = new GameObject(group.Key + " clips") { isStatic = true };
                clips.transform.SetParent(Root.transform, false);
                if (!BuildBrushCollision(clips, group)) Object.Destroy(clips);
                else SourceCollision.Set(clips, group.Key);
            }
        }

        private void BuildWaterHulls(GameObject parent, SourceBsp.Model model)
        {
            if (!waterFaces.TryGetValue(parent, out var faces)) return;
            foreach (int index in bsp.ModelBrushes(model))
            {
                if ((bsp.Brushes[index].Contents & SourceBsp.Water) == 0) continue;
                var obj = new GameObject("Source water volume");
                obj.transform.SetParent(parent.transform, false);
                if (!BuildBrushCollision(obj, new[] { index }))
                {
                    Object.Destroy(obj);
                    continue;
                }
                GoldSrcEntityIO.AssignPlayerTriggerLayer(obj);
                var hull = obj.GetComponent<MeshCollider>();
                hull.convex = true;
                hull.isTrigger = true;
                var center = hull.sharedMesh.bounds.center;
                var source = faces.OrderBy(face => (face.Center - center).sqrMagnitude).First().Material;
                if (source.Parameter("$bottommaterial") is string bottom &&
                    content.Material(bottom) is var underwater && underwater.Water) source = underwater;
                var tint = source.Vector("$fogcolor", new Vector3(.08f, .17f, .18f));
                WaterPhysics.Add(hull);
                WaterHulls.Add((hull, new Vector4(tint.x, tint.y, tint.z, 1),
                    new Vector2(source.Number("$fogstart", 0), source.Number("$fogend", 256)) * SourceBsp.Units));
            }
        }

        private MeshCollider BuildBrushCollision(GameObject target, IEnumerable<int> brushIndices, bool openOnly = false)
        {
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            foreach (int index in brushIndices)
            {
                var brush = bsp.Brushes[index];
                var planes = new List<(Vector3 Normal, float Distance)>(brush.SideCount);
                for (int i = 0; i < brush.SideCount; i++)
                {
                    var side = SourceBsp.Index(bsp.BrushSides, brush.FirstSide + i);
                    if (!side.Bevel) planes.Add(SourceBsp.Index(bsp.Planes, side.Plane));
                }
                foreach (var face in planes)
                {
                    Vector3 center = face.Normal * face.Distance;
                    Vector3 axis = Vector3.Cross(face.Normal, Mathf.Abs(face.Normal.y) < .95f ? Vector3.up : Vector3.right).normalized * 65536f;
                    Vector3 other = Vector3.Cross(face.Normal, axis);
                    var polygon = new List<Vector3> { center - axis - other, center + axis - other, center + axis + other, center - axis + other };
                    foreach (var cut in planes)
                    {
                        if (cut == face || polygon.Count == 0) continue;
                        var result = new List<Vector3>();
                        for (int i = 0; i < polygon.Count; i++)
                        {
                            Vector3 from = polygon[i], to = polygon[(i + 1) % polygon.Count];
                            float a = Vector3.Dot(cut.Normal, from) - cut.Distance;
                            float b = Vector3.Dot(cut.Normal, to) - cut.Distance;
                            if (a <= .01f) result.Add(from);
                            if ((a <= .01f) != (b <= .01f)) result.Add(Vector3.LerpUnclamped(from, to, a / (a - b)));
                        }
                        polygon = result;
                    }
                    if (polygon.Count < 3 || openOnly && !bsp.SeesOpenSpace(polygon, face.Normal)) continue;
                    int first = vertices.Count;
                    vertices.AddRange(polygon.Select(SourceBsp.World));
                    for (int i = 1; i + 1 < polygon.Count; i++)
                    {
                        indices.Add(first);
                        indices.Add(first + i + 1);
                        indices.Add(first + i);
                    }
                }
            }
            if (indices.Count == 0) return null;
            var mesh = Own(new Mesh { indexFormat = IndexFormat.UInt32, name = target.name + " brush collision" });
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            var collider = target.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            return collider;
        }

        internal Material SurfaceMaterial(string name, int page, bool bump = false, string probe = null, bool unbaked = false, bool sky = false)
        {
            var key = (name, page, bump, probe, unbaked, sky);
            if (materials.TryGetValue(key, out var found)) return found;
            var source = content.Material(name);
            var material = Own(new Material(surfaceShader ? surfaceShader : shader) { name = name });
            material.SetTexture(GoldSrcGeometry.BaseMap, source.Texture ? source.Texture : Texture2D.grayTexture);
            Texture2D lightmap = source.Unlit ? Texture2D.whiteTexture : page >= 0 ? lightmaps.Pages[page] :
                unbaked && !source.Water ? AmbientLightmap() : Texture2D.whiteTexture;
            material.SetTexture(GoldSrcGeometry.LightMap, lightmap);
            if (surfaceShader)
            {
                ConfigureSurface(material, source, page, bump, probe);
                if (sky) material.SetFloat("_SourceSkyDepthBias", .02f);
            }
            else
            {
                material.SetFloat("_BspLightScale", 1f);
                GoldSrcGeometry.ConfigureBrushMaterial(material, 255, false, source.Transparent);
                if (!source.Transparent && !source.AlphaTest)
                {
                    material.SetFloat("_AlphaClip", 0f);
                    material.DisableKeyword("_ALPHATEST_ON");
                    material.SetOverrideTag("RenderType", "Opaque");
                    material.renderQueue = (int)RenderQueue.Geometry;
                }
            }
            materials.Add(key, material);
            return material;
        }

        internal void SetTextureFrame(GameObject target, string materialName, int frame)
        {
            if (!target.TryGetComponent<MeshRenderer>(out var renderer)) return;
            var materials = renderer.sharedMaterials;
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (!material || !material.HasProperty(GoldSrcGeometry.BaseMap) ||
                    materialName.Length != 0 && !material.name.Equals(materialName, StringComparison.OrdinalIgnoreCase) ||
                    material.GetTexture(GoldSrcGeometry.BaseMap) is not Texture2D texture) continue;
                var surface = content.Material(material.name);
                var image = content.TextureFrame(texture.name, frame, materialName.Length == 0 && surface.Number("toggleShouldWrap", 1f) != 0f);
                if (!image) continue;
                renderer.GetPropertyBlock(block, i);
                if (block.isEmpty) renderer.GetPropertyBlock(block);
                block.SetTexture(GoldSrcGeometry.BaseMap, image);
                renderer.SetPropertyBlock(block, i);
            }
        }

        private Texture2D AmbientLightmap()
        {
            if (ambientLightmap) return ambientLightmap;
            ambientLightmap = Own(new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true)
                { name = "Source ambient light", wrapMode = TextureWrapMode.Clamp });
            ambientLightmap.SetPixel(0, 0, new Color(UnbakedAmbient, UnbakedAmbient, UnbakedAmbient, 1));
            ambientLightmap.Apply(false, true);
            return ambientLightmap;
        }

        private void ConfigureSurface(Material material, SourceContent.SurfaceMaterial source, int page, bool bump, string probe)
        {
            material.SetFloat("_SourceUnlit", source.Unlit ? 1 : 0);
            material.SetFloat("_SourceNoFog", source.Enabled("$nofog") ? 1 : source.Additive ? 2 : 0);
            material.SetFloat("_SourceGammaTint", 1);
            var color = Vector3.Scale(source.Color("$color"), source.Color("$color2"));
            material.SetVector("_SourceColor", new Vector4(color.x, color.y, color.z, 1));
            bool solidAlpha = !source.Transparent || source.Enabled("$selfillum") || source.Enabled("$basealphaenvmapmask") || source.TwoTextures;
            // decalmodulate bakes its grey into the picture, plain modulate fades to grey with alpha.
            material.SetFloat("_SourceSolidAlpha", solidAlpha || source.Shader == "decalmodulate" ? 1 : 0);
            float mode = source.Shader switch
            {
                "decalmodulate" => Modulate2xMode, "modulate" => source.Enabled("$mod2x") ? Modulate2xMode : ModulateMode,
                "volumeclouds" => CloudMode, "refract" => RefractMode, "windowimposter" => WindowMode, "monitorscreen" => MonitorMode,
                "core" => CoreMode, _ => 0
            };
            material.SetFloat("_SourceMode", mode);
            if (mode == MonitorMode)
            {
                var screen = source.Color("$tint");
                material.SetVector("_SourceScreen", new Vector4(source.Number("$contrast", 0), source.Number("$saturation", 1), 0, 0));
                material.SetVector("_SourceColor", Vector4.Scale(material.GetVector("_SourceColor"), new Vector4(screen.x, screen.y, screen.z, 1)));
            }
            else if (mode == RefractMode)
            {
                NeedsSceneColor = true;
                material.SetVector("_SourceScreen", new Vector4(0, 1, source.Number("$refractamount", 2), source.Texture ? 1 : 0));
                Vector4 seen = source.Vector("$refracttint", Vector3.one);
                seen.w = source.Number("$masked", 0) != 0f ? 1f / (192f * SourceBsp.Units) : 0f;
                material.SetVector("_RefractTint", seen);
            }
            else if (mode == CoreMode)
            {
                NeedsSceneColor = true;
                material.SetVector("_SourceScreen", new Vector4(source.Number("$flowmaptexcoordoffset", 0), 0, source.Number("$refractamount", 2), 0));
                var tint = source.Color("$refracttint");
                material.SetVector("_RefractTint", tint);
                var flow = source.Vector("$flowmapscrollrate", Vector3.zero);
                material.SetVector("_WaterScroll", new Vector4(flow.x, flow.y, 0, 0));
                if (source.Texture2) material.SetTexture("_LayerMap", source.Texture2);
                if (source.BlendMask) material.SetTexture("_BlendMask", source.BlendMask);
            }
            else if (mode == CloudMode)
            {
                if (source.Texture2) material.SetTexture("_LayerMap", source.Texture2);
                if (source.BlendMask) material.SetTexture("_BlendMask", source.BlendMask);
            }
            material.SetFloat("_Cutoff", source.AlphaTest ? source.Number("$alphatestreference", .5f) : -1f);
            material.SetFloat("_Opacity", source.Number("$alpha", 1f));
            material.SetFloat("_SelfIllum", source.Enabled("$selfillum") ? 1 : 0);
            if (source.Enabled("$nocull")) material.SetFloat("_Cull", (float)CullMode.Off);
            if (source.Transparent)
            {
                var (from, onto) = source.Blend switch
                {
                    SourceContent.SurfaceBlend.Modulate2x => (BlendMode.DstColor, BlendMode.SrcColor),
                    SourceContent.SurfaceBlend.Modulate => (BlendMode.DstColor, BlendMode.Zero),
                    SourceContent.SurfaceBlend.Add => (BlendMode.One, BlendMode.One),
                    SourceContent.SurfaceBlend.BlendAdd => (BlendMode.SrcAlpha, BlendMode.One),
                    _ => (BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha)
                };
                material.SetFloat("_SrcBlend", (float)from);
                material.SetFloat("_DstBlend", (float)onto);
                material.SetFloat("_ZWrite", 0);
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent - (source.Water ? 10 : 0);
            }
            else if (source.AlphaTest)
            {
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            if (source.TwoTextures)
            {
                material.SetFloat("_SourceTwoTextures", 1f);
                if (source.Texture2) material.SetTexture("_LayerMap", source.Texture2);
            }
            else if (source.Texture2 && mode != CloudMode && mode != CoreMode)
            {
                material.EnableKeyword("_SOURCE_TERRAIN");
                material.SetTexture("_LayerMap", source.Texture2);
                var transform = source.Transform("$basetexturetransform2");
                material.SetVector("_LayerTransformU", transform.First);
                material.SetVector("_LayerTransformV", transform.Second);
                if (source.BlendMask) material.SetTexture("_BlendMask", source.BlendMask);
            }
            // every detail in these games multiplies, there's nothing else to handle.
            if (source.Detail) material.SetTexture("_DetailMap", source.Detail);
            material.SetVector("_Terrain", new Vector4(source.BlendMask && source.Texture2 ? 1 : 0, source.Detail ? source.Number("$detailblendfactor", 1) : 0,
                source.Number("$detailscale", 4), 0));
            Place("$basetexturetransform", GoldSrcGeometry.BaseMap);
            if (source.TwoTextures) Place("$texture2transform", Shader.PropertyToID("_LayerMap"));
            var speeds = Vector4.zero;
            foreach (var proxy in source.Proxies)
            {
                if (proxy.Name != "texturescroll" || proxy.Get("texturescrollvar") is not { } scrolling || !ScrollsInShader(source, scrolling)) continue;
                float radians = Setting(proxy, "texturescrollangle") * Mathf.Deg2Rad, rate = Setting(proxy, "texturescrollrate");
                bool second = scrolling.Equals("$texture2transform", StringComparison.OrdinalIgnoreCase);
                speeds[second ? 2 : 0] = Mathf.Cos(radians) * rate;
                speeds[second ? 3 : 1] = Mathf.Sin(radians) * rate;
            }
            material.SetVector("_SourceTextureScroll", speeds);
            material.SetTexture("_NormalMap", source.Normal);
            material.SetTexture("_LayerNormal", source.Normal2 ? source.Normal2 : source.Normal);
            material.SetVector("_NormalFlags", new Vector4(source.Normal ? 1 : 0, source.Normal2 || source.Normal ? 1 : 0,
                source.Enabled("$ssbump") ? 1 : 0, source.Enabled("$normalmapalphaenvmapmask") ? 1 : 0));
            if (bump && !source.Unlit)
            {
                material.EnableKeyword("_SOURCE_BUMP");
                for (int i = 0; i < 3; i++) material.SetTexture($"_BumpLight{i + 1}", lightmaps.Directional[page][i]);
            }
            var cube = content.Cubemap(probe);
            if (cube)
            {
                material.EnableKeyword("_SOURCE_REFLECTION");
                material.SetTexture("_Environment", cube);
                if (source.EnvMask) material.SetTexture("_EnvironmentMask", source.EnvMask);
                material.SetFloat("_BaseAlphaMask", source.Enabled("$basealphaenvmapmask") ? 1f : 0f);
                material.SetVector("_EnvTint", source.Vector("$envmaptint", source.Reflective ?
                    source.Vector("$reflecttint", Vector3.one) * source.Number("$maxreflectivity", .15f) : Vector3.one));
                material.SetVector("_EnvResponse", new Vector4(source.Number("$envmapcontrast", 0), source.Number("$envmapsaturation", 1),
                    source.Number("$fresnelreflection", 1)));
                material.SetFloat("_EnvMip", 0f);
            }
            if (source.Water)
            {
                material.EnableKeyword("_SOURCE_WATER");
                material.SetVector("_ReflectTint", source.Vector("$reflecttint", Vector3.one));
                material.SetVector("_RefractTint", source.Vector("$refracttint", Vector3.one));
                material.SetVector("_WaterFogColor", source.Vector("$fogcolor", new Vector3(.08f, .17f, .18f)));
                material.SetVector("_WaterParams", new Vector4(source.Number("$reflectamount", .8f), source.Number("$refractamount", .2f),
                    source.Number("$fogstart", 0f) * SourceBsp.Units, source.Number("$fogend", 256f) * SourceBsp.Units));
                var scroll1 = source.Vector("$scroll1", new Vector3(.03f, .015f));
                var scroll2 = source.Vector("$scroll2", new Vector3(-.016f, .024f));
                material.SetVector("_WaterScroll", new Vector4(scroll1.x, scroll1.y, scroll2.x, scroll2.y));
                var scale = source.Vector("$scale", Vector3.one);
                material.SetTextureScale("_NormalMap", new Vector2(scale.x, scale.y));
                material.SetVector("_WaterOptions", new Vector4(source.Enabled("$nofresnel") ? 1 : 0,
                    source.Number("$abovewater", 1), source.Number("$fogenable", 1), source.Enabled("$forcecheap") ? 1 : 0));
            }
            fog.Configure(material);
            int driven = proxies ? proxies.Register(material.name, source) : 0;
            if (driven > 0)
            {
                material.SetFloat(SourceMaterialProxies.IdProperty, driven);
                // the proxy owns this one now, whatever an entity does goes on top.
                if (source.Proxies.Any(proxy => proxy.Get("resultvar")?.Equals("$alpha", StringComparison.OrdinalIgnoreCase) == true))
                {
                    material.SetFloat("_Opacity", 1f);
                    material.SetFloat("_SourceProxyAlpha", source.Number("$alpha", 1f));
                }
                proxies.Track(material);
            }

            static float Setting(SourceMaterialProxies.Proxy proxy, string key) =>
                SourceEntityIO.TryNumber(proxy.Get(key), out float value) ? value : key == "texturescrollrate" ? 1f : 0f;

            void Place(string key, int slot)
            {
                if (source.Parameter(key) is not { } text) return;
                var (first, second) = SourceContent.SurfaceMaterial.ParseTransform(text);
                if (first.y != 0f || second.x != 0f) return;
                material.SetTextureScale(slot, new Vector2(first.x, second.y));
                material.SetTextureOffset(slot, new Vector2(first.z, second.z));
            }
        }

        private SourceMaterialProxies proxies;
        internal SourceMaterialProxies Proxies => proxies;

        // plain scrolling costs nothing on the graphics card. anything scaled goes the slow way.
        internal static bool ScrollsInShader(SourceContent.SurfaceMaterial source, string variable)
        {
            if (variable == null) return false;
            if (source.Shader == "refract") return variable.Equals("$bumptransform", StringComparison.OrdinalIgnoreCase);
            return variable.Equals("$basetexturetransform", StringComparison.OrdinalIgnoreCase) ||
                source.TwoTextures && variable.Equals("$texture2transform", StringComparison.OrdinalIgnoreCase);
        }

        internal bool SetMaterialVar(GameObject target, string material, string variable, float value) =>
            proxies && proxies.SetVar(target, material, variable, value);

        private Material BuildSkybox(string name, Shader bundledSky)
        {
            var skyShader = bundledSky && bundledSky.isSupported ? bundledSky : Shader.Find("Skybox/6 Sided");
            if (string.IsNullOrWhiteSpace(name) || !skyShader) return null;
            string[] suffixes = { "rt", "lf", "bk", "ft", "up", "dn" };
            string[] properties = { "_RightTex", "_LeftTex", "_FrontTex", "_BackTex", "_UpTex", "_DownTex" };
            var maps = new Texture2D[6];
            var u = new Vector4[6];
            var v = new Vector4[6];
            for (int i = 0; i < maps.Length; i++)
            {
                (maps[i], u[i], v[i]) = content.SkyFace("skybox/" + name + suffixes[i], bsp.HasHdrLighting);
                if (!maps[i] && name.EndsWith("_hdr", StringComparison.OrdinalIgnoreCase))
                    (maps[i], u[i], v[i]) = content.SkyFace("skybox/" + name.Substring(0, name.Length - 4) + suffixes[i], false);
            }
            if (maps.Any(texture => !texture)) return null;
            var sky = Own(new Material(skyShader) { name = name });
            for (int i = 0; i < maps.Length; i++)
            {
                sky.SetTexture(properties[i], maps[i]);
                if (skyShader != bundledSky)
                {
                    sky.SetTextureScale(properties[i], new Vector2(u[i].x, -v[i].y));
                    sky.SetTextureOffset(properties[i], new Vector2(u[i].z, v[i].z + v[i].y));
                }
            }
            if (skyShader == bundledSky)
            {
                for (int i = 0; i < maps.Length; i++)
                {
                    sky.SetVector(properties[i] + "U", u[i]);
                    sky.SetVector(properties[i] + "V", v[i]);
                }
            }
            return sky;
        }

        internal AudioClip LoadSound(string name)
        {
            name = name.TrimStart(SourceContent.SoundChars);
            if (name.Length == 0) return null;
            if (sounds.TryGetValue(name, out var clip)) return clip;
            try
            {
                foreach (string listed in content.SoundFiles(name))
                {
                    // one clip per file, no matter which script asked. otherwise nobody notices it's the same song.
                    string file = listed.Replace('\\', '/').ToLowerInvariant();
                    if (sounds.TryGetValue(file, out clip) && clip) break;
                    var data = content.Read(file.StartsWith("sound/", StringComparison.OrdinalIgnoreCase) ? file : "sound/" + file);
                    if (data != null) clip = file.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ? ReadSong(file, data) : ReadWave(file, data);
                    sounds[file] = clip;
                    if (clip) break;
                }
            }
            catch (System.IO.IOException swallowed) { Log.Chatty($"SourceGeometry.LoadSound shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            sounds[name] = clip;
            return clip;
        }

        internal SourceContent.SoundScript SoundScript(string name) => content.Script(name);

        // wavs only loop when they have a cue in them, mp3s never do. the map doesn't get a say.
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<AudioClip, object> looped = new();
        internal static bool Loops(AudioClip clip) => clip && looped.TryGetValue(clip, out _);

        // unity only takes mp3s from a file, and these live inside a vpk. so it gets a file for as long as it needs one.
        private AudioClip ReadSong(string name, byte[] data)
        {
            string path = System.IO.Path.Combine(Application.temporaryCachePath, "gphys-song-" + Guid.NewGuid().ToString("N") + ".mp3");
            try
            {
                System.IO.File.WriteAllBytes(path, data);
                using var request = UnityEngine.Networking.UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.MPEG);
                // stays an mp3 in memory. four minutes of floats per song is a bit much.
                ((UnityEngine.Networking.DownloadHandlerAudioClip)request.downloadHandler).compressed = true;
                request.SendWebRequest();
                var patience = System.Diagnostics.Stopwatch.StartNew();
                while (!request.isDone && patience.ElapsedMilliseconds < 5000) System.Threading.Thread.Sleep(1);
                if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    Log.Warn($"[Source] {name} wouldn't load: {(request.isDone ? request.error : "it took forever")}");
                    return null;
                }
                var clip = UnityEngine.Networking.DownloadHandlerAudioClip.GetContent(request);
                if (!clip) return null;
                clip.name = name;
                return Own(clip);
            }
            finally
            {
                try { System.IO.File.Delete(path); }
                catch (System.IO.IOException swallowed) { Log.Chatty($"[Source] {path} is still busy: {swallowed.Message}"); }
            }
        }

        internal SourceScene LoadScene(string name) => content.Scene(name);

        private AudioClip ReadWave(string name, byte[] data)
        {
            if (data.Length < 44 || BitConverter.ToUInt32(data, 0) != 0x46464952 || BitConverter.ToUInt32(data, 8) != 0x45564157)
                return null;
            int channels = 0, rate = 0, bits = 0, sampleStart = 0, sampleBytes = 0;
            bool loops = false;
            for (int chunk = 12; chunk <= data.Length - 8;)
            {
                uint type = BitConverter.ToUInt32(data, chunk);
                int length = BitConverter.ToInt32(data, chunk + 4);
                chunk += 8;
                if (length < 0 || length > data.Length - chunk) return null;
                if (type == 0x20746d66 && length >= 16)
                {
                    if (BitConverter.ToUInt16(data, chunk) != 1) return null;
                    channels = BitConverter.ToUInt16(data, chunk + 2);
                    rate = BitConverter.ToInt32(data, chunk + 4);
                    bits = BitConverter.ToUInt16(data, chunk + 14);
                }
                else if (type == 0x61746164) { sampleStart = chunk; sampleBytes = length; }
                // 'cue ' with a point in it, or 'smpl' with a loop in it.
                else if (type == 0x20657563 && length >= 28 && BitConverter.ToInt32(data, chunk) > 0 ||
                    type == 0x6c706d73 && length >= 60 && BitConverter.ToInt32(data, chunk + 28) > 0) loops = true;
                chunk += length + (length & 1);
            }
            if (channels is < 1 or > 2 || rate is < 4000 or > 192000 || bits is not (8 or 16) ||
                sampleBytes == 0 || sampleBytes > 16 * 1024 * 1024) return null;
            int count = sampleBytes / (bits / 8);
            count -= count % channels;
            var pcm = new float[count];
            for (int i = 0; i < count; i++) pcm[i] = bits == 8 ? (data[sampleStart + i] - 128) / 128f :
                BitConverter.ToInt16(data, sampleStart + i * 2) / 32768f;
            var clip = Own(AudioClip.Create(name, count / channels, channels, rate, false));
            clip.SetData(pcm, 0);
            if (loops) looped.Add(clip, clip);
            return clip;
        }

        internal T Own<T>(T asset) where T : Object
        {
            assets.Add(asset);
            // copies of a moving material keep moving.
            if (asset is Material material && proxies) proxies.Track(material);
            return asset;
        }

        public void Dispose()
        {
            content?.Dispose();
            Object.Destroy(Root);
            foreach (var asset in assets) Object.Destroy(asset);
            assets.Clear();
        }

        internal void SetBakedLight(SourceBsp.Entity light, string input) =>
            lightmaps.SetStyle((int)light.Keys.Number("style"), input);

        internal void SetPropSkin(SourceBsp.Entity entity, int skin)
        {
            if (!Props.TryGetValue(entity, out var obj) || !obj) return;
            props.SetSkin(obj, entity.Keys.Get("model"), skin);
            ConfigureRenderMode(obj, entity);
        }

        internal SourceRig Rig(GameObject obj, string model, int skin) => props?.Rig(obj, model, skin);
        internal Rigidbody[] Ragdoll(GameObject obj, string model, int skin, string pose) => props?.Ragdoll(obj, model, skin, pose);
        internal void AddCollision(GameObject obj, string model)
        {
            if (props != null && obj.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                props.AddCollision(obj, SourceContent.Normalize(model), filter.sharedMesh, SourcePropModels.SolidPhysics, true);
        }
        internal void FollowBones(GameObject obj, SourceRig rig) => props?.FollowBones(obj, rig);
        internal GameObject SpawnModel(string model, int skin, Vector3 position, Quaternion rotation, bool solid = false)
        {
            var obj = props?.Spawn(model, skin, Root.transform, Vector3.zero, Vector3.zero, solid, boxFallback: true);
            if (obj) obj.transform.SetPositionAndRotation(position, rotation);
            return obj;
        }

        internal void SetModelSkin(GameObject obj, string model, int skin) => props?.SetSkin(obj, model, skin);

        internal void SetPropModel(SourceBsp.Entity entity, string model)
        {
            if (!Props.TryGetValue(entity, out var obj) || !obj) return;
            string normalized = SourceContent.Normalize(model);
            entity.Keys["model"] = normalized;
            props.SetModel(obj, normalized, (int)entity.Keys.Number("skin"));
            ConfigureRenderMode(obj, entity);
        }

        internal bool SetFog(SourceBsp.Entity entity, string input, string parameter)
        {
            if (!fog.Input(entity, input, parameter)) return false;
            if (surfaceShader)
                foreach (var material in materials.Values) fog.Configure(material);
            if (detailMaterial) fog.Configure(detailMaterial);
            return true;
        }

        internal bool HdrLight => bsp.HasHdrLighting;
        internal int LightRevision => lightmaps.Revision;

        internal static Color DecodeLight(byte[] samples, int offset)
        {
            float scale = Mathf.Pow(2f, unchecked((sbyte)samples[offset + 3])) / 255f;
            return new Color(samples[offset] * scale, samples[offset + 1] * scale, samples[offset + 2] * scale, 1f);
        }

        internal static bool HasBakedSamples(ReadOnlySpan<byte> samples)
        {
            for (int i = 0; i < samples.Length - 3; i += 4)
                if ((samples[i] | samples[i + 1] | samples[i + 2]) != 0) return true;
            return false;
        }

        private sealed class LightAtlas
        {
            private const int Size = 1024;
            private const int Border = 1;
            private readonly SourceBsp bsp;
            private readonly Func<Texture2D, Texture2D> own;
            internal readonly List<Texture2D> Pages = new();
            internal readonly Dictionary<int, Texture2D[]> Directional = new();
            private readonly Dictionary<(int, int), Color[]> buffers = new();
            private int x, y, row;

            private readonly Dictionary<int, bool> enabled = new();
            private readonly Dictionary<int, List<Patch>> mutableStyles = new();
            private readonly HashSet<int> mutablePages = new();
            private readonly struct Patch
            {
                internal readonly Region Area;
                internal readonly SourceBsp.Face Face;
                internal readonly int Stride, Count;
                internal Patch(Region area, SourceBsp.Face face, int stride, int count)
                {
                    Area = area;
                    Face = face;
                    Stride = stride;
                    Count = count;
                }
            }

            internal int Revision { get; private set; }
            internal int BumpChartCount { get; private set; }

            internal LightAtlas(SourceBsp bsp, Func<Texture2D, Texture2D> own)
            {
                this.bsp = bsp;
                this.own = own;
                foreach (var entity in bsp.Entities)
                    if (entity.Kind is "light" or "light_spot" or "light_environment")
                    {
                        int style = (int)entity.Keys.Number("style");
                        if (style is >= 32 and < 255) enabled.TryAdd(style, !entity.Keys.HasFlag(1));
                    }
            }

            internal readonly struct Region
            {
                internal readonly int Index;
                internal readonly int X;
                internal readonly int Y;
                internal readonly int Width;
                internal readonly int Height;
                internal readonly bool Bump;

                internal Region(int index, int x, int y, int width, int height, bool bump)
                {
                    Index = index;
                    X = x;
                    Y = y;
                    Width = width;
                    Height = height;
                    Bump = bump;
                }
                internal int Page => Index - 1;
                internal Vector2 Uv(Vector2 p) => Index > 0 ?
                    new Vector2((X + Mathf.Clamp(p.x, 0, Width - 1) + .5f) / Size, (Y + Mathf.Clamp(p.y, 0, Height - 1) + .5f) / Size) :
                    Vector2.zero;
            }

            internal Region Add(SourceBsp.Face face, int flags, bool normalMap, bool renderDirectional)
            {
                int width = face.LightSize.x, height = face.LightSize.y;
                int layerSize = width * height * 4;
                if (face.LightOffset < 0 || (flags & SourceBsp.NoLight) != 0 || width is < 1 or > 256 || height is < 1 or > 256 ||
                    face.LightOffset > bsp.Lighting.Length - layerSize) return default;
                int count = face.LightStyleCount;
                if (count == 0) return default;
                int available = bsp.LightChartEnds[face.LightOffset] - face.LightOffset;
                int directionBytes = layerSize * count * 4;
                bool bakedBump = (flags & SourceBsp.BumpLight) != 0 || normalMap && available == directionBytes;
                int stride = layerSize * (bakedBump ? 4 : 1);
                int chartBytes = stride * count;
                if (available < chartBytes || !HasBakedSamples(bsp.Lighting.AsSpan(face.LightOffset, chartBytes))) return default;
                if (bakedBump) BumpChartCount++;
                bool directional = bakedBump && renderDirectional;
                if (x + width + 2 * Border > Size) { x = 0; y += row; row = 0; }
                if (Pages.Count == 0 || y + height + 2 * Border > Size)
                {
                    Pages.Add(NewPage());
                    x = y = row = 0;
                }
                var region = new Region(Pages.Count, x + Border, y + Border, width, height, directional);
                var patch = new Patch(region, face, stride, count);
                for (int i = 0; i < count; i++)
                {
                    int style = face.LightStyle(i);
                    if (!enabled.ContainsKey(style)) continue;
                    if (!mutableStyles.TryGetValue(style, out var charts)) mutableStyles.Add(style, charts = new List<Patch>());
                    charts.Add(patch);
                    mutablePages.Add(region.Page);
                }
                if (directional && !Directional.ContainsKey(region.Page))
                    Directional.Add(region.Page, new[] { NewPage(), NewPage(), NewPage() });
                WriteChart(patch);
                x += width + 2 * Border;
                row = Math.Max(row, height + 2 * Border);
                return region;
            }

            private Texture2D NewPage() => own(new Texture2D(Size, Size, TextureFormat.RGBAHalf, false, true)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear });

            private void WriteChart(Patch patch)
            {
                var area = patch.Area;
                int width = area.Width + 2 * Border, height = area.Height + 2 * Border;
                if (!buffers.TryGetValue((width, height), out var colors))
                    buffers.Add((width, height), colors = new Color[width * height]);
                Write(patch, colors, width, 0);
                Pages[area.Page].SetPixels(area.X - Border, area.Y - Border, width, height, colors);
                if (area.Bump)
                    for (int i = 0; i < 3; i++)
                    {
                        Write(patch, colors, width, i + 1);
                        Directional[area.Page][i].SetPixels(area.X - Border, area.Y - Border, width, height, colors);
                    }
            }

            private void Write(Patch patch, Color[] destination, int pitch, int basis)
            {
                int width = patch.Area.Width, height = patch.Area.Height;
                Span<int> offsets = stackalloc int[4];
                int active = 0;
                for (int i = 0; i < patch.Count; i++)
                    if (!enabled.TryGetValue(patch.Face.LightStyle(i), out bool on) || on)
                        offsets[active++] = patch.Face.LightOffset + i * patch.Stride + basis * width * height * 4;
                for (int v = -Border; v < height + Border; v++)
                    for (int u = -Border; u < width + Border; u++)
                    {
                        int index = (Math.Clamp(v, 0, height - 1) * width + Math.Clamp(u, 0, width - 1)) * 4;
                        Color color = Color.clear;
                        for (int i = 0; i < active; i++) color += DecodeLight(bsp.Lighting, offsets[i] + index);
                        // valve's hdr lightmaps top out at 16. past that it's just a hole in your eye.
                        for (int i = 0; i < 3; i++) color[i] = Mathf.Min(color[i], 16f);
                        color.a = 1f;
                        destination[(v + Border) * pitch + u + Border] = color;
                    }
            }

            internal bool IsOn(int style) => !enabled.TryGetValue(style, out bool on) || on;

            internal void SetStyle(int style, string input)
            {
                if (!enabled.TryGetValue(style, out var before)) return;
                bool on = input == "turnon" || input == "toggle" && !before;
                if (before == on) return;
                enabled[style] = on;
                if (!mutableStyles.TryGetValue(style, out var charts)) return;
                var pages = new HashSet<int>();
                foreach (var patch in charts)
                {
                    WriteChart(patch);
                    pages.Add(patch.Area.Page);
                }
                foreach (int page in pages)
                {
                    Pages[page].Apply(false, false);
                    if (Directional.TryGetValue(page, out var layers))
                        foreach (var layer in layers) layer.Apply(false, false);
                }
                Revision++;
            }

            internal void Upload()
            {
                for (int i = 0; i < Pages.Count; i++)
                {
                    Pages[i].Apply(false, !mutablePages.Contains(i));
                    if (Directional.TryGetValue(i, out var layers))
                        foreach (var layer in layers) layer.Apply(false, !mutablePages.Contains(i));
                }
                buffers.Clear();
            }
        }
    }
}
