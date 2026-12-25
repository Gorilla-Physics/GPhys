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

namespace GPhys.Types.Blobulator
{
    public struct BlobRenderInfo
    {
        public float CubeWidth;      
        public float CutoffRadius;   
        public float RenderRadius;   
        public float ViewScale;                 
        public int ViewID;                 

        public static BlobRenderInfo Default => new BlobRenderInfo
        {
            CubeWidth = BlobRender.paintblob_isosurface_box_width,
            CutoffRadius = BlobRender.r_paintblob_blr_cutoff_radius,
            RenderRadius = BlobRender.r_paintblob_blr_render_radius,
            ViewScale = 1.0f,
            ViewID = 0,
        };
    }

    public sealed class BlobRenderContext
    {
        public readonly BlobSectionPool SectionPool = new BlobSectionPool();
        public readonly BlobSectionRenderer Renderer;
        public readonly ImpTiler Tiler;
        public readonly BlobMeshBuffer Output = new BlobMeshBuffer();
        internal readonly List<KeyValuePair<float, int>> SortedParticles = new List<KeyValuePair<float, int>>();
        internal readonly BlobPortalMatrix[] InvertedMatrices = new BlobPortalMatrix[BlobulatorDefines.MAX_NUMBER_OF_EXCLUSION_MATRICES];

        public BlobRenderContext()
        {
            Renderer = new BlobSectionRenderer(SectionPool);
            Renderer.Output = Output;
            Tiler = new ImpTiler(Renderer);
        }

        public void FrameUpdate(int renderFrame) => SectionPool.FrameUpdate(renderFrame);
    }

    public static class BlobRender
    {
        public static bool r_paintblob_draw_isosurface = true;
        public static bool r_paintblob_rotate = false;
        public static float r_paintblob_blr_scale = 1.0f;
        public static float r_paintblob_highres_cube = 0.8f;
        public static int r_paintblob_tile_index_to_draw = -1;
        public static bool r_paintblob_debug_draw_margin = false;
        public static bool r_paintblob_mainview_highres = true;
        public static bool r_paintblob_otherviews_highres = false;
        public static bool r_paintblob_only_mainview_displayed = false;
        public static bool r_paintblob_force_single_pass = false;
        public static float r_paintblob_blr_render_radius = 1.3f;
        public static float r_paintblob_blr_cutoff_radius = 5.5f;
        public static float paintblob_draw_distance_from_eye = 18.0f;
        public static float paintblob_isosurface_box_width = 8.0f;
        public static float paintblob_min_radius_scale = 0.7f;
        public static float paintblob_max_radius_scale = 1.0f;

        public const int NUMBER_OF_PARTICLES_FOR_SINGLE_PASS = BlobulatorDefines.NUMBER_OF_PARTICLES_FOR_SINGLE_PASS;

        public static bool UseTwoPassesToDraw(int particleCount)
        {
            if (r_paintblob_force_single_pass)
            {
                return false;
            }
            return particleCount > NUMBER_OF_PARTICLES_FOR_SINGLE_PASS;
        }

        public static Vector3 CalculateCenter(ImpParticle[] particles, int numberOfParticles)
        {
            Vector3 center = Vector3.zero;
            int count = numberOfParticles;
            int p = 0;
            while (count >= 16)
            {
                Vector3 c0 = particles[p + 0].Center + particles[p + 1].Center;
                Vector3 c1 = particles[p + 2].Center + particles[p + 3].Center;
                Vector3 c2 = particles[p + 4].Center + particles[p + 5].Center;
                Vector3 c3 = particles[p + 6].Center + particles[p + 7].Center;
                Vector3 c4 = particles[p + 8].Center + particles[p + 9].Center;
                Vector3 c5 = particles[p + 10].Center + particles[p + 11].Center;
                Vector3 c6 = particles[p + 12].Center + particles[p + 13].Center;
                Vector3 c7 = particles[p + 14].Center + particles[p + 15].Center;
                c0 += c4;
                c1 += c5;
                c2 += c6;
                c3 += c7;
                c0 += c1;
                c2 += c3;
                center += c0;
                center += c1;
                count -= 16;
                p += 16;
            }
            while (count >= 4)
            {
                Vector3 c0 = particles[p + 0].Center + particles[p + 1].Center;
                Vector3 c1 = particles[p + 2].Center + particles[p + 3].Center;
                center += c0;
                center += c1;
                count -= 4;
                p += 4;
            }
            while (count >= 1)
            {
                center += particles[p].Center;
                --count;
                ++p;
            }
            return center / numberOfParticles;
        }

