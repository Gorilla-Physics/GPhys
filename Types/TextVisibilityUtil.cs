using System;
using System.Collections.Generic;
using System.Text;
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
