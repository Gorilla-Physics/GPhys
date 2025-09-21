using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public static class SuspenseManager
    {
        public static void PlaySuspense(int susIndex)
        {
            if (susIndex < 0 || susIndex >= Plugin.Instance.SuspenceClips.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(susIndex), "Invalid sus index.");
            }
            Plugin.Instance.Suspence2D.PlayOneShot(Plugin.Instance.SuspenceClips[susIndex]);
        }
    }
}
