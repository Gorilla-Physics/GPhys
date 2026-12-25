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
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourcePropModels
    {
        private readonly Dictionary<string, (int Checksum, Vector3 Lit)> headers = new();

        // materialsystem/hardwareverts.h. vrad already worked out the light on every single vertex, all we have to do is read it.
        private bool BakedLight(MeshRenderer renderer, Mesh mesh, string name, int index)
        {
            const int version = 2, headerSize = 40, meshSize = 28;
            string file = index + ".vhv";
            var data = geometry.HdrLight ? content.Read("sp_hdr_" + file) ?? content.Read("sp_" + file) : content.Read("sp_" + file);
            if (data == null || data.Length < headerSize || Int(data, 0) != version || Int(data, 12) != 4 ||
                !headers.TryGetValue(name, out var header) || Int(data, 4) != header.Checksum) return false;
            int meshes = Int(data, 20), count = 0;
            if (meshes < 1 || meshes > (data.Length - headerSize) / meshSize) return false;
            var colors = new Color32[mesh.vertexCount];
            for (int i = 0; i < meshes; i++)
            {
                int at = headerSize + i * meshSize;
                if (Int(data, at) != 0) continue;
                int verts = Int(data, at + 4), offset = Int(data, at + 8);
                if (verts < 0 || verts > colors.Length - count || offset < 0 || offset > data.Length - verts * 4) return false;
                for (int v = 0; v < verts; v++, offset += 4)
                    colors[count++] = new Color32(data[offset + 2], data[offset + 1], data[offset], 255);
            }
            if (count != colors.Length) return false;
            var stream = geometry.Own(new Mesh { indexFormat = IndexFormat.UInt32, name = "baked light " + index });
            stream.vertices = mesh.vertices;
            stream.colors32 = colors;
            stream.UploadMeshData(true);
            renderer.additionalVertexStreams = stream;
            return true;
        }
    }
}
