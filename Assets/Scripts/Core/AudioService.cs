using System.Collections.Generic;
using UnityEngine;

namespace Mothlight.Core
{
    public class AudioService : MonoBehaviour
    {
        private const int SampleRate = 22050;

        private readonly List<AudioClip> generatedClips = new();
        private AudioSource sfxSource;
        private AudioSource tickSource;
        private AudioSource ambientSource;

        private AudioClip clickClip;
        private AudioClip lureClip;
        private AudioClip runeStartClip;
        private AudioClip runeTickClip;
        private AudioClip successClip;
        private AudioClip missClip;
        private AudioClip escapeClip;
        private AudioClip webClip;
        private AudioClip explodeClip;
        private AudioClip vulnerableClip;
        private AudioClip stepClip;
        private AudioClip ambientClip;

        private float lastTickTime;

        private void Awake()
        {
            sfxSource = CreateSource(loop: false);
            tickSource = CreateSource(loop: false);
            ambientSource = CreateSource(loop: true);

            clickClip = MakeSweep("Click", 520f, 740f, 0.042f, 0.22f, WaveKind.Triangle);
            lureClip = MakeArpeggio("LanternLure", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.42f, 0.34f, WaveKind.Triangle);
            runeStartClip = MakeSweep("RuneStart", 440f, 660f, 0.065f, 0.20f, WaveKind.Triangle);
            runeTickClip = MakeSweep("RuneTick", 660f, 680f, 0.024f, 0.11f, WaveKind.Triangle);
            successClip = MakeArpeggio("CatchSuccess", new[] { 659.25f, 830.61f, 987.77f, 1318.51f }, 0.48f, 0.36f, WaveKind.SoftSquare);
            missClip = MakeArpeggio("CatchMiss", new[] { 330f, 215f }, 0.22f, 0.28f, WaveKind.SoftSquare);
            escapeClip = MakeSweep("Escape", 480f, 165f, 0.34f, 0.30f, WaveKind.Triangle);
            webClip = MakeWeb("Web", 0.085f, 0.22f);
            explodeClip = MakeExplosion("Explode", 0.42f, 0.40f);
            vulnerableClip = MakeArpeggio("Vulnerable", new[] { 660f, 990f }, 0.15f, 0.25f, WaveKind.Triangle);
            stepClip = MakeSweep("ChainStep", 523.25f, 783.99f, 0.18f, 0.30f, WaveKind.Triangle);
            ambientClip = MakeAmbientLoop("NocturnalAmbient", 4.0f, 0.09f);

            ambientSource.clip = ambientClip;
            ambientSource.volume = 0.06f;
            ambientSource.Play();
        }

        private void Update()
        {
            if (ambientSource == null)
            {
                return;
            }

            GameManager game = GameManager.Instance;
            float nightFactor = game != null && game.Sky != null ? game.Sky.Current.NightFactor : 0.5f;
            float target = Mathf.Lerp(0.05f, 0.11f, nightFactor);
            if (game != null && game.CurrentState == GameState.Catching)
            {
                target *= 0.7f;
            }

            ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, target, 0.15f * Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            foreach (AudioClip clip in generatedClips)
            {
                if (clip != null)
                {
                    Destroy(clip);
                }
            }

            generatedClips.Clear();
        }

        public void PlayClick() => PlayOneShot(clickClip);

        public void PlayLanternLure() => PlayOneShot(lureClip);

        public void PlayRuneStart() => PlayOneShot(runeStartClip);

        public void PlayRuneTick(float progress)
        {
            if (runeTickClip == null || tickSource == null)
            {
                return;
            }

            if (Time.unscaledTime - lastTickTime < 0.09f)
            {
                return;
            }

            lastTickTime = Time.unscaledTime;
            tickSource.pitch = Mathf.Lerp(0.92f, 1.32f, Mathf.Clamp01(progress));
            tickSource.PlayOneShot(runeTickClip);
        }

        public void PlayCatchSuccess() => PlayOneShot(successClip);

        public void PlayCatchMiss() => PlayOneShot(missClip);

        public void PlayEscape() => PlayOneShot(escapeClip);

        public void PlayWeb() => PlayOneShot(webClip);

        public void PlayExplode() => PlayOneShot(explodeClip);

        public void PlayVulnerable() => PlayOneShot(vulnerableClip);

        public void PlayChainStep(int step)
        {
            if (stepClip == null || tickSource == null)
            {
                return;
            }

            tickSource.pitch = Mathf.Pow(1.12f, Mathf.Clamp(step - 1, 0, 6));
            tickSource.PlayOneShot(stepClip);
        }

        private void PlayOneShot(AudioClip clip)
        {
            if (clip != null && sfxSource != null)
            {
                sfxSource.PlayOneShot(clip);
            }
        }

        private AudioSource CreateSource(bool loop)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }

        private enum WaveKind
        {
            Triangle,
            SoftSquare
        }

