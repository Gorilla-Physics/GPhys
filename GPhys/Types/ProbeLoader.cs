// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class ProbeLoader : Singleton<ProbeLoader>
    {
        public List<ProbeData> probes = new List<ProbeData>();
        public Dictionary<string, ProbeData> SceneProbePairs = new Dictionary<string, ProbeData>() 
        { 
            { "GorillaTag", new ProbeData("path") }
        };
        public class ProbeData
        {
            public string path;
            public ReflectionProbe probe;

            public void Load()
            {
                Cubemap cube = PrecacheAsset<Cubemap>(path);
                GameObject obj = CreateNewObject("ReflectionProbe_" + path);
                ReflectionProbe probe = obj.AddComponent<ReflectionProbe>();
                int textureResolution = cube.width; 

                probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
                probe.customBakedTexture = cube;

                probe.size = new Vector3(5000, 5000, 5000);
                probe.importance = 9999;
                probe.blendDistance = 0f;
                probe.boxProjection = false;
                probe.resolution = textureResolution;

                obj.transform.position = Vector3.zero;

                this.probe = probe;
            }

            public ProbeData(string path) // probe is made during runetime
            {
                this.path = path;
            }
        }

        public void LoadProbe(ProbeData load)
        {
            probes.Add(load);
        }
    }
}
