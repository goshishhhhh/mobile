using UnityEngine;

namespace Mothlight.Catch
{
    public static class SynthTone
    {
        private const int SampleRate = 44100;
        private const float FadeFraction = 0.15f;

        public static AudioClip Create(string name, float startFrequency, float endFrequency, float duration, float volume)
        {
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            var samples = new float[sampleCount];
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleCount;
                float frequency = Mathf.Lerp(startFrequency, endFrequency, t);
                phase += 2f * Mathf.PI * frequency / SampleRate;

                float envelope = Mathf.Min(1f, Mathf.Min(t, 1f - t) / FadeFraction);
                samples[i] = Mathf.Sin(phase) * envelope * volume;
            }

            AudioClip clip = AudioClip.Create(name, sampleCount, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
