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

using TMPro;
using UnityEngine;

namespace GPhys.Types
{
    public static class TextVisibilityUtil
    {
        public static string GetVisibleText(Camera cam, TextMeshPro tmp)
        {
            tmp.ForceMeshUpdate();
            var textInfo = tmp.textInfo;

            string visibleText = "";

            for (int i = 0; i < textInfo.characterCount; i++)
            {
                var charInfo = textInfo.characterInfo[i];

                if (!charInfo.isVisible)
                    continue;

                Vector3 worldPos = tmp.transform.TransformPoint((charInfo.bottomLeft + charInfo.topRight) / 2);

                Vector3 viewportPoint = cam.WorldToViewportPoint(worldPos);

                if (viewportPoint.z > 0 &&
                    viewportPoint.x >= 0 && viewportPoint.x <= 1 &&
                    viewportPoint.y >= 0 && viewportPoint.y <= 1)
                {
                    visibleText += charInfo.character;
                }
            }

            return visibleText;
        }
    }
}
