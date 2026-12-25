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
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GPhys.Types.Filmmaker
{
    public sealed class FilmDynamicSurface : MonoBehaviour
    {
        public bool recordMesh;
        public string textureProperty = "";

        public static void Attach(Renderer renderer, bool mesh, string texture = "")
        {
            if (renderer == null) return;
            var capture = renderer.GetComponent<FilmDynamicSurface>();
            if (capture == null) capture = renderer.gameObject.AddComponent<FilmDynamicSurface>();
            capture.recordMesh |= mesh;
            if (!string.IsNullOrEmpty(texture)) capture.textureProperty = texture;
        }
    }

    public sealed class FilmSurfaceFrame
    {
        public int frame;
        public FilmMeshData mesh;
        public byte[] texture;
        public bool linearTexture;
        public FilmSurfaceProperty[] properties;
    }

    public struct FilmSurfaceProperty
    {
        public int material;
        public string name;
        public ShaderPropertyType type;
        public Vector4 value;
    }

    public sealed class FilmSurfaceRecord
    {
        public int renderer;
        public string textureProperty = "";
        public readonly List<FilmSurfaceFrame> frames = new List<FilmSurfaceFrame>();

        internal static void Write(BinaryWriter writer, List<FilmSurfaceRecord> records)
        {
            writer.Write(records.Count);
            foreach (var record in records)
            {
                writer.Write(record.renderer);
                writer.Write(record.textureProperty ?? "");
                writer.Write(record.frames.Count);
                foreach (var frame in record.frames)
                {
                    writer.Write(frame.frame);
                    writer.Write(frame.mesh != null);
                    if (frame.mesh != null) WriteMesh(writer, frame.mesh);
                    writer.Write(frame.texture?.Length ?? 0);
                    if (frame.texture != null) writer.Write(frame.texture);
                    writer.Write(frame.linearTexture);
                    writer.Write(frame.properties?.Length ?? -1);
                    if (frame.properties != null)
                        foreach (var property in frame.properties)
                        {
                            writer.Write(property.material); writer.Write(property.name); writer.Write((byte)property.type);
                            WriteVector(writer, property.value);
                        }
                }
            }
        }

        internal static void Read(BinaryReader reader, List<FilmSurfaceRecord> records)
        {
            int count = Count(reader, 100000);
            for (int i = 0; i < count; i++)
            {
                var record = new FilmSurfaceRecord { renderer = reader.ReadInt32(), textureProperty = reader.ReadString() };
                int frames = Count(reader, 20000000);
                for (int f = 0; f < frames; f++)
                {
                    var frame = new FilmSurfaceFrame { frame = reader.ReadInt32() };
                    if (reader.ReadBoolean()) frame.mesh = ReadMesh(reader);
                    int bytes = Count(reader, 64 * 1024 * 1024);
                    if (bytes != 0)
                    {
                        frame.texture = reader.ReadBytes(bytes);
                        if (frame.texture.Length != bytes) throw new EndOfStreamException();
                    }
                    frame.linearTexture = reader.ReadBoolean();
                    int properties = reader.ReadInt32();
                    if (properties >= 0)
                    {
                        if (properties > 65536) throw new InvalidDataException("Too many procedural material properties.");
                        frame.properties = new FilmSurfaceProperty[properties];
                        for (int p = 0; p < properties; p++) frame.properties[p] = new FilmSurfaceProperty
                        {
                            material = reader.ReadInt32(), name = reader.ReadString(), type = (ShaderPropertyType)reader.ReadByte(), value = ReadVector(reader)
                        };
                    }
                    record.frames.Add(frame);
                }
                records.Add(record);
            }
        }

        private static int Count(BinaryReader reader, int maximum = 4000000)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > maximum) throw new InvalidDataException("Invalid procedural surface element count.");
            return count;
        }

        private static void WriteVector(BinaryWriter writer, Vector4 value)
        { writer.Write(value.x); writer.Write(value.y); writer.Write(value.z); writer.Write(value.w); }
        private static Vector4 ReadVector(BinaryReader reader) => new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        private static void WriteMesh(BinaryWriter writer, FilmMeshData data)
        {
            writer.Write(data.positions.Length);
            foreach (var value in data.positions) { writer.Write(value.x); writer.Write(value.y); writer.Write(value.z); }
            writer.Write(data.normals.Length);
            foreach (var value in data.normals) { writer.Write(value.x); writer.Write(value.y); writer.Write(value.z); }
            WriteVectors(writer, data.tangents); WriteVectors(writer, data.uv0); WriteVectors(writer, data.uv1);
            writer.Write(data.uv0Dimension); writer.Write(data.uv1Dimension);
            writer.Write(data.colors.Length);
            foreach (var value in data.colors) WriteVector(writer, value);
            writer.Write(data.submeshes.Length);
            foreach (var indices in data.submeshes)
            {
                writer.Write(indices.Length);
                foreach (int index in indices) writer.Write(index);
            }
            WriteVector(writer, data.bounds.center); WriteVector(writer, data.bounds.size);
        }

        private static FilmMeshData ReadMesh(BinaryReader reader)
        {
            var data = new FilmMeshData { positions = ReadPositions(reader), normals = ReadPositions(reader) };
            data.tangents = ReadVectors(reader); data.uv0 = ReadVectors(reader); data.uv1 = ReadVectors(reader);
            data.uv0Dimension = reader.ReadInt32(); data.uv1Dimension = reader.ReadInt32();
            data.colors = new Color[Count(reader)];
            for (int i = 0; i < data.colors.Length; i++) data.colors[i] = ReadVector(reader);
            data.submeshes = new int[Count(reader, 65536)][];
            for (int s = 0; s < data.submeshes.Length; s++)
            {
                var indices = data.submeshes[s] = new int[Count(reader, 12000000)];
                for (int i = 0; i < indices.Length; i++)
                {
                    indices[i] = reader.ReadInt32();
                    if ((uint)indices[i] >= data.positions.Length) throw new InvalidDataException("Invalid procedural mesh index.");
                }
            }
            data.bounds = new Bounds(ReadVector(reader), ReadVector(reader));
            return data;
        }

        private static Vector3[] ReadPositions(BinaryReader reader)
        {
            var values = new Vector3[Count(reader)];
            for (int i = 0; i < values.Length; i++) values[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            return values;
        }
        private static void WriteVectors(BinaryWriter writer, Vector4[] values)
        { writer.Write(values.Length); foreach (var value in values) WriteVector(writer, value); }
        private static Vector4[] ReadVectors(BinaryReader reader)
        {
            var values = new Vector4[Count(reader)];
            for (int i = 0; i < values.Length; i++) values[i] = ReadVector(reader);
            return values;
        }

        internal static void ApplyMesh(Mesh mesh, FilmMeshData data)
        {
            mesh.Clear();
            mesh.indexFormat = data.positions.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = data.positions;
            if (data.normals.Length == data.positions.Length) mesh.normals = data.normals;
            if (data.tangents.Length == data.positions.Length) mesh.tangents = data.tangents;
            if (data.colors.Length == data.positions.Length) mesh.colors = data.colors;
            SetUV(mesh, 0, data.uv0, data.uv0Dimension, data.positions.Length);
            SetUV(mesh, 1, data.uv1, data.uv1Dimension, data.positions.Length);
            mesh.subMeshCount = data.submeshes.Length;
            for (int s = 0; s < data.submeshes.Length; s++) mesh.SetTriangles(data.submeshes[s], s, false);
            mesh.bounds = data.bounds;
        }

        private static void SetUV(Mesh mesh, int channel, Vector4[] values, int dimension, int vertices)
        {
            if (values.Length != vertices || vertices == 0) return;
            if (dimension <= 2)
            {
                var uv = new Vector2[values.Length];
                for (int i = 0; i < uv.Length; i++) uv[i] = values[i];
                mesh.SetUVs(channel, uv);
            }
            else if (dimension == 3)
            {
                var uv = new Vector3[values.Length];
                for (int i = 0; i < uv.Length; i++) uv[i] = values[i];
                mesh.SetUVs(channel, uv);
            }
            else mesh.SetUVs(channel, values);
        }
    }

    internal sealed class FilmSurfaceCapture
    {
        internal FilmSurfaceRecord Record;
        internal Renderer Renderer;
        internal FilmDynamicSurface Options;
        private Texture2D lastTexture;
        private uint textureVersion;
        private FilmSurfaceProperty[] properties;

        internal void Sample(int frame)
        {
            if (Renderer == null || Options == null) return;
            var sample = new FilmSurfaceFrame { frame = frame };
            if (Options.recordMesh)
            {
                var filter = Renderer.GetComponent<MeshFilter>();
                sample.mesh = FilmMeshReader.Read(filter != null ? filter.sharedMesh : null);
            }
            if (!string.IsNullOrEmpty(Record.textureProperty) && Renderer.sharedMaterial is Material material &&
                material.HasProperty(Record.textureProperty) && material.GetTexture(Record.textureProperty) is Texture2D texture)
            {
                if (texture.isReadable && (texture != lastTexture || texture.updateCount != textureVersion))
                {
                    sample.texture = texture.EncodeToPNG();
                    sample.linearTexture = !GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat);
                    lastTexture = texture; textureVersion = texture.updateCount;
                }
            }
            var values = ReadProperties(Renderer);
            if (!Same(properties, values)) { properties = values; sample.properties = values; }
            if (sample.mesh != null || sample.texture != null || sample.properties != null) Record.frames.Add(sample);
        }

        private static FilmSurfaceProperty[] ReadProperties(Renderer renderer)
        {
            var result = new List<FilmSurfaceProperty>();
            var materials = renderer.sharedMaterials;
            for (int m = 0; m < materials.Length; m++)
            {
                var material = materials[m];
                if (material == null || material.shader == null) continue;
                var shader = material.shader;
                for (int p = 0; p < shader.GetPropertyCount(); p++)
                {
                    string name = shader.GetPropertyName(p);
                    var type = shader.GetPropertyType(p);
                    if (type == ShaderPropertyType.Texture) continue;
                    Vector4 value = type == ShaderPropertyType.Color ? (Vector4)material.GetColor(name) :
                        type == ShaderPropertyType.Vector ? material.GetVector(name) : new Vector4(material.GetFloat(name), 0, 0, 0);
                    result.Add(new FilmSurfaceProperty { material = m, name = name, type = type, value = value });
                }
            }
            return result.ToArray();
        }

        private static bool Same(FilmSurfaceProperty[] a, FilmSurfaceProperty[] b)
        {
            if (a == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i].material != b[i].material || a[i].name != b[i].name || a[i].type != b[i].type || !a[i].value.Equals(b[i].value)) return false;
            return true;
        }
    }

    internal sealed class FilmSurfacePlayback : IDisposable
    {
        private readonly FilmSurfaceRecord record;
        private readonly Renderer renderer;
        private Mesh mesh;
        private Texture2D texture;
        private Material[] sourceMaterials, materials;
        private int meshFrame = -2, textureFrame = -2, propertyFrame = -2;

        internal FilmSurfacePlayback(FilmSurfaceRecord record, Renderer renderer)
        { this.record = record; this.renderer = renderer; }

        internal void Apply(int frame)
        {
            if (renderer == null) return;
            int last = FilmEvents.LastAtOrBefore(record.frames, frame, f => f.frame);
            int geometry = -1, paint = -1, properties = -1;
            for (int i = last; i >= 0 && (geometry < 0 || paint < 0 || properties < 0); i--)
            {
                var sample = record.frames[i];
                if (geometry < 0 && sample.mesh != null) geometry = i;
                if (paint < 0 && sample.texture != null) paint = i;
                if (properties < 0 && sample.properties != null) properties = i;
            }
            if (geometry != meshFrame && geometry >= 0 && renderer.TryGetComponent<MeshFilter>(out var filter))
            {
                if (mesh == null) { mesh = new Mesh { name = "Filmmaker procedural surface" }; mesh.MarkDynamic(); }
                FilmSurfaceRecord.ApplyMesh(mesh, record.frames[geometry].mesh);
                filter.sharedMesh = mesh;
                meshFrame = geometry;
            }
            var current = renderer.sharedMaterials;
            bool paletteChanged = materials == null || current.Length != materials.Length;
            for (int i = 0; !paletteChanged && i < current.Length; i++) paletteChanged = current[i] != materials[i];
            if (paletteChanged)
            {
                if (materials != null)
                    for (int i = 0; i < current.Length && i < materials.Length; i++)
                        if (current[i] == materials[i]) current[i] = sourceMaterials[i];
                ReleaseMaterials();
                sourceMaterials = current;
                materials = new Material[current.Length];
                for (int i = 0; i < current.Length; i++) if (current[i] != null) materials[i] = new Material(current[i]);
                renderer.sharedMaterials = materials;
                textureFrame = propertyFrame = -2;
            }
            if (paint != textureFrame && paint >= 0)
            {
                var sample = record.frames[paint];
                FilmDefaultHost.DestroyObject(texture);
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, sample.linearTexture)
                    { name = "Filmmaker paint map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                if (!texture.LoadImage(sample.texture, false)) throw new InvalidDataException("Could not decode recorded paint map.");
                foreach (var material in materials) if (material != null && material.HasProperty(record.textureProperty)) material.SetTexture(record.textureProperty, texture);
                textureFrame = paint;
            }
            if (properties != propertyFrame && properties >= 0)
            {
                foreach (var property in record.frames[properties].properties)
                {
                    if ((uint)property.material >= materials.Length) continue;
                    var material = materials[property.material];
                    if (material == null || !material.HasProperty(property.name)) continue;
                    if (property.type == ShaderPropertyType.Color) material.SetColor(property.name, property.value);
                    else if (property.type == ShaderPropertyType.Vector) material.SetVector(property.name, property.value);
                    else material.SetFloat(property.name, property.value.x);
                }
                propertyFrame = properties;
            }
        }

        private void ReleaseMaterials()
        {
            if (materials != null) foreach (var material in materials) FilmDefaultHost.DestroyObject(material);
            materials = null;
        }

        public void Dispose()
        {
            FilmDefaultHost.DestroyObject(mesh); FilmDefaultHost.DestroyObject(texture); ReleaseMaterials();
            mesh = null; texture = null;
        }
    }
}
