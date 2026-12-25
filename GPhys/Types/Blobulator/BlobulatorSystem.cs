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
using UnityEngine.SceneManagement;

namespace GPhys.Types.Blobulator
{
    public class BlobulatorSystem : MonoBehaviour
    {
        public static BlobulatorSystem Instance { get; private set; }

        static readonly List<PaintBlobRenderer> s_Renderers = new List<PaintBlobRenderer>();

        public static IReadOnlyList<PaintBlobRenderer> Renderers => s_Renderers;

        internal static readonly HashSet<GelSprayer> Sprayers = new();
        internal static readonly HashSet<GelEraser> Erasers = new();
        internal static readonly HashSet<Ep3BlobSimulation> Simulations = new();

        public static event Action<Collider, Vector3, Vector3, float, Color32, float> PaintProjected;
        public static event Action<Collider, Vector3, float> PaintErased;

        public static void NotifyPaintProjected(Collider receiver, Vector3 point, Vector3 normal,
            float diameter, Color32 tint, float lifetime) => PaintProjected?.Invoke(receiver, point, normal, diameter, tint, lifetime);

        public static void NotifyPaintErased(Collider receiver, Vector3 point, float radius) =>
            PaintErased?.Invoke(receiver, point, radius);

        internal static void Register(PaintBlobRenderer renderer)
        {
            if (!s_Renderers.Contains(renderer)) s_Renderers.Add(renderer);
        }

        internal static void Unregister(PaintBlobRenderer renderer) => s_Renderers.Remove(renderer);

        public static PaintBlobRenderer CreatePaintBlob(PaintPowerType type, Transform parent = null)
        {
            GameObject go = new GameObject("PaintBlob " + type);
            if (parent != null) go.transform.SetParent(parent, false);
            PaintBlobRenderer renderer = go.AddComponent<PaintBlobRenderer>();
            renderer.PaintType = type;
            return renderer;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                SceneManager.sceneUnloaded -= OnSceneUnloaded;
                Instance = null;
            }
        }

        void Update()
        {
            int frame = Time.frameCount;
            for (int i = s_Renderers.Count - 1; i >= 0; --i)
            {
                if (s_Renderers[i] == null) s_Renderers.RemoveAt(i);
                else s_Renderers[i].FrameUpdate(frame);
            }
        }

        void OnSceneUnloaded(Scene scene)
        {
            for (int i = s_Renderers.Count - 1; i >= 0; --i)
            {
                PaintBlobRenderer renderer = s_Renderers[i];
                if (renderer == null || renderer.gameObject.scene == scene)
                {
                    if (renderer != null) renderer.WaitForJob();
                    s_Renderers.RemoveAt(i);
                }
            }
        }
    }
}
