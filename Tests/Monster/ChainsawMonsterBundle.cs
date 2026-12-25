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

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GPhys.Types.Monster;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class ChainsawMonsterBundle
{
    public const string GorillaMesh = "Assets/GorillaTag/Ripped/Mesh/gorilla_3.asset";
    public const string Models = "Assets/BundledAssets/BeTheMonster/Models";

    public static readonly string[] GorillaBones =
    {
        "body", "head", "shoulder.L", "upper_arm.L", "forearm.L", "hand.L", "palm.01.L", "f_index.01.L", "f_index.02.L", "f_index.03.L",
        "thumb.01.L", "thumb.02.L", "thumb.03.L", "palm.02.L", "f_middle.01.L", "f_middle.02.L", "f_middle.03.L", "shoulder.R", "upper_arm.R",
        "forearm.R", "hand.R", "palm.01.R", "f_index.01.R", "f_index.02.R", "f_index.03.R", "thumb.01.R", "thumb.02.R", "thumb.03.R",
        "palm.02.R", "f_middle.01.R", "f_middle.02.R", "f_middle.03.R"
    };

    public static string BakeAsset(string path, Mesh gorilla, string models = Models)
    {
        if (!gorilla) throw new InvalidOperationException("The gorilla bind pose mesh is missing.");
        var bind = gorilla.bindposes;
        if (bind.Length != GorillaBones.Length)
            throw new InvalidOperationException($"Expected {GorillaBones.Length} gorilla bind poses; found {bind.Length}.");

        var rig = new StringBuilder(File.ReadAllText(Path.Combine(models, "chainsaw_monster_rig.txt")).TrimEnd());
        var objects = new List<UnityEngine.Object>();
        using (var reader = new BinaryReader(File.OpenRead(Path.Combine(models, "chainsaw_monster.gpmm"))))
        {
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "GPMM" || reader.ReadUInt32() != 2)
                throw new InvalidDataException("Expected a version 2 GPMM mesh.");
            if (Count(reader) != GorillaBones.Length) throw new InvalidDataException("Wrong GPMM bone count.");
            foreach (string bone in GorillaBones)
                if (ReadText(reader) != bone) throw new InvalidDataException($"Unexpected GPMM bone order at {bone}.");
            rig.Append("\nbones ").AppendJoin("|", GorillaBones);

            var body = ReadMesh(reader, MonsterModel.MeshName, bind, out var bodyRoles);
            objects.Add(body);
            rig.Append("\nroles ").AppendJoin("|", bodyRoles);
            int pieces = Count(reader);
            for (int i = 0; i < pieces; i++)
            {
                string name = ReadText(reader), parent = ReadText(reader);
                var pose = new string[7];
                for (int j = 0; j < pose.Length; j++)
                    pose[j] = reader.ReadSingle().ToString("R", CultureInfo.InvariantCulture);
                var mesh = ReadMesh(reader, MonsterModel.PieceMeshName(name), null, out var roles);
                objects.Add(mesh);
                rig.Append("\npiece ").Append(name).Append('|').Append(parent).Append('|')
                    .AppendJoin("|", pose).Append('|').AppendJoin("|", roles);
            }
            int clips = Count(reader);
            for (int i = 0; i < clips; i++) objects.Add(ReadClip(reader));
            if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("Trailing GPMM data.");
        }

        objects.Add(new TextAsset(rig.ToString()) { name = MonsterModel.RigName });
        objects.Add(ReadTexture(models, "chainsaw_monster_parts.png", MonsterModel.AlbedoName, TextureWrapMode.Clamp));
        objects.Add(ReadTexture(models, "chainsaw_monster_chain.png", MonsterModel.ChainTextureName, TextureWrapMode.Repeat));

        string folder = (Path.GetDirectoryName(path) ?? "Assets").Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder))
        {
            Directory.CreateDirectory(folder);
            AssetDatabase.ImportAsset(folder);
        }
        AssetDatabase.DeleteAsset(path);
        var head = new TextAsset("GPhys baked chainsaw monster, saw and actions.")
            { name = Path.GetFileNameWithoutExtension(path) };
        AssetDatabase.CreateAsset(head, path);
        foreach (var o in objects) AssetDatabase.AddObjectToAsset(o, path);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(path);
        return $"{objects.Count} baked assets, {new FileInfo(path).Length / 1048576f:F2} MB";
    }

    private static Mesh ReadMesh(BinaryReader reader, string name, Matrix4x4[] bind, out string[] roles)
    {
        int count = Count(reader);
        var vertices = new Vector3[count];
        var normals = new Vector3[count];
        var uv = new Vector2[count];
        var weights = bind != null ? new BoneWeight[count] : null;
        for (int i = 0; i < count; i++)
        {
            vertices[i] = ReadVector(reader);
            normals[i] = ReadVector(reader);
            uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            if (weights != null)
                weights[i] = new BoneWeight
                {
                    boneIndex0 = reader.ReadByte(), boneIndex1 = reader.ReadByte(),
                    boneIndex2 = reader.ReadByte(), boneIndex3 = reader.ReadByte(),
                    weight0 = reader.ReadSingle(), weight1 = reader.ReadSingle(),
                    weight2 = reader.ReadSingle(), weight3 = reader.ReadSingle()
                };
        }
        var mesh = new Mesh
        {
            name = name, indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
            vertices = vertices, normals = normals, uv = uv
        };
        if (weights != null)
        {
            mesh.bindposes = bind;
            mesh.boneWeights = weights;
        }
        roles = new string[Count(reader)];
        mesh.subMeshCount = roles.Length;
        for (int i = 0; i < roles.Length; i++)
        {
            roles[i] = ReadText(reader);
            var triangles = new int[Count(reader)];
            for (int j = 0; j < triangles.Length; j++) triangles[j] = Count(reader);
            mesh.SetTriangles(triangles, i, false);
        }
        mesh.RecalculateBounds();
        return mesh;
    }

    private static AnimationClip ReadClip(BinaryReader reader)
    {
        var clip = new AnimationClip { name = ReadText(reader), legacy = true, wrapMode = WrapMode.ClampForever };
        float duration = reader.ReadSingle();
        int tracks = Count(reader);
        string[] properties =
        {
            "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z",
            "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w"
        };
        for (int i = 0; i < tracks; i++)
        {
            string path = ReadText(reader);
            int frames = Count(reader);
            var keys = new Keyframe[properties.Length][];
            for (int j = 0; j < keys.Length; j++) keys[j] = new Keyframe[frames];
            for (int j = 0; j < frames; j++)
            {
                float time = reader.ReadSingle();
                for (int k = 0; k < keys.Length; k++)
                    keys[k][j] = new Keyframe(time, reader.ReadSingle());
            }
            for (int j = 0; j < keys.Length; j++)
            {
                var curve = new AnimationCurve(keys[j]);
                for (int k = 0; k < keys[j].Length; k++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, k, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, k, AnimationUtility.TangentMode.Linear);
                }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), properties[j]), curve);
            }
        }
        clip.EnsureQuaternionContinuity();
        if (Mathf.Abs(clip.length - duration) > .001f) throw new InvalidDataException($"Wrong duration for {clip.name}.");
        return clip;
    }

    private static Texture2D ReadTexture(string folder, string file, string name, TextureWrapMode wrap)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point, wrapMode = wrap };
        if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(Path.Combine(folder, file))))
            throw new InvalidDataException($"Could not decode {file}.");
        return texture;
    }

    private static int Count(BinaryReader reader) => checked((int)reader.ReadUInt32());
    private static string ReadText(BinaryReader reader) => Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadUInt16()));
    private static Vector3 ReadVector(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

    // Vorbis, decompressed on load (they are short and played often), in the given bundle (none: "").
    public static int ImportSounds(string folder, string bundle)
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetImporter.GetAtPath(path) is not AudioImporter importer) continue;
            var settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = .8f;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = settings;
            importer.loadInBackground = false;
            importer.SetAssetBundleNameAndVariant(bundle, "");
            importer.SaveAndReimport();
            count++;
        }
        return count;
    }
}
#endif
