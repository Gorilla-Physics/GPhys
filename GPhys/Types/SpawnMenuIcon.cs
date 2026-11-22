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
using UnityEngine;
using UnityEngine.UI;

namespace GPhys.Types
{
    internal sealed class SpawnMenuIcon
    {
        internal const float ReloadDelay = 30f;
        private readonly Plugin.GPhysObject spawnable;
        private readonly RawImage image;
        private readonly Texture placeholder;
        private bool loading;
        private float reloadAt;

        internal SpawnMenuIcon(Plugin.GPhysObject spawnable, RawImage image)
        {
            this.spawnable = spawnable;
            this.image = image;
            placeholder = image.texture;
            ApplyTexture();
        }

        internal void Refresh()
        {
            if (image == null) return;
            ApplyTexture();
            if (spawnable.Icon != null || loading || Time.unscaledTime < reloadAt || spawnable.ReloadIconFunc == null)
                return;

            loading = true;
            try
            {
                spawnable.ReloadIconFunc(Complete);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Complete(null);
            }
        }

        private void Complete(Texture2D texture)
        {
            loading = false;
            if (spawnable.Icon == null && texture != null) spawnable.Icon = texture;
            if (spawnable.Icon == null) reloadAt = Time.unscaledTime + ReloadDelay;
            ApplyTexture();
        }

        private void ApplyTexture()
        {
            if (image == null) return;
            Texture texture = spawnable.Icon != null ? spawnable.Icon : placeholder;
            if (image.texture != texture) image.texture = texture;
        }
    }
}
