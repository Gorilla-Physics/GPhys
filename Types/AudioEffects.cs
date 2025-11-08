using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    [DisallowMultipleComponent]
    public class AudioEffects : MonoBehaviour
    {
        public static AudioEffects Instance { get; private set; }

        public enum EffectType
        { EarRing }

        private AudioSource source;
        private Dictionary<EffectType, AudioClip> generatedClips;
        private readonly List<AudioSource> affectedSources = new List<AudioSource>(16);
        private readonly List<AudioLowPassFilter> cachedFilters = new List<AudioLowPassFilter>(16);
        private readonly List<float> originalVolumes = new List<float>(16);

        private bool mufflingActive = false;

        private const float TWO_PI = 2f * Mathf.PI;

        public void Init()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.loop = false;
            source.playOnAwake = false;

            generatedClips = new Dictionary<EffectType, AudioClip>(1);
            generatedClips[EffectType.EarRing] = GenerateEarRingClip(8000f, 3f, 0.2f, 1.5f, 0.8f);
        }

        public void PlayEffect(EffectType type)
        {
            if (!generatedClips.TryGetValue(type, out AudioClip clip))
                return;

            source.Stop();
            source.clip = clip;
            source.Play();

            if (type == EffectType.EarRing)
                StartCoroutine(ApplyMuffling(clip.length));
        }

        private System.Collections.IEnumerator ApplyMuffling(float duration)
        {
            if (mufflingActive) yield break;
            mufflingActive = true;

            affectedSources.Clear();
            cachedFilters.Clear();
            originalVolumes.Clear();

            AudioSource[] allSources = FindObjectsOfType<AudioSource>();
            int sourceCount = allSources.Length;

            for (int i = 0; i < sourceCount; i++)
            {
                var s = allSources[i];
                if (s == source) continue;

                affectedSources.Add(s);
                originalVolumes.Add(s.volume);

                var filter = s.GetComponent<AudioLowPassFilter>();
                if (filter == null)
                    filter = s.gameObject.AddComponent<AudioLowPassFilter>();

                cachedFilters.Add(filter);
                filter.cutoffFrequency = 800f;
                s.volume *= 0.5f;
            }

            yield return new WaitForSeconds(duration);

            int affectedCount = affectedSources.Count;
            for (int i = 0; i < affectedCount; i++)
            {
                var s = affectedSources[i];
                var filter = cachedFilters[i];

                if (filter != null)
                    Destroy(filter);

                if (s != null)
                    s.volume = originalVolumes[i];
            }

            mufflingActive = false;
        }

        private AudioClip GenerateEarRingClip(
            float baseFreq = 3000f,
            float duration = 3.0f,
            float fadeIn = 0.1f,
            float fadeOut = 1.5f,
            float maxVolume = 0.8f,
            float lfoRate = 0.25f,
            float lfoAmp = 0.2f
        )
        {
            const int sampleRate = 44100;
            int sampleCount = Mathf.RoundToInt(sampleRate * duration);
            float[] data = new float[sampleCount];

            float invSampleRate = 1f / sampleRate;
            float baseFreqTwoPi = TWO_PI * baseFreq;
            float lfoRateTwoPi = TWO_PI * lfoRate;
            float invFadeIn = 1f / fadeIn;
            float invFadeOut = 1f / fadeOut;
            float fadeOutStart = duration - fadeOut;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i * invSampleRate;

                float env = 1f;
                if (t < fadeIn)
                    env = t * invFadeIn;
                else if (t > fadeOutStart)
                    env = (duration - t) * invFadeOut;

                float lfo = 1f + lfoAmp * Mathf.Sin(lfoRateTwoPi * t);
                float sample = Mathf.Sin(baseFreqTwoPi * t);
                data[i] = sample * maxVolume * env * lfo;
            }

            AudioClip clip = AudioClip.Create("EarRing", sampleCount, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}