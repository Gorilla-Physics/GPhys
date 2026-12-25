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
using System.IO;
using System.Text;
using GPhys.Types.Choreo;
using UnityEngine;

namespace GPhys.Types.Studio
{
    public static class StudioAssets
    {
        public static Func<string, byte[]> Bytes = _ => null;
        public static Func<string, Texture2D> Texture = _ => null;
        public static Func<string, Material> Material = _ => null;
        public static Func<string, Shader> Shader = name => UnityEngine.Shader.Find(name);

        // a source map swaps in the moves its own game shipped with.
        internal static StudioModelAnims MapAnims;

        static readonly Dictionary<string, StudioAnimLibrary> libraries = new Dictionary<string, StudioAnimLibrary>();
        static readonly Dictionary<string, StudioFace> faces = new Dictionary<string, StudioFace>();

        public static void Install(AssetBundle bundle)
        {
            libraries.Clear();
            faces.Clear();
            if (!bundle) return;
            Bytes = name => bundle.LoadAsset<TextAsset>(name)?.bytes;
            Texture = name => bundle.LoadAsset<Texture2D>(name);
            Material = name => bundle.LoadAsset<Material>(name);
        }

        public static StudioAnimLibrary Library(string name)
        {
            if (libraries.TryGetValue(name, out var lib)) return lib;
            var data = Bytes(name);
            lib = data != null ? new StudioAnimLibrary(data) : null;
            if (lib != null) libraries[name] = lib;
            return lib;
        }

        public static StudioFace Face(string name)
        {
            if (faces.TryGetValue(name, out var face)) return face;
            var data = Bytes(name);
            face = data != null ? new StudioFace(data) : null;
            if (face != null) faces[name] = face;
            return face;
        }
    }

    public sealed class StudioFace
    {
        public sealed class Bone
        {
            public string name;
            public int parent;
            public Vector3 pos;
            public Quaternion rot;
            public Matrix4x4 bindPose;
            public int procControl = -1;
            public QuatTrigger[] triggers;
        }

        public struct QuatTrigger
        {
            public float invTolerance;
            public Quaternion trigger, quat;
            public Vector3 pos;
        }

        public sealed class Eye
        {
            public string iris;
            public int bone;
            public Vector3 origin, up, forward;
            public float zOffset, radius, irisWidth;
            public int upperLid, lowerLid;
            public int[] upperFlex, lowerFlex;
            public float[] upperTarget, lowerTarget;
        }

        public sealed class MeshData
        {
            public string material, texture;
            public Eye eye;
            public Mesh mesh;
        }

        public struct Hitbox
        {
            public int bone, group;
            public Vector3 min, max;
        }

        public string Key;
        public bool Female;
        public Bone[] Bones;
        public StudioAnimLibrary.Attachment[] Attachments;
        public Hitbox[] Hitboxes;
        public FlexProfile Flex;
        public MeshData[] Meshes;

