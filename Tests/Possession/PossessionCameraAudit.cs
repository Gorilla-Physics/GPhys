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
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using GPhys.Abstracts;
using GPhys.Types;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public sealed partial class PossessionVideo
{
#if UNITY_EDITOR
    private const int AuditSize = 320;
    private const string AuditFolder = "CameraAudit";

    public static void BeginCameraAudit()
    {
        SessionState.SetBool(Key + ".CameraAudit", true);
        Begin();
    }

    private IEnumerator RecordCameraAudit()
    {
        Time.captureFramerate = 30;
        ConfigureStage();
        HEVSuit.IsDesktop = false;
        Directory.CreateDirectory(AuditFolder);
        var bundle = AssetBundle.LoadFromFile(File.ReadAllText("bundle-path.txt").Trim());
        Require(bundle, "The gphys bundle could not be loaded.");
        var assets = bundle.GetAllAssetNames();
        var rows = File.ReadAllLines("possession-roster.tsv");
        var target = new RenderTexture(AuditSize, AuditSize, 24);
        var tile = new Texture2D(AuditSize, AuditSize, TextureFormat.RGB24, false);
        var floor = GameObject.Find("Capture floor").transform;
        for (int i = -5; i <= 5; i++) GameObject.Find("Capture marker " + i).SetActive(false);
        var reference = GameObject.CreatePrimitive(PrimitiveType.Cube);
        reference.GetComponent<Collider>().enabled = false;
        reference.GetComponent<Renderer>().material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.cyan };
        reference.SetActive(false);
        var occluded = new System.Collections.Generic.List<string>();
        string metadata = Path.Combine(AuditFolder, "positions.tsv");
        string joints = Path.Combine(AuditFolder, "joints.tsv");
        File.WriteAllText(metadata, "id\tlabel\tactor\tprefab\tcenter x\tcenter y\tcenter z\tscale\teye x\teye y\teye z\troot x\troot y\troot z\tscale x\tscale y\tscale z\n");
        File.WriteAllText(joints, "id\tjoint\tx\ty\tz\n");

        for (int i = 0; i < rows.Length; i++)
        {
            var columns = rows[i].Split('\t');
            var candidates = columns[2].Split('|').Select(Path.GetFileNameWithoutExtension).ToArray();
            var paths = assets.Where(asset => candidates.Contains(Path.GetFileNameWithoutExtension(asset), StringComparer.OrdinalIgnoreCase))
                .OrderByDescending(asset => asset.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase));
            var prefab = paths.Select(bundle.LoadAsset<GameObject>).FirstOrDefault(asset => asset);
            Require(prefab, "Missing camera audit prefab " + columns[0]);
            var model = Instantiate(prefab, Vector3.zero, Quaternion.identity);
            if (columns[1] == "GunShip")
            {
                foreach (var system in model.GetComponentsInChildren<ParticleSystem>())
                    system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (columns[1] == "Nextbot")
            {
                var billboard = model.GetComponentInChildren<MeshRenderer>();
                var skinPath = assets.First(asset => asset.EndsWith("/illuminatitexture.jpg", StringComparison.OrdinalIgnoreCase));
                billboard.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                billboard.material.mainTexture = bundle.LoadAsset<Texture2D>(skinPath);
                billboard.material.SetFloat("_Cull", 0f);
            }
            foreach (var child in model.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 29;
            foreach (var rigidbody in model.GetComponentsInChildren<Rigidbody>()) rigidbody.isKinematic = true;
            var actor = model.AddComponent<GNPC>();
            actor.PossessedMoveExternally = true;
            Require(NpcPossession.TryBegin(actor), "Could not possess " + columns[0]);
            yield return null;
            yield return null;
            Physics.SyncTransforms();
            var eye = view.transform.position;
            var bodyBounds = AuditBounds(model);
            var center = bodyBounds.center;
            float scale = Mathf.Max(.02f, Mathf.Max(bodyBounds.size.x, Mathf.Max(bodyBounds.size.y, bodyBounds.size.z)) * .59f);
            var root = model.transform;
            File.AppendAllText(metadata, $"{i:D2}\t{columns[0]}\t{columns[1]}\t{prefab.name}\t{Coords(center)}\t" +
                $"{scale.ToString("R", CultureInfo.InvariantCulture)}\t{Coords(eye)}\t{Coords(root.position)}\t{Coords(root.lossyScale)}\n");
            File.AppendAllLines(joints, model.GetComponentsInChildren<Transform>(true)
                .Where(bone => new[] { "head", "eye", "mouth", "jaw", "nose", "cockpit", "gun", "cam", "spine", "seat", "front" }
                    .Any(part => bone.name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0))
                .Select(bone => $"{i:D2}\t{bone.name}\t{Coords(bone.position)}"));

            observer.CopyFrom(view);
            observer.targetTexture = target;
            observer.cullingMask = 1 << 29;
            observer.orthographic = true;
            observer.orthographicSize = scale;
            observer.nearClipPlane = .005f;
            observer.farClipPlane = scale * 10f + 5f;
            foreach (var shot in new[] { ("front", Vector3.forward), ("side", Vector3.right) })
            {
                observer.transform.position = center + shot.Item2 * (scale * 3f + .2f);
                observer.transform.LookAt(center);
                WriteAuditTile(tile, target, $"{i:D2}-{shot.Item1}.jpg", eye);
            }

            observer.orthographic = false;
            observer.cullingMask = ~0;
            observer.farClipPlane = Mathf.Max(100f, scale * 8f);
            observer.nearClipPlane = view.nearClipPlane;
            observer.transform.SetPositionAndRotation(eye, root.rotation);
            floor.position = new Vector3(0f, Mathf.Min(-.3f, bodyBounds.min.y - .5f), 4f);
            float referenceDistance = Mathf.Max(6f, scale * 2.5f);
            reference.transform.position = eye + root.forward * referenceDistance;
            reference.transform.localScale = Vector3.one * (referenceDistance * .035f);
            reference.SetActive(true);
            WriteAuditTile(tile, target, $"{i:D2}-pov.jpg", null);
            var centerPixel = tile.GetPixel(AuditSize / 2, AuditSize / 2);
            if (centerPixel.g < centerPixel.r + .25f || centerPixel.b < centerPixel.r + .25f)
                occluded.Add($"{i:D2} {columns[0]}");
            reference.SetActive(false);

            actor.Kill();
            Destroy(model);
            yield return null;
            if (i % 12 == 11) yield return Resources.UnloadUnusedAssets();
        }
        File.WriteAllText(Path.Combine(AuditFolder, "result.txt"), $"PASS {rows.Length} NPC entries captured from the front, side, and possession view.");
        File.WriteAllLines(Path.Combine(AuditFolder, "occluded.txt"), occluded);
    }

    private void WriteAuditTile(Texture2D tile, RenderTexture target, string name, Vector3? marker)
    {
        observer.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        tile.ReadPixels(new Rect(0f, 0f, AuditSize, AuditSize), 0, 0, false);
        RenderTexture.active = previous;
        if (marker.HasValue)
        {
            var p = observer.WorldToViewportPoint(marker.Value);
            int x = Mathf.Clamp((int)(p.x * AuditSize), 6, AuditSize - 7);
            int y = Mathf.Clamp((int)(p.y * AuditSize), 6, AuditSize - 7);
            Mark(x, y, 6, Color.black);
            Mark(x, y, 5, Color.magenta);
        }
        File.WriteAllBytes(Path.Combine(AuditFolder, name), tile.EncodeToJPG(93));

        void Mark(int x, int y, int size, Color color)
        {
            for (int j = -size; j <= size; j++)
            {
                tile.SetPixel(x + j, y, color);
                tile.SetPixel(x, y + j, color);
            }
        }
    }

    private static Bounds AuditBounds(GameObject model)
    {
        if (model.name.StartsWith("RetroBarnacle_P", StringComparison.Ordinal) && model.TryGetComponent<BoxCollider>(out var mouth))
            return new Bounds(mouth.bounds.center + Vector3.down * .13f, mouth.bounds.size * 1.45f);
        var renderers = model.GetComponentsInChildren<Renderer>().Where(renderer => renderer.enabled && VertexCount(renderer) > 0).ToArray();
        var body = renderers.OrderByDescending(VertexCount).FirstOrDefault();
        if (!body) return new Bounds(model.transform.position, Vector3.one);
        var total = body.bounds;
        float radius = Mathf.Max(.05f, total.extents.magnitude);
        foreach (var renderer in renderers)
            if ((renderer.bounds.center - total.center).sqrMagnitude <= radius * radius && renderer.bounds.extents.magnitude < radius * 1.4f)
                total.Encapsulate(renderer.bounds);
        return total;

        static int VertexCount(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh) return skin.sharedMesh.vertexCount;
            return renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh
                ? filter.sharedMesh.vertexCount : 0;
        }
    }

    private static string Coords(Vector3 p) => FormattableString.Invariant($"{p.x:R}\t{p.y:R}\t{p.z:R}");
#endif
}
