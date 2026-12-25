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
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GPhys.Types.Objects
{
    // a second, zoomed in camera. in vr its picture is on the gun's own glass while your eye's behind it, on pc it fills the screen.
    internal sealed class WeaponScope
    {
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color Dark = new(.012f, .03f, .045f);

        private readonly HLVRWeaponBase gun;
        private readonly float fov, ahead;
        private readonly Transform eye;
        private readonly Renderer lens, reticle;
        private readonly bool hideLens;
        private readonly Material material;
        private readonly List<Object> made = new();
        private Camera camera;
        private RenderTexture picture;
        private WeaponScopeView desktopView;

        internal bool Showing => camera && camera.enabled;
        internal Transform Eye => eye;

        // looking around slows down with the pc one.
        internal static float LookScale => HLVRWeaponBase.Current is { Scope: { desktopView: { enabled: true } } scope } ? scope.fov / 60f * 1.6f : 1f;

        // ahead is how far in front of the muzzle the camera sits, for guns with bits sticking out past it.
        internal WeaponScope(HLVRWeaponBase gun, float fov, Transform eye, Renderer lens, Renderer reticle, float ahead = 0f)
        {
            this.gun = gun;
            this.fov = fov;
            this.eye = eye;
            this.lens = lens;
            this.reticle = reticle;
            this.ahead = ahead;
            if (reticle) reticle.enabled = false;
            if (lens) material = lens.material;
        }

        private WeaponScope(HLVRWeaponBase gun, float fov, Renderer lens, Renderer reticle, float ahead, IEnumerable<Object> made)
            : this(gun, fov, lens.transform, lens, reticle, ahead)
        {
            hideLens = true;
            lens.enabled = false;
            this.made.AddRange(made);
        }

        // valve's guns have the glass as one of the body's materials. copy just that bit, flat mapped so a picture fits on it.
        internal static WeaponScope OnGlass(HLVRWeaponBase gun, string glass, float fov, float ahead = 0f)
        {
            foreach (var body in gun.GetComponentsInChildren<Renderer>(true))
            {
                int part = System.Array.FindIndex(body.sharedMaterials, m => m && m.name.StartsWith(glass));
                if (part < 0) continue;
                Mesh source = null;
                bool baked = body is SkinnedMeshRenderer;
                if (body is SkinnedMeshRenderer skinned) skinned.BakeMesh(source = new Mesh(), true);
                else if (body.TryGetComponent<MeshFilter>(out var filter)) source = filter.sharedMesh;
                if (!source || part >= source.subMeshCount) continue;
                var all = source.vertices;
                var used = source.GetTriangles(part);
                if (baked) Object.Destroy(source);
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (used.Length == 0 || !shader) continue;

                var axes = Quaternion.LookRotation(gun.AimForward, gun.AimUp);
                var toAxes = Quaternion.Inverse(axes);
                var index = new Dictionary<int, int>();
                var points = new List<Vector3>();
                var triangles = new int[used.Length];
                for (int i = 0; i < used.Length; i++)
                {
                    if (!index.TryGetValue(used[i], out int at))
                    {
                        index[used[i]] = at = points.Count;
                        points.Add(toAxes * body.transform.TransformPoint(all[used[i]]));
                    }
                    triangles[i] = at;
                }
                var bounds = new Bounds(points[0], Vector3.zero);
                foreach (var p in points) bounds.Encapsulate(p);
                float size = Mathf.Max(bounds.size.x, bounds.size.y), back = bounds.min.z;
                var middle = new Vector3(bounds.center.x, bounds.center.y, back);

                Renderer Piece(string name, IEnumerable<Vector3> at, int[] tris, Color color, out Object[] assets)
                {
                    var holder = new GameObject(name);
                    holder.layer = body.gameObject.layer;
                    holder.transform.SetPositionAndRotation(axes * middle, axes);
                    // the hud sits on the gun's body, so it kicks along with it.
                    holder.transform.SetParent(HLVRWeaponBase.FindPart(gun.transform, "hud") ?? body.transform, true);
                    var scale = holder.transform.lossyScale;
                    var local = at.Select(p => new Vector3(p.x / scale.x, p.y / scale.y, p.z / scale.z)).ToArray();
                    var mesh = new Mesh { name = name, vertices = local, triangles = tris, uv = at.Select(p => new Vector2(p.x / size + .5f, p.y / size + .5f)).ToArray() };
                    mesh.RecalculateBounds();
                    var paint = new Material(shader) { name = name };
                    paint.SetFloat("_Cull", 0f);
                    paint.SetColor(BaseColor, color);
                    holder.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var view = holder.AddComponent<MeshRenderer>();
                    view.sharedMaterial = paint;
                    view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    assets = new Object[] { mesh, paint };
                    return view;
                }

                // flat, a hair behind the back of the glass, so nothing on it can poke through.
                var lens = Piece("ScopeLens", points.Select(p => new Vector3(p.x - middle.x, p.y - middle.y, -.001f)), triangles, Color.white, out var lensAssets);
                var bars = new List<Vector3>();
                var corners = new List<int>();
                void Bar(float x, float y, float w, float h)
                {
                    int n = bars.Count;
                    foreach (var (cx, cy) in new[] { (-1, -1), (-1, 1), (1, 1), (1, -1) }) bars.Add(new Vector3((x + w * cx) * size, (y + h * cy) * size, -.002f));
                    corners.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                }
                float wide = bounds.size.x / size / 2f, tall = bounds.size.y / size / 2f;
                foreach (int side in new[] { -1, 1 })
                {
                    Bar(side * wide * .47f, 0f, wide * .4f, .004f);
                    Bar(0f, side * tall * .47f, .004f, tall * .4f);
                }
                var cross = Piece("ScopeReticle", bars, corners.ToArray(), Color.black, out var crossAssets);
                return new WeaponScope(gun, fov, lens, cross, ahead, lensAssets.Concat(crossAssets));
            }
            Log.Warn($"{gun.GetType().Name} has no {glass} to look through.");
            return null;
        }

        internal void Update(bool mine, bool zoom)
        {
            var view = mine && Camera.main ? Camera.main.transform : null;
            bool desktop = view && HEVSuit.IsDesktop && zoom;
            bool through = desktop;
            if (view && !HEVSuit.IsDesktop && eye)
            {
                float size = Mathf.Max(.01f, gun.transform.lossyScale.y);
                Vector3 to = view.position - eye.position, forward = gun.AimForward;
                float behind = -Vector3.Dot(to, forward);
                through = behind > 0f && behind < .45f * size && (to + forward * behind).magnitude < .05f * size + behind * .35f;
            }
            if (through && !camera) MakeCamera();
            if (camera)
            {
                camera.enabled = through;
                if (desktop) camera.transform.SetPositionAndRotation(view.position, view.rotation);
                else if (through && gun.shootPoint)
                    camera.transform.SetPositionAndRotation(gun.shootPoint.position + gun.AimForward * ahead, Quaternion.LookRotation(gun.AimForward, gun.AimUp));
            }
            bool lit = through && !desktop;
            if (reticle) reticle.enabled = lit;
            if (lens && hideLens) lens.enabled = lit;
            if (material)
            {
                material.SetTexture(BaseMap, lit ? picture : null);
                material.SetColor(BaseColor, lit ? Color.white : Dark);
            }
            if (desktop && !desktopView) desktopView = gun.gameObject.AddComponent<WeaponScopeView>();
            if (desktopView)
            {
                desktopView.picture = picture;
                desktopView.enabled = desktop;
            }
        }

        private void MakeCamera()
        {
            picture = new RenderTexture(768, 768, 24, RenderTextureFormat.ARGB32) { name = "WeaponScope", useMipMap = false };
            var holder = new GameObject("WeaponScope");
            camera = holder.AddComponent<Camera>();
            if (Camera.main)
            {
                camera.clearFlags = Camera.main.clearFlags;
                camera.backgroundColor = Camera.main.backgroundColor;
                camera.cullingMask = Camera.main.cullingMask;
                camera.farClipPlane = Camera.main.farClipPlane;
            }
            // your own arms and gun are in the way of the desktop one otherwise.
            camera.nearClipPlane = HEVSuit.IsDesktop ? 1f : .05f;
            camera.targetTexture = picture;
            camera.fieldOfView = fov;
            camera.depth = -60;
            camera.allowMSAA = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            var urp = holder.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = false;
            urp.renderShadows = false;
            urp.allowXRRendering = false;
        }

        internal void Off()
        {
            if (camera) camera.enabled = false;
            if (desktopView) desktopView.enabled = false;
        }

        internal void Remove()
        {
            if (camera) Object.Destroy(camera.gameObject);
            if (picture)
            {
                picture.Release();
                Object.Destroy(picture);
            }
            if (material) Object.Destroy(material);
            foreach (var asset in made) if (asset) Object.Destroy(asset);
        }
    }

    // right click on pc. the scope's picture in a round hole, with the rest of the screen black.
    internal sealed class WeaponScopeView : MonoBehaviour
    {
        internal RenderTexture picture;
        private static Texture2D hole;

        private void Awake() => useGUILayout = false;

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !picture) return;
            float size = Mathf.Min(Screen.width, Screen.height);
            var view = new Rect((Screen.width - size) / 2f, (Screen.height - size) / 2f, size, size);
            int depth = GUI.depth;
            var colour = GUI.color;
            GUI.depth = 10;
            GUI.color = Color.white;
            GUI.DrawTexture(view, picture, ScaleMode.StretchToFill, false);
            GUI.DrawTexture(view, hole ? hole : hole = MakeHole());
            GUI.color = Color.black;
            var white = Texture2D.whiteTexture;
            GUI.DrawTexture(new Rect(0, 0, view.x + 1, Screen.height), white);
            GUI.DrawTexture(new Rect(view.xMax - 1, 0, Screen.width - view.xMax + 1, Screen.height), white);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, view.y + 1), white);
            GUI.DrawTexture(new Rect(0, view.yMax - 1, Screen.width, Screen.height - view.yMax + 1), white);
            float x = view.center.x, y = view.center.y, half = size / 2f, thin = Mathf.Max(1f, size / 900f), thick = thin * 5f;
            GUI.DrawTexture(new Rect(view.x, y - thin / 2, size, thin), white);
            GUI.DrawTexture(new Rect(x - thin / 2, view.y, thin, size), white);
            GUI.DrawTexture(new Rect(view.x, y - thick / 2, half * .6f, thick), white);
            GUI.DrawTexture(new Rect(x + half * .4f, y - thick / 2, half * .6f, thick), white);
            GUI.DrawTexture(new Rect(x - thick / 2, y + half * .4f, thick, half * .6f), white);
            GUI.color = colour;
            GUI.depth = depth;
        }

        private static Texture2D MakeHole()
        {
            const int size = 512;
            var made = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "ScopeHole" };
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % size - 255.5f) / 256f, y = (i / size - 255.5f) / 256f;
                float edge = Mathf.InverseLerp(.80f, .97f, Mathf.Sqrt(x * x + y * y));
                pixels[i] = new Color32(0, 0, 0, (byte)(255 * edge * edge));
            }
            made.SetPixels32(pixels);
            made.Apply(false, true);
            return made;
        }
    }
}