        static string Str(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
        static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static Quaternion Q(BinaryReader r) => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        public StudioFace(byte[] data)
        {
            using var r = new BinaryReader(new MemoryStream(data));
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "GSMD" || r.ReadInt32() != 1)
                throw new InvalidDataException("not a GPhys studio face");
            Key = Str(r);
            Female = r.ReadInt32() != 0;
            Bones = new Bone[r.ReadInt32()];
            for (int i = 0; i < Bones.Length; i++)
            {
                var b = Bones[i] = new Bone { name = Str(r), parent = r.ReadInt32(), pos = V3(r), rot = Q(r) };
                var m = Matrix4x4.identity;
                for (int c = 0; c < 4; c++) m.SetColumn(c, new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), c == 3 ? 1 : 0));
                b.bindPose = m;
                int proc = r.ReadInt32();
                if (proc == 2)
                {
                    b.procControl = r.ReadInt32();
                    b.triggers = new QuatTrigger[r.ReadInt32()];
                    for (int t = 0; t < b.triggers.Length; t++)
                        b.triggers[t] = new QuatTrigger { invTolerance = r.ReadSingle(), trigger = Q(r), pos = V3(r), quat = Q(r) };
                }
            }
            Attachments = new StudioAnimLibrary.Attachment[r.ReadInt32()];
            for (int i = 0; i < Attachments.Length; i++)
            {
                var a = Attachments[i] = new StudioAnimLibrary.Attachment { name = Str(r), bone = r.ReadInt32() };
                var pos = V3(r);
                var m = Matrix4x4.identity;
                for (int c = 0; c < 3; c++) m.SetColumn(c, new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), 0));
                m.SetColumn(3, new Vector4(pos.x, pos.y, pos.z, 1));
                a.local = m;
            }
            Hitboxes = new Hitbox[r.ReadInt32()];
            for (int i = 0; i < Hitboxes.Length; i++)
                Hitboxes[i] = new Hitbox { bone = r.ReadInt32(), group = r.ReadInt32(), min = V3(r), max = V3(r) };
            var rules = new List<FlexRule>();
            var ops = new List<FlexOp>();
            int nrules = r.ReadInt32();
            for (int i = 0; i < nrules; i++)
            {
                int desc = r.ReadInt32(), count = r.ReadInt32();
                rules.Add(new FlexRule(desc, ops.Count, count));
                for (int k = 0; k < count; k++) ops.Add(new FlexOp(r.ReadByte(), r.ReadInt16(), r.ReadSingle()));
            }
            Meshes = new MeshData[r.ReadInt32()];
            var lids = new List<FlexProfile.Lid>();
            for (int i = 0; i < Meshes.Length; i++)
            {
                var md = Meshes[i] = new MeshData { material = Str(r), texture = Str(r) };
                if (r.ReadInt32() != 0)
                {
                    var e = md.eye = new Eye { iris = Str(r), bone = r.ReadInt32(), origin = V3(r), up = V3(r), forward = V3(r),
                        zOffset = r.ReadSingle(), radius = r.ReadSingle(), irisWidth = r.ReadSingle() };
                    e.upperLid = r.ReadInt32(); e.upperFlex = new[] { r.ReadInt32(), r.ReadInt32(), r.ReadInt32() };
                    e.upperTarget = new[] { r.ReadSingle(), r.ReadSingle(), r.ReadSingle() };
                    e.lowerLid = r.ReadInt32(); e.lowerFlex = new[] { r.ReadInt32(), r.ReadInt32(), r.ReadInt32() };
                    e.lowerTarget = new[] { r.ReadSingle(), r.ReadSingle(), r.ReadSingle() };
                    lids.Add(new FlexProfile.Lid(e.upperLid, e.upperFlex, e.upperTarget, e.radius));
                    lids.Add(new FlexProfile.Lid(e.lowerLid, e.lowerFlex, e.lowerTarget, e.radius));
                }
                md.mesh = ReadMesh(r, Key.Replace('/', '_') + "_" + md.material);
            }
            Flex = new FlexProfile(rules.ToArray(), ops.ToArray(), lids.ToArray());
        }

        Mesh ReadMesh(BinaryReader r, string name)
        {
            int nv = r.ReadInt32();
            var verts = new Vector3[nv];
            var normals = new Vector3[nv];
            var uvs = new Vector2[nv];
            var weights = new BoneWeight[nv];
            for (int v = 0; v < nv; v++)
            {
                verts[v] = V3(r);
                normals[v] = new Vector3(r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f).normalized;
                uvs[v] = new Vector2(r.ReadSingle(), r.ReadSingle());
                int b0 = r.ReadByte(), b1 = r.ReadByte(), b2 = r.ReadByte();
                float w0 = r.ReadByte() / 255f, w1 = r.ReadByte() / 255f, w2 = r.ReadByte() / 255f;
                weights[v] = new BoneWeight { boneIndex0 = b0, weight0 = w0, boneIndex1 = b1, weight1 = w1, boneIndex2 = b2, weight2 = w2 };
            }
            var idx = new int[r.ReadInt32()];
            for (int k = 0; k < idx.Length; k++) idx[k] = r.ReadInt32();
            var mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.boneWeights = weights;
            mesh.triangles = idx;
            var bind = new Matrix4x4[Bones.Length];
            for (int b = 0; b < bind.Length; b++) bind[b] = Bones[b].bindPose;
            mesh.bindposes = bind;
            int shapes = r.ReadInt32();
            if (shapes > 0)
            {
                var dv = new Vector3[nv];
                var dn = new Vector3[nv];
                for (int s = 0; s < shapes; s++)
                {
                    string key = Str(r);
                    int rows = r.ReadInt32();
                    Array.Clear(dv, 0, nv);
                    Array.Clear(dn, 0, nv);
                    for (int k = 0; k < rows; k++)
                    {
                        int v = r.ReadUInt16();
                        dv[v] += new Vector3(H(r), H(r), H(r));
                        dn[v] += new Vector3(H(r), H(r), H(r));
                    }
                    mesh.AddBlendShapeFrame(key, 100, dv, dn, null);
                }
            }
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return mesh;
        }

        static float H(BinaryReader r) => Mathf.HalfToFloat(r.ReadUInt16());

        public const string BodyMaterialName = "ministrider_shader";
        public const string BodyShaderName = "Shader Graphs/ministrider_shader";

        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        public static Material CreateNpcBodyMaterial(string name, Texture2D texture)
        {
            var template = StudioAssets.Material(BodyMaterialName);
            Shader shader = template ? template.shader : null;
            if (!shader || shader.name != BodyShaderName) shader = StudioAssets.Shader(BodyShaderName);
            if (!shader)
            {
                Log.Warn("NPC body shader " + BodyShaderName + " is missing. Using URP Lit.");
                shader = StudioAssets.Shader("Universal Render Pipeline/Lit");
            }
            var mat = new Material(shader) { name = name };
            if (texture)
            {
                if (mat.HasProperty("_Base_Texture")) mat.SetTexture("_Base_Texture", texture);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
            }
            mat.SetFloat("_Smoothness", 0f);
            mat.SetFloat("_WarpStrength", 0f);
            mat.SetFloat("_Phong_Enable", 0f);
            mat.SetFloat("_Metallic", 0f);
            return mat;
        }

        Material MaterialFor(MeshData md, bool bloody)
        {
            string key = md.texture + (md.eye != null ? "|" + md.eye.iris + "|" + md.eye.zOffset + "|" + md.eye.radius + "|" + md.eye.irisWidth : "");
            if (materials.TryGetValue(key, out var mat) && mat) return mat;
            if (md.eye != null)
            {
                var template = StudioAssets.Material("dark_eyeball_l");
                mat = template ? new Material(template) : new Material(StudioAssets.Shader("Universal Render Pipeline/Lit"));
                var sclera = StudioAssets.Texture(md.texture);
                var iris = StudioAssets.Texture(md.eye.iris);
                if (sclera) mat.SetTexture("_BaseMap", sclera);
                if (iris) mat.SetTexture("_Iris", iris);
                mat.SetFloat("_Radius", md.eye.radius);
                mat.SetFloat("_IrisWidth", md.eye.irisWidth);
                mat.SetFloat("_ZOffset", md.eye.zOffset);
                mat.SetVector("_Origin", md.eye.origin);
                mat.SetVector("_Forward", md.eye.forward);
                mat.SetVector("_Up", md.eye.up);
            }
            else
            {
                var lens = md.texture == "story_kleiner_glasslens" ? StudioAssets.Material("kleiner_lenses") : null;
                mat = lens ? new Material(lens) : CreateNpcBodyMaterial(key, StudioAssets.Texture(md.texture));
            }
            mat.name = key;
            materials[key] = mat;
            return mat;
        }

        public StudioRig Build(Transform parent)
        {
            var root = new GameObject(Key.Replace('/', '_'));
            root.transform.SetParent(parent, false);
            var bones = new Transform[Bones.Length];
            for (int i = 0; i < Bones.Length; i++)
            {
                var b = Bones[i];
                var t = new GameObject(b.name).transform;
                t.SetParent(b.parent >= 0 ? bones[b.parent] : root.transform, false);
                t.localPosition = b.pos;
                t.localRotation = b.rot;
                bones[i] = t;
            }
            var renderers = new SkinnedMeshRenderer[Meshes.Length];
            for (int i = 0; i < Meshes.Length; i++)
            {
                var md = Meshes[i];
                var go = new GameObject(md.material);
                go.transform.SetParent(root.transform, false);
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = md.mesh;
                smr.bones = bones;
                smr.rootBone = root.transform;
                smr.sharedMaterial = MaterialFor(md, Key.Contains("bloody"));
                smr.localBounds = new Bounds(new Vector3(0, .95f, 0), new Vector3(2.4f, 2.4f, 2.4f));
                smr.updateWhenOffscreen = false;
                smr.quality = SkinQuality.Bone4;
                renderers[i] = smr;
            }
            var rig = root.AddComponent<StudioRig>();
            rig.Init(this, bones, renderers);
            return rig;
        }
    }

    public sealed class FlexProfile
    {
        public readonly struct Lid
        {
            public readonly int target;
            public readonly int[] flex;
            public readonly float[] angles;
            public readonly float radius;

            public Lid(int target, int[] flex, float[] heights, float radiusMetres)
            {
                this.target = target;
                this.flex = flex;
                radius = radiusMetres / StudioAnimLibrary.HU;
                angles = new float[3];
                if (radius > 0)
                    for (int i = 0; i < angles.Length; i++)
                        angles[i] = Mathf.Asin(Mathf.Clamp(heights[i] / radius, -1f, 1f));
            }
        }

        public readonly FlexRule[] Rules;
        public readonly FlexOp[] Ops;
        public readonly Lid[] Lids;

        public FlexProfile(FlexRule[] rules, FlexOp[] ops, Lid[] lids) { Rules = rules; Ops = ops; Lids = lids; }

        public void Run(ReadOnlySpan<float> src, Span<float> dest)
        {
            dest.Clear();
            foreach (var r in Rules)
                dest[r.Desc] = FlexRules.Evaluate(src, dest, Ops.AsSpan(r.Start, r.Count));
        }

        public void ApplyLids(float[] d)
        {
            foreach (var lid in Lids)
            {
                if (lid.target < 0 || lid.flex[0] < 0 || lid.flex[1] < 0 || lid.flex[2] < 0) continue;
                d[lid.target] = lid.radius * Mathf.Sin(d[lid.flex[0]] * lid.angles[0] +
                    d[lid.flex[1]] * lid.angles[1] + d[lid.flex[2]] * lid.angles[2]);
            }
        }
    }

    public sealed class StudioRig : MonoBehaviour
    {
        public StudioFace Face { get; private set; }
        public Transform[] Bones { get; private set; }
        public SkinnedMeshRenderer[] Renderers { get; private set; }
        public Transform Head { get; private set; }
        readonly Dictionary<string, Transform> byName = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);

        public void Init(StudioFace face, Transform[] bones, SkinnedMeshRenderer[] renderers)
        {
            Face = face;
            Bones = bones;
            Renderers = renderers;
            foreach (var b in bones) byName[b.name] = b;
            Head = Bone("ValveBiped.Bip01_Head1");
        }

        public Transform Bone(string name) => name != null && byName.TryGetValue(name, out var t) ? t : null;

        public int BoneIndex(string name)
        {
            for (int i = 0; i < Bones.Length; i++)
                if (string.Equals(Bones[i].name, name, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        public bool Attachment(string name, out Vector3 position, out Quaternion rotation)
        {
            foreach (var a in Face.Attachments)
            {
                if (!string.Equals(a.name, name, StringComparison.OrdinalIgnoreCase)) continue;
                var m = Bones[a.bone].localToWorldMatrix * a.local;
                position = m.GetColumn(3);
                rotation = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
                return true;
            }
            position = transform.position;
            rotation = transform.rotation;
            return false;
        }

        public void SolveProceduralBones()
        {
            for (int i = 0; i < Face.Bones.Length; i++)
            {
                var b = Face.Bones[i];
                if (b.triggers == null || b.triggers.Length == 0) continue;
                if (Face.Bones[b.procControl].parent < 0) continue;
                var src = Bones[b.procControl].localRotation;
                float scale = 0;
                Span<float> weight = stackalloc float[32];
                int n = Mathf.Min(32, b.triggers.Length);
                for (int t = 0; t < n; t++)
                {
                    float dot = Mathf.Clamp(Mathf.Abs(StudioMath.Dot(b.triggers[t].trigger, src)), -1, 1);
                    weight[t] = Mathf.Max(0, 1 - 2 * Mathf.Acos(dot) * b.triggers[t].invTolerance);
                    scale += weight[t];
                }
                if (scale <= .001f)
                {
                    Bones[i].localPosition = b.triggers[0].pos;
                    Bones[i].localRotation = b.triggers[0].quat;
                    continue;
                }
                scale = 1 / scale;
                var q = new Quaternion(0, 0, 0, 0);
                var p = Vector3.zero;
                for (int t = 0; t < n; t++)
                {
                    if (weight[t] == 0) continue;
                    float s = weight[t] * scale;
                    var tq = b.triggers[t].quat;
                    q = StudioMath.Align(tq, q);
                    q = new Quaternion(q.x + s * tq.x, q.y + s * tq.y, q.z + s * tq.z, q.w + s * tq.w);
                    p += s * b.triggers[t].pos;
                }
                Bones[i].localPosition = p;
                Bones[i].localRotation = StudioMath.Normalize(q);
            }
        }
    }
}
