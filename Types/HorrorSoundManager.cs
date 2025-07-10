using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types
{
    public static class HorrorSoundManager
    {
        public static void PlayHorror(int index)
        {
            if (index < 0 || index >= Plugin.Instance.horrorSFX.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Invalid horror sound index.");
            }
            Plugin.Instance.Horror2D.PlayOneShot(Plugin.Instance.horrorSFX[index]);
        }
    }
}
