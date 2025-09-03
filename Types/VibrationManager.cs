using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types
{
    public static class VibrationManager
    {
        public static void Vibrate(float duration, float frequency, float amplitude, bool isLeftHand) => GorillaTagger.Instance.StartVibration(isLeftHand, amplitude, duration);
        public static void RiseVibration(float duration, float frequency, float maxAmplitude, bool isLeftHand)
        {
            float elapsed = 0f;
            float step = 0.05f;
            while (elapsed < duration)
            {
                float currentAmplitude = (elapsed / duration) * maxAmplitude;
                Vibrate(step, frequency, currentAmplitude, isLeftHand);
                System.Threading.Thread.Sleep((int)(step * 1000));
                elapsed += step;
            }
        }
        public static void GunshotVibration(bool isLeftHand) => Vibrate(0.1f, 1f, 0.5f, isLeftHand);
    }
}