        private AudioClip MakeSweep(string name, float startHz, float endHz, float duration, float volume, WaveKind kind)
        {
            int count = Mathf.Max(64, Mathf.CeilToInt(SampleRate * duration));
            var samples = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float hz = Mathf.Lerp(startHz, endHz, t);
                phase += hz / SampleRate;
                phase -= Mathf.Floor(phase);

                float attack = Mathf.Clamp01(t / 0.08f);
                float decay = Mathf.Pow(1f - t, 1.4f);
                samples[i] = SampleWave(phase, kind) * attack * decay * volume;
            }

            return RegisterClip(name, samples);
        }

        private AudioClip MakeArpeggio(string name, float[] notes, float duration, float volume, WaveKind kind)
        {
            int count = Mathf.Max(64, Mathf.CeilToInt(SampleRate * duration));
            var samples = new float[count];
            float phase = 0f;
            int noteCount = notes.Length;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float scaled = t * noteCount;
                int index = Mathf.Min(noteCount - 1, Mathf.FloorToInt(scaled));
                float localT = scaled - index;

                phase += notes[index] / SampleRate;
                phase -= Mathf.Floor(phase);

                float attack = Mathf.Clamp01(localT / 0.08f);
                float noteEnv = attack * Mathf.Pow(1f - localT, 0.9f);
                float tailEnv = Mathf.Clamp01((1f - t) / 0.12f);
                samples[i] = SampleWave(phase, kind) * noteEnv * tailEnv * volume;
            }

            return RegisterClip(name, samples);
        }

        private AudioClip MakeWeb(string name, float duration, float volume)
        {
            int count = Mathf.Max(64, Mathf.CeilToInt(SampleRate * duration));
            var samples = new float[count];
            float phase = 0f;
            float lp = 0f;
            uint noiseState = 0x51A7F3u;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float hz = Mathf.Lerp(880f, 410f, t);
                phase += hz / SampleRate;
                phase -= Mathf.Floor(phase);

                float white = NextNoise(ref noiseState);
                lp = Mathf.Lerp(lp, white, 0.25f);

                float env = Mathf.Clamp01(t / 0.06f) * Mathf.Pow(1f - t, 1.8f);
                float mixed = SampleWave(phase, WaveKind.Triangle) * 0.65f + lp * 0.35f;
                samples[i] = mixed * env * volume;
            }

            return RegisterClip(name, samples);
        }

        private AudioClip MakeExplosion(string name, float duration, float volume)
        {
            int count = Mathf.Max(64, Mathf.CeilToInt(SampleRate * duration));
            var samples = new float[count];
            float phase = 0f;
            float lp = 0f;
            uint noiseState = 0x9E3779B9u;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float hz = Mathf.Lerp(155f, 45f, Mathf.Sqrt(t));
                phase += hz / SampleRate;
                phase -= Mathf.Floor(phase);

                float white = NextNoise(ref noiseState);
                lp = Mathf.Lerp(lp, white, 0.12f);

                float attack = Mathf.Clamp01(t / 0.03f);
                float decay = Mathf.Pow(1f - t, 1.9f);
                float mixed = SampleWave(phase, WaveKind.Triangle) * 0.55f + lp * 0.75f;
                samples[i] = Mathf.Clamp(mixed * attack * decay * volume, -0.9f, 0.9f);
            }

            return RegisterClip(name, samples);
        }

        private AudioClip MakeAmbientLoop(string name, float duration, float volume)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            var samples = new float[count];

            // Integer cycles over duration keep the loop boundary seamless
            float f1 = Mathf.Round(110f * duration) / duration;
            float f2 = Mathf.Round(165f * duration) / duration;
            float f3 = Mathf.Round(220f * duration) / duration;
            float lfoHz = 1f / duration;

            for (int i = 0; i < count; i++)
            {
                float sec = (float)i / SampleRate;
                float w1 = TriangleAt(sec * f1);
                float w2 = TriangleAt(sec * f2) * 0.55f;
                float w3 = TriangleAt(sec * f3) * 0.30f;
                float lfo = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * lfoHz * sec);
                samples[i] = (w1 + w2 + w3) * 0.52f * lfo * volume;
            }

            return RegisterClip(name, samples);
        }

        private AudioClip RegisterClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            generatedClips.Add(clip);
            return clip;
        }

        private static float SampleWave(float phase, WaveKind kind)
        {
            float tri = 1f - 4f * Mathf.Abs(phase - 0.5f);
            if (kind == WaveKind.Triangle)
            {
                return tri;
            }

            float sq = phase < 0.5f ? 0.75f : -0.75f;
            return tri * 0.55f + sq * 0.45f;
        }

        private static float TriangleAt(float cycles)
        {
            float p = cycles - Mathf.Floor(cycles);
            return 1f - 4f * Mathf.Abs(p - 0.5f);
        }

        private static float NextNoise(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state / (float)uint.MaxValue) * 2f - 1f;
        }
    }
}
