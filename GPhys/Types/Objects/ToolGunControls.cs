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

using TMPro;
using UnityEngine;

namespace GPhys.Types.Objects
{
    internal sealed class ToolGunControls
    {
        private bool ready, lastNext, lastPrevious, triggerHeld, scrollHeld;

        internal (int Mode, int Scroll, bool Fire) Read(bool enabled, bool next, bool previous, float scroll, float trigger)
        {
            bool pulling = trigger > (triggerHeld ? .40f : .70f);
            bool scrolling = Mathf.Abs(scroll) > (scrollHeld ? .28f : .65f);
            int mode = (next && !lastNext ? 1 : 0) - (previous && !lastPrevious ? 1 : 0);
            int selection = scrolling && !scrollHeld ? (scroll > 0f ? 1 : -1) : 0;
            bool fire = pulling && !triggerHeld;
            var result = enabled && ready ? (mode, selection, fire && mode == 0) : default;
            ready = enabled;
            lastNext = next;
            lastPrevious = previous;
            triggerHeld = pulling;
            scrollHeld = scrolling;
            return result;
        }

        internal static int Wrap(int index, int count) => count > 0 ? ((index % count) + count) % count : 0;

        internal static TextMeshProUGUI CreateModeLabel(TextMeshProUGUI status)
        {
            if (!status) return null;
            var mode = Object.Instantiate(status, status.rectTransform.parent, false);
            mode.name = "Tool mode";

            var rect = status.rectTransform;
            var upper = rect.localRotation * Vector3.up;
            var center = rect.localPosition;
            rect.localPosition = center - upper * (rect.rect.height * rect.localScale.y * .33f);
            mode.rectTransform.localPosition = center + upper * (rect.rect.height * rect.localScale.y * .60f);

            status.enableAutoSizing = true;
            status.fontSizeMin = 15f;
            status.fontSizeMax = 24f;
            status.overflowMode = TextOverflowModes.Ellipsis;
            status.raycastTarget = false;
            mode.enableAutoSizing = true;
            mode.fontSizeMin = 20f;
            mode.fontSizeMax = 35f;
            mode.enableWordWrapping = false;
            mode.fontStyle = FontStyles.Bold;
            mode.color = new Color(.72f, .92f, 1f);
            mode.raycastTarget = false;
            return mode;
        }
    }
}
