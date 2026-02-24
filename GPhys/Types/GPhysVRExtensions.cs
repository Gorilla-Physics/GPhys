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

using OVR.OpenVR;
using System;
using UnityEngine;
using Valve.VR;
using EColorSpace = OVR.OpenVR.EColorSpace;
using ETextureType = OVR.OpenVR.ETextureType;
using EVROverlayError = OVR.OpenVR.EVROverlayError;
using OpenVR = OVR.OpenVR.OpenVR;
using Texture_t = OVR.OpenVR.Texture_t;

namespace GPhys.Types
{
    public static class GPhysVRExtensions
    {
        public static Texture loadingTexture;
        public static Texture loadingTextureXen;

        private static ulong _loadingOverlayHandle = OpenVR.k_ulOverlayHandleInvalid;

        #region Loading Screen

        public static void ShowLoadingScreen(Texture targetTexture)
        {
            OpenVR.Compositor.FadeToColor(1f, 0f, 0f, 0f, 1f, false);

            if (_loadingOverlayHandle == OpenVR.k_ulOverlayHandleInvalid)
            {
                var err = OpenVR.Overlay.CreateOverlay("GPhys_LoadingOverlay", "GPhys Loading Overlay", ref _loadingOverlayHandle);
                if (err != EVROverlayError.None)
                {
                    Debug.LogError("Failed to create overlay: " + err);
                    return;
                }
            }

            if (loadingTexture != null)
            {
                var tex = new Texture_t
                {
                    handle = targetTexture.GetNativeTexturePtr(),
                    eColorSpace = EColorSpace.Auto,
                    eType = ETextureType.DirectX
                };

                OpenVR.Overlay.SetOverlayTexture(_loadingOverlayHandle, ref tex);
                OpenVR.Overlay.ShowOverlay(_loadingOverlayHandle);
            }
        }

        public static void HideLoadingScreen()
        {
            OpenVR.Compositor.FadeToColor(1f, 1f, 1f, 1f, 1f, false);

            if (_loadingOverlayHandle != OpenVR.k_ulOverlayHandleInvalid)
            {
                OpenVR.Overlay.HideOverlay(_loadingOverlayHandle);
            }
        }

        #endregion Loading Screen
    }
}