        public static bool RenderBlob(BlobRenderContext context, bool useBlobulator, in BlobRenderInfo info, Vector3 eyePositionSourceUnits,
            BlobPortalMatrix[] portalMatrices, int portalMatrixCount, ImpParticle[] particles, int particleCount)
        {
            context.Output.Clear();
            if (particleCount <= 0)
            {
                return true;
            }
            if (portalMatrices == null)
            {
                portalMatrixCount = 0;
            }
            portalMatrixCount = Math.Min(portalMatrixCount, BlobulatorDefines.MAX_NUMBER_OF_EXCLUSION_MATRICES);

            if (!useBlobulator || !r_paintblob_draw_isosurface)
            {
                DrawSpheres(context, eyePositionSourceUnits, info, particles, particleCount, portalMatrices, portalMatrixCount);
                return true;
            }
            return DrawIsoSurface(context, info, particles, particleCount, portalMatrices, portalMatrixCount);
        }

        static bool DrawIsoSurface(BlobRenderContext context, in BlobRenderInfo info, ImpParticle[] particles, int particleCount,
            BlobPortalMatrix[] matrices, int matrixCount)
        {
            float paintResolutionHigh = r_paintblob_highres_cube;
            const float maxPaintScale = 2.5f;
            float paintResolutionLow = paintResolutionHigh * maxPaintScale;
            float paintResolution;
            if (info.ViewID == 0)
            {
                paintResolution = r_paintblob_mainview_highres ? paintResolutionHigh : paintResolutionLow;
            }
            else
            {
                if (r_paintblob_only_mainview_displayed)
                {
                    return false;
                }
                paintResolution = r_paintblob_otherviews_highres ? paintResolutionHigh : paintResolutionLow;
            }
            paintResolution *= info.ViewScale;

            ImpTiler tiler = context.Tiler;
            tiler.SetCubeWidth(info.CubeWidth * r_paintblob_blr_scale * paintResolution);
            tiler.SetRenderRadius(info.CubeWidth * r_paintblob_blr_scale * info.RenderRadius);
            tiler.SetCutoffRadius(info.CubeWidth * r_paintblob_blr_scale * info.CutoffRadius);
            tiler.SetTileIndexToDraw(r_paintblob_tile_index_to_draw);

            Vector3 center = CalculateCenter(particles, particleCount);
            tiler.BeginFrame(center, !r_paintblob_debug_draw_margin, particles);
            tiler.SetPortalMatrices(matrices, matrixCount);
            for (int i = 0; i < particleCount; i++)
            {
                tiler.InsertParticle(i);
            }
            if (r_paintblob_rotate)
            {
                tiler.DrawSurfaceSorted(center);
            }
            else
            {
                tiler.DrawSurface();
            }
            tiler.EndFrame();
            return true;
        }

        static void DrawSpheres(BlobRenderContext context, Vector3 eye, in BlobRenderInfo info, ImpParticle[] particles, int particleCount,
            BlobPortalMatrix[] matrices, int matrixCount)
        {
            List<KeyValuePair<float, int>> sorted = context.SortedParticles;
            sorted.Clear();
            for (int i = 0; i < particleCount; i++)
            {
                sorted.Add(new KeyValuePair<float, int>(Vector3.Distance(particles[i].Center, eye), i));
            }
            sorted.Sort((a, b) => a.Key.CompareTo(b.Key));

            BlobPortalMatrix[] inv = context.InvertedMatrices;
            for (int i = 0; i < matrixCount; ++i)
            {
                inv[i] = matrices[i].Inverted();
            }

            BlobMeshBuffer output = context.Output;
            float[,] pos = BlobFastSphere.PosData;
            int[,] tri = BlobFastSphere.TriData;
            for (int j = 0; j < sorted.Count; j++)
            {
                ref ImpParticle p = ref particles[sorted[j].Value];
                if (!(p.Scale > 0.01f) || output.IsFull)
                {
                    continue;
                }
                float radius = info.CubeWidth * p.Scale;
                int offset = output.VertexCount;
                for (int i = 0; i < BlobFastSphere.VertexCount; i++)
                {
                    float px = pos[i, 0] + p.Center.x + pos[i, 5] * radius;
                    float py = pos[i, 1] + p.Center.y + pos[i, 6] * radius;
                    float pz = pos[i, 2] + p.Center.z + pos[i, 7] * radius;
                    if (matrixCount != 0)
                    {
                        BlobJobCache.PortalBoxProjection(matrices, inv, matrixCount, ref px, ref py, ref pz);
                    }
                    output.AddVertex(px, py, pz, pos[i, 5], pos[i, 6], pos[i, 7]);
                }
                for (int i = 0; i < BlobFastSphere.TriangleCount; i++)
                {
                    output.AddIndex(tri[i, 0] + offset);
                    output.AddIndex(tri[i, 1] + offset);
                    output.AddIndex(tri[i, 2] + offset);
                }
            }
        }

        public static bool CullSphere(Plane[] planes, int planeCount, Vector3 centerMeters, float radiusMeters)
        {
            for (int i = 0; i < planeCount; ++i)
            {
                if (planes[i].GetDistanceToPoint(centerMeters) < -radiusMeters)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
