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
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types
{
    internal sealed class DecalMeshData
    {
        internal readonly Vector3[] Positions;
        internal readonly int[][] Submeshes;
        internal readonly Vector2[] LightmapUVs;
        internal readonly int[] VertexIds;
        internal long Size { get; }
        internal const int ChunkIndices = 144;
        private Bounds[][] triangleChunks;

        internal DecalMeshData(Vector3[] positions, int[][] submeshes, Vector2[] lightmapUVs = null, int[] vertexIds = null)
        {
            Positions = positions;
            Submeshes = submeshes;
            LightmapUVs = lightmapUVs;
            VertexIds = vertexIds;
            Size = positions.LongLength * 12 + (lightmapUVs?.LongLength ?? 0) * 8 + (vertexIds?.LongLength ?? 0) * 4;
            foreach (var indices in submeshes) Size += (long)indices.Length * 4;
        }

        internal Bounds[] GetTriangleChunks(int submesh)
        {
            var indices = Submeshes[submesh];
            if (indices.Length < ChunkIndices * 2) return null;
            triangleChunks ??= new Bounds[Submeshes.Length][];
            if (triangleChunks[submesh] is Bounds[] cached) return cached;
            var chunks = new Bounds[(indices.Length + ChunkIndices - 1) / ChunkIndices];
            for (int i = 0; i < chunks.Length; i++)
            {
                int start = i * ChunkIndices;
                Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
                for (int j = start; j < Math.Min(indices.Length, start + ChunkIndices); j++)
                {
                    int index = indices[j];
                    if ((uint)index >= Positions.Length) continue;
                    min = Vector3.Min(min, Positions[index]);
                    max = Vector3.Max(max, Positions[index]);
                }
                if (float.IsFinite(min.x)) chunks[i].SetMinMax(min, max);
            }
            return triangleChunks[submesh] = chunks;
        }

        internal static DecalMeshData FromCpu(Mesh mesh)
        {
            var submeshes = new int[mesh.subMeshCount][];
            for (int i = 0; i < submeshes.Length; i++)
            {
                var topology = mesh.GetTopology(i);
                submeshes[i] = topology switch
                {
                    MeshTopology.Triangles => mesh.GetIndices(i),
                    MeshTopology.Quads => TriangulateQuads(mesh.GetIndices(i)),
                    _ => Array.Empty<int>()
                };
            }
            return new DecalMeshData(mesh.vertices, submeshes,
                mesh.HasVertexAttribute(VertexAttribute.TexCoord1) ? mesh.uv2 : null);
        }

        internal static int[] TriangulateQuads(int[] indices)
        {
            var triangles = new int[indices.Length / 4 * 6];
            for (int src = 0, dst = 0; dst < triangles.Length; src += 4, dst += 6)
            {
                triangles[dst] = triangles[dst + 3] = indices[src];
                triangles[dst + 1] = indices[src + 1];
                triangles[dst + 2] = triangles[dst + 4] = indices[src + 2];
                triangles[dst + 5] = indices[src + 3];
            }
            return triangles;
        }
    }

    internal static class DecalMeshReader
    {
        private const long CacheBudget = 32 * 1024 * 1024;
        private const int MaxCachedMeshes = 256;
        private const int MaxPendingMeshes = 16;
        internal static bool HasReadCapacity => Pending.Count < MaxPendingMeshes;
        private static readonly Dictionary<Mesh, GpuRead> Pending = new();
        private static readonly Dictionary<Mesh, LinkedListNode<CacheEntry>> Cache = new();
        private static readonly LinkedList<CacheEntry> Recency = new();
        private static long cachedBytes;

        private sealed class CacheEntry
        {
            internal Mesh Mesh;
            internal DecalMeshData Geometry;
        }

        internal static void CaptureBeforeUpload(Mesh mesh, bool discardCpuCopy)
        {
            if (!mesh.isReadable) return;
            Remove(mesh);
            if (!discardCpuCopy || mesh.vertexCount == 0 || mesh.subMeshCount == 0) return;
            long size = mesh.vertexCount * (mesh.HasVertexAttribute(VertexAttribute.TexCoord1) ? 20L : 12L);
            for (int i = 0; i < mesh.subMeshCount; i++)
                size += mesh.GetIndexCount(i) * 6L;
            if (size <= CacheBudget) Remember(mesh, DecalMeshData.FromCpu(mesh));
        }

        internal static void Read(Mesh mesh, Action<DecalMeshData> complete, bool cacheReadable = false)
        {
            if (mesh.isReadable && !cacheReadable)
            {
                complete(DecalMeshData.FromCpu(mesh));
                return;
            }

            if (Cache.TryGetValue(mesh, out var node))
            {
                Recency.Remove(node);
                Recency.AddLast(node);
                complete(node.Value.Geometry);
                return;
            }

            if (mesh.isReadable)
            {
                var geometry = DecalMeshData.FromCpu(mesh);
                Remember(mesh, geometry);
                complete(geometry);
                return;
            }

            if (Pending.TryGetValue(mesh, out var pending))
            {
                pending.Waiters.Add(complete);
                return;
            }

            if (mesh.vertexCount == 0 || mesh.subMeshCount == 0 || Pending.Count >= MaxPendingMeshes ||
                SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !mesh.HasVertexAttribute(VertexAttribute.Position))
            {
                complete(null);
                return;
            }

            var read = new GpuRead(mesh);
            read.Waiters.Add(complete);
            Pending.Add(mesh, read);
            read.Start();
        }

        private static void Remember(Mesh mesh, DecalMeshData geometry)
        {
            if (geometry == null || geometry.Size > CacheBudget) return;
            Remove(mesh);
            while (cachedBytes + geometry.Size > CacheBudget || Cache.Count >= MaxCachedMeshes)
                Remove(Recency.First.Value.Mesh);

            Cache.Add(mesh, Recency.AddLast(new CacheEntry { Mesh = mesh, Geometry = geometry }));
            cachedBytes += geometry.Size;
        }

        private static void Remove(Mesh mesh)
        {
            if (!Cache.TryGetValue(mesh, out var node)) return;
            Cache.Remove(mesh);
            Recency.Remove(node);
            cachedBytes -= node.Value.Geometry.Size;
        }

        private sealed class GpuRead
        {
            internal readonly List<Action<DecalMeshData>> Waiters = new();
            private readonly Mesh mesh;
            private readonly string meshName;
            private readonly SubMeshDescriptor[] submeshes;
            private readonly VertexChannel positionChannel;
            private readonly VertexChannel? lightmapChannel;
            private readonly int vertexCount, indexSize;
            private Vector3[] positions;
            private Vector2[] lightmapUVs;
            private int[][] indices;
            private int remaining;

            internal GpuRead(Mesh mesh)
            {
                this.mesh = mesh;
                meshName = mesh.name;
                vertexCount = mesh.vertexCount;
                positionChannel = new VertexChannel(mesh, VertexAttribute.Position);
                if (mesh.HasVertexAttribute(VertexAttribute.TexCoord1))
                    lightmapChannel = new VertexChannel(mesh, VertexAttribute.TexCoord1);
                remaining = lightmapChannel is VertexChannel uv && uv.Stream != positionChannel.Stream ? 3 : 2;
                indexSize = mesh.indexFormat == IndexFormat.UInt32 ? 4 : 2;
                submeshes = new SubMeshDescriptor[mesh.subMeshCount];
                for (int i = 0; i < submeshes.Length; i++) submeshes[i] = mesh.GetSubMesh(i);
            }

            internal void Start()
            {
                ReadBuffer(() => mesh.GetVertexBuffer(positionChannel.Stream), bytes =>
                {
                    positionChannel.Validate(bytes, vertexCount);
                    positions = new Vector3[vertexCount];
                    for (int i = 0; i < positions.Length; i++) positions[i] = positionChannel.Read(bytes, i);
                    if (lightmapChannel is VertexChannel sharedUV && sharedUV.Stream == positionChannel.Stream)
                        DecodeLightmapUVs(sharedUV, bytes);
                });
                if (lightmapChannel is VertexChannel uv && uv.Stream != positionChannel.Stream)
                    ReadBuffer(() => mesh.GetVertexBuffer(uv.Stream), bytes => DecodeLightmapUVs(uv, bytes));
                ReadBuffer(mesh.GetIndexBuffer, bytes => indices = DecodeIndices(bytes));
            }

            private void ReadBuffer(Func<GraphicsBuffer> acquire, Action<byte[]> decode)
            {
                GraphicsBuffer buffer = null;
                try
                {
                    buffer = acquire();
                    if (buffer == null || !buffer.IsValid())
                    {
                        buffer?.Dispose();
                        FinishBuffer();
                        return;
                    }

                    if (SystemInfo.supportsAsyncGPUReadback)
                    {
                        var reading = buffer;
                        AsyncGPUReadback.Request(reading, request =>
                        {
                            try
                            {
                                if (request.hasError)
                                    ReadSynchronously(reading, decode);
                                else
                                    decode(request.GetData<byte>().ToArray());
                            }
                            catch (Exception exception)
                            {
                                Log.Warn($"Decal mesh readback failed for {meshName}: {exception.Message}");
                            }
                            finally
                            {
                                reading.Dispose();
                                FinishBuffer();
                            }
                        });
                        return;
                    }

                    ReadSynchronously(buffer, decode);
                }
                catch (Exception exception)
                {
                    Log.Warn($"Decal mesh readback failed for {meshName}: {exception.Message}");
                }

                buffer?.Dispose();
                FinishBuffer();
            }

            private static void ReadSynchronously(GraphicsBuffer buffer, Action<byte[]> decode)
            {
                var bytes = new byte[checked(buffer.count * buffer.stride)];
                buffer.GetData(bytes);
                decode(bytes);
            }

            private void FinishBuffer()
            {
                if (--remaining != 0) return;
                Pending.Remove(mesh);
                var result = positions == null || indices == null ? null : new DecalMeshData(positions, indices, lightmapUVs);
                if (mesh != null) Remember(mesh, result);
                foreach (var complete in Waiters) complete(result);
                Waiters.Clear();
            }

            private void DecodeLightmapUVs(VertexChannel channel, byte[] data)
            {
                channel.Validate(data, vertexCount);
                lightmapUVs = new Vector2[vertexCount];
                for (int i = 0; i < lightmapUVs.Length; i++) lightmapUVs[i] = channel.Read(data, i);
            }

            private readonly struct VertexChannel
            {
                internal readonly int Stream;
                private readonly VertexAttributeFormat format;
                private readonly int stride, offset, dimensions, size;

                internal VertexChannel(Mesh mesh, VertexAttribute attribute)
                {
                    Stream = mesh.GetVertexAttributeStream(attribute);
                    stride = mesh.GetVertexBufferStride(Stream);
                    offset = mesh.GetVertexAttributeOffset(attribute);
                    dimensions = mesh.GetVertexAttributeDimension(attribute);
                    format = mesh.GetVertexAttributeFormat(attribute);
                    size = format switch
                    {
                        VertexAttributeFormat.Float32 or VertexAttributeFormat.UInt32 or VertexAttributeFormat.SInt32 => 4,
                        VertexAttributeFormat.Float16 or VertexAttributeFormat.UNorm16 or VertexAttributeFormat.SNorm16 or
                            VertexAttributeFormat.UInt16 or VertexAttributeFormat.SInt16 => 2,
                        _ => 1
                    };
                }

                internal void Validate(byte[] data, int vertexCount)
                {
                    if (dimensions < 1 || offset + size * dimensions > stride || (long)vertexCount * stride > data.Length)
                        throw new InvalidOperationException("Invalid vertex attribute layout.");
                }

                internal Vector3 Read(byte[] data, int vertex)
                {
                    int start = vertex * stride + offset;
                    return new Vector3(Component(data, start), dimensions >= 2 ? Component(data, start + size) : 0f,
                        dimensions >= 3 ? Component(data, start + size * 2) : 0f);
                }

                private float Component(byte[] data, int at) => format switch
                {
                    VertexAttributeFormat.Float32 => BitConverter.ToSingle(data, at),
                    VertexAttributeFormat.Float16 => Mathf.HalfToFloat(BitConverter.ToUInt16(data, at)),
                    VertexAttributeFormat.UNorm8 => data[at] / 255f,
                    VertexAttributeFormat.SNorm8 => Mathf.Max(-1f, (sbyte)data[at] / 127f),
                    VertexAttributeFormat.UNorm16 => BitConverter.ToUInt16(data, at) / 65535f,
                    VertexAttributeFormat.SNorm16 => Mathf.Max(-1f, BitConverter.ToInt16(data, at) / 32767f),
                    VertexAttributeFormat.UInt8 => data[at],
                    VertexAttributeFormat.SInt8 => (sbyte)data[at],
                    VertexAttributeFormat.UInt16 => BitConverter.ToUInt16(data, at),
                    VertexAttributeFormat.SInt16 => BitConverter.ToInt16(data, at),
                    VertexAttributeFormat.UInt32 => BitConverter.ToUInt32(data, at),
                    VertexAttributeFormat.SInt32 => BitConverter.ToInt32(data, at),
                    _ => throw new NotSupportedException($"Unsupported mesh vertex format {format}.")
                };
            }

            private int[][] DecodeIndices(byte[] data)
            {
                var decoded = new int[submeshes.Length][];
                for (int i = 0; i < submeshes.Length; i++)
                {
                    var submesh = submeshes[i];
                    if (submesh.topology is not (MeshTopology.Triangles or MeshTopology.Quads))
                    {
                        decoded[i] = Array.Empty<int>();
                        continue;
                    }

                    int start = checked(submesh.indexStart * indexSize);
                    if ((long)start + (long)submesh.indexCount * indexSize > data.Length)
                        throw new InvalidOperationException("Invalid submesh index range.");

                    var values = new int[submesh.indexCount];
                    for (int j = 0; j < values.Length; j++)
                    {
                        int at = start + j * indexSize;
                        int index = indexSize == 4 ? BitConverter.ToInt32(data, at) : BitConverter.ToUInt16(data, at);
                        values[j] = index + submesh.baseVertex;
                    }
                    decoded[i] = submesh.topology == MeshTopology.Quads ? DecalMeshData.TriangulateQuads(values) : values;
                }
                return decoded;
            }
        }
    }
}
