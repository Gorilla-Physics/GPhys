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

using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace GPhys.Types
{
    [Serializable]
    public class GSPRData
    {
        public string name;
        public int frameRate;
        public FaceMode faceMode;
        public LoopMode loopMode;
        public TransparencyMode transparency;
        public List<string> effects = new List<string>();
        public Texture2D[] frames;

        public enum FaceMode
        { Camera, Fixed, Upright }

        public enum LoopMode
        { Loop, PingPong, Once }

        public enum TransparencyMode
        { Alpha, Greyscale }
    }

    public static class GSPRManager
    {
        public static GSPRData LoadGSPR(string file)
        {
            if (!File.Exists(file)) return null;

            using MemoryStream mem = new MemoryStream(File.ReadAllBytes(file));
            using ZipArchive zip = new ZipArchive(mem, ZipArchiveMode.Read);

            string json = new StreamReader(zip.GetEntry("metadata.json").Open()).ReadToEnd();
            GSPRData d = JsonConvert.DeserializeObject<GSPRData>(json);

            List<Texture2D> tmp = new List<Texture2D>();
            foreach (var e in zip.Entries)
            {
                if (!e.Name.EndsWith(".png")) continue;
                byte[] bytes = new BinaryReader(e.Open()).ReadBytes((int)e.Length);

                Texture2D tx = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tx.LoadImage(bytes);

                if (d.transparency == GSPRData.TransparencyMode.Greyscale)
                {
                    Color32[] p = tx.GetPixels32();
                    for (int i = 0; i < p.Length; i++) p[i].a = p[i].r;
                    tx.SetPixels32(p); tx.Apply();
                }

                tmp.Add(tx);
            }

            d.frames = tmp.ToArray();
            return d;
        }
    }

    public class GSPRPlayer : MonoBehaviour
    {
        public GPhys.Types.GSPRData gsprData;
        public int currentFrame;

        public enum TargetType
        { Renderer, Material, Texture }

        public TargetType targetType;

        public Renderer targetRenderer;
        public Material targetMaterial;
        public Texture2D targetTextureSlot;

        private float timer;
        private bool pingForward = true;
        private int max;

        private void Awake()
        {
            if (gsprData == null || gsprData.frames == null || gsprData.frames.Length == 0) return;
            max = gsprData.frames.Length - 1;

            if (targetType == TargetType.Renderer && targetRenderer != null)
                targetRenderer.material.mainTexture = gsprData.frames[0];

            if (targetType == TargetType.Material && targetMaterial != null)
                targetMaterial.mainTexture = gsprData.frames[0];

            if (targetType == TargetType.Texture && targetTextureSlot != null)
                Graphics.CopyTexture(gsprData.frames[0], targetTextureSlot);
        }

        private void Update()
        {
            if (gsprData == null || max < 0) return;

            timer += Time.deltaTime;
            if (timer >= 1f / gsprData.frameRate)
            {
                timer = 0f;
                switch (gsprData.loopMode)
                {
                    case GPhys.Types.GSPRData.LoopMode.Loop:
                        currentFrame = (currentFrame == max) ? 0 : currentFrame + 1;
                        break;

                    case GPhys.Types.GSPRData.LoopMode.PingPong:
                        if (pingForward)
                        {
                            if (currentFrame == max) { pingForward = false; currentFrame--; }
                            else currentFrame++;
                        }
                        else
                        {
                            if (currentFrame == 0) { pingForward = true; currentFrame++; }
                            else currentFrame--;
                        }
                        break;

                    case GPhys.Types.GSPRData.LoopMode.Once:
                        if (currentFrame < max) currentFrame++;
                        break;
                }
                Apply();
            }
        }

        private void Apply()
        {
            Texture2D tex = gsprData.frames[currentFrame];

            if (targetType == TargetType.Renderer && targetRenderer != null)
                targetRenderer.material.mainTexture = tex;
            else if (targetType == TargetType.Material && targetMaterial != null)
                targetMaterial.mainTexture = tex;
            else if (targetType == TargetType.Texture && targetTextureSlot != null)
                Graphics.CopyTexture(tex, targetTextureSlot);
        }
    }
}
