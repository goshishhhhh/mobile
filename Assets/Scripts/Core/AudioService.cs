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
        private AudioSource exploreMusicSource;
        private AudioSource catchMusicSource;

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
        private AudioClip riftTapClip;
        private AudioClip riftOpenClip;
        private AudioClip exploreMusicClip;
        private AudioClip catchMusicClip;

        private float lastTickTime;

        private void Awake()
        {
            sfxSource = CreateSource(loop: false);
            tickSource = CreateSource(loop: false);
            exploreMusicSource = CreateSource(loop: true);
            catchMusicSource = CreateSource(loop: true);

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
            riftTapClip = MakeRiftTap("RiftTap", 0.16f, 0.32f);
            riftOpenClip = MakeRiftOpen("RiftOpen", 0.56f, 0.38f);

            exploreMusicClip = MakeExploreMusic("ExploreMusic", 0.42f);
            catchMusicClip = MakeCatchMusic("CatchMusic", 0.40f);

            exploreMusicSource.clip = exploreMusicClip;
            exploreMusicSource.volume = 0.28f;
            exploreMusicSource.Play();

            catchMusicSource.clip = catchMusicClip;
            catchMusicSource.volume = 0f;
            catchMusicSource.Play();
        }

        private void Update()
        {
            if (exploreMusicSource == null || catchMusicSource == null)
            {
                return;
            }

            GameManager game = GameManager.Instance;
            bool catching = game != null && game.CurrentState == GameState.Catching;
            float nightFactor = game != null && game.Sky != null ? game.Sky.Current.NightFactor : 0.5f;
            float nightBoost = Mathf.Lerp(0.92f, 1.08f, nightFactor);

            float targetExplore = catching ? 0f : 0.28f * nightBoost;
            float targetCatch = catching ? 0.26f * nightBoost : 0f;
            float step = 0.45f * Time.unscaledDeltaTime;

            exploreMusicSource.volume = Mathf.MoveTowards(exploreMusicSource.volume, targetExplore, step);
            catchMusicSource.volume = Mathf.MoveTowards(catchMusicSource.volume, targetCatch, step);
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

        public void PlayRiftTap(int opened, int total)
        {
            if (riftTapClip == null || tickSource == null)
            {
                return;
            }

            int step = Mathf.Max(0, opened - 1);
            tickSource.pitch = Mathf.Pow(1.14f, step);
            tickSource.PlayOneShot(riftTapClip);
        }

        public void PlayRiftOpen() => PlayOneShot(riftOpenClip);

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

        private AudioClip MakeExploreMusic(string name, float volume)
        {
            const float bpm = 92f;
            const int steps = 64;
            float stepDuration = 30f / bpm;

            int[] chordRoots = { 38, 34, 41, 36, 43, 38, 45, 38 };
            int[,] arpNotes =
            {
                { 50, 53, 57, 62 },
                { 46, 50, 53, 58 },
                { 53, 57, 60, 65 },
                { 48, 52, 55, 60 },
                { 55, 58, 62, 67 },
                { 50, 53, 57, 62 },
                { 57, 61, 64, 69 },
                { 50, 53, 57, 62 }
            };

            int[] melody =
            {
                69,  0, 74,  0, 77, 76, 74,  0,
                70,  0, 74,  0, 77,  0, 74,  0,
                72,  0, 77,  0, 81, 79, 77,  0,
                76,  0, 72, 74, 76,  0, 72,  0,
                74,  0, 79,  0, 77, 76, 74,  0,
                69, 74, 77,  0, 76, 74, 72,  0,
                73,  0, 76,  0, 81, 79, 76,  0,
                74,  0,  0, 69, 74,  0,  0,  0
            };

            return SynthesizeTrack(name, steps, stepDuration, chordRoots, arpNotes, melody, withPercussion: false, volume);
        }

        private AudioClip MakeCatchMusic(string name, float volume)
        {
            const float bpm = 116f;
            const int steps = 64;
            float stepDuration = 30f / bpm;

            int[] chordRoots = { 38, 38, 34, 36, 43, 38, 45, 38 };
            int[,] arpNotes =
            {
                { 50, 57, 62, 57 },
                { 50, 57, 65, 57 },
                { 46, 53, 58, 62 },
                { 48, 55, 60, 64 },
                { 55, 62, 67, 62 },
                { 50, 57, 62, 65 },
                { 57, 64, 69, 64 },
                { 50, 57, 62, 57 }
            };

            int[] melody =
            {
                74,  0, 77, 81,  0, 79, 77, 76,
                74, 77, 81,  0, 86,  0, 81,  0,
                70,  0, 74, 77,  0, 76, 74, 72,
                72,  0, 76, 79,  0, 77, 76, 74,
                79,  0, 77, 74,  0, 79, 82, 81,
                77,  0, 74, 76, 77,  0, 74,  0,
                76, 79, 81,  0, 79, 76, 73,  0,
                74,  0, 81,  0, 74,  0,  0,  0
            };

            return SynthesizeTrack(name, steps, stepDuration, chordRoots, arpNotes, melody, withPercussion: true, volume);
        }

        private AudioClip SynthesizeTrack(
            string name,
            int steps,
            float stepDuration,
            int[] chordRoots,
            int[,] arpNotes,
            int[] melody,
            bool withPercussion,
            float volume)
        {
            int samplesPerStep = Mathf.Max(256, Mathf.RoundToInt(SampleRate * stepDuration));
            int totalSamples = steps * samplesPerStep;
            var samples = new float[totalSamples];

            float bassPhase = 0f;
            float arpPhase = 0f;
            float leadPhase = 0f;
            float leadSubPhase = 0f;
            float lpState = 0f;
            float hatLp = 0f;
            uint noiseState = 0x7F4A7C15u;

            for (int step = 0; step < steps; step++)
            {
                int bar = step / 8;
                int stepInBar = step % 8;

                int bassMidi = chordRoots[bar];
                if (withPercussion && (stepInBar % 2 == 1))
                {
                    bassMidi += 12;
                }

                float bassHz = MidiToHz(bassMidi);
                int arpMidi = arpNotes[bar, step % 4];
                float arpHz = MidiToHz(arpMidi);

                int melMidi = melody[step];
                float leadHz = melMidi > 0 ? MidiToHz(melMidi) : 0f;

                for (int s = 0; s < samplesPerStep; s++)
                {
                    float t = (float)s / samplesPerStep;
                    int idx = step * samplesPerStep + s;

                    bassPhase += bassHz / SampleRate;
                    bassPhase -= Mathf.Floor(bassPhase);
                    float bassEnv;
                    if (withPercussion)
                    {
                        bassEnv = Mathf.Clamp01(t / 0.04f) * Mathf.Pow(1f - t, 1.1f);
                    }
                    else
                    {
                        float sustainT = ((stepInBar % 4) + t) * 0.25f;
                        bassEnv = Mathf.Clamp01(sustainT / 0.04f) * Mathf.Pow(1f - sustainT, 0.55f);
                    }

                    float bassSample = (TriangleAt(bassPhase) * 0.8f + Mathf.Sin(bassPhase * 2f * Mathf.PI) * 0.2f) * bassEnv * 0.42f;

                    arpPhase += arpHz / SampleRate;
                    arpPhase -= Mathf.Floor(arpPhase);
                    float arpEnv = Mathf.Clamp01(t / 0.06f) * Mathf.Pow(1f - t, 1.35f);
                    float arpWave = PulseAt(arpPhase, 0.25f) * 0.65f + TriangleAt(arpPhase) * 0.35f;
                    float arpSample = arpWave * arpEnv * 0.16f;

                    float leadSample = 0f;
                    if (leadHz > 0f)
                    {
                        leadPhase += leadHz / SampleRate;
                        leadPhase -= Mathf.Floor(leadPhase);
                        leadSubPhase += (leadHz * 2f) / SampleRate;
                        leadSubPhase -= Mathf.Floor(leadSubPhase);

                        float attack = Mathf.Clamp01(t / 0.04f);
                        float decay = Mathf.Pow(1f - t * 0.72f, 1.1f);
                        float chime = TriangleAt(leadPhase) * 0.75f + TriangleAt(leadSubPhase) * 0.25f;
                        leadSample = chime * attack * decay * 0.38f;
                    }

                    float percSample = 0f;
                    if (withPercussion && step % 2 == 1)
                    {
                        float hatEnv = Mathf.Pow(Mathf.Max(0f, 1f - t * 3.5f), 2.2f);
                        float n = NextNoise(ref noiseState);
                        float hp = n - hatLp;
                        hatLp = Mathf.Lerp(hatLp, n, 0.35f);
                        percSample = hp * hatEnv * 0.08f;
                    }

                    float mix = bassSample + arpSample + leadSample + percSample;
                    lpState = Mathf.Lerp(lpState, mix, withPercussion ? 0.52f : 0.42f);
                    samples[idx] = Mathf.Clamp(lpState * volume, -0.92f, 0.92f);
                }
            }

            int delaySamples = samplesPerStep * 3;
            var echoed = new float[totalSamples];
            for (int i = 0; i < totalSamples; i++)
            {
                int prev = i - delaySamples;
                if (prev < 0)
                {
                    prev += totalSamples;
                }

                echoed[i] = Mathf.Clamp(samples[i] + samples[prev] * 0.22f, -0.92f, 0.92f);
            }

            return RegisterClip(name, echoed);
        }

        private AudioClip MakeRiftTap(string name, float duration, float volume)
        {
            int count = Mathf.Max(64, Mathf.CeilToInt(SampleRate * duration));
            var samples = new float[count];
            float p1 = 0f;
            float p2 = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float hz1 = Mathf.Lerp(587.33f, 880f, t);
                float hz2 = Mathf.Lerp(880f, 1318.51f, t);
                p1 += hz1 / SampleRate;
                p1 -= Mathf.Floor(p1);
                p2 += hz2 / SampleRate;
                p2 -= Mathf.Floor(p2);

                float env = Mathf.Clamp01(t / 0.05f) * Mathf.Pow(1f - t, 1.5f);
                float mix = TriangleAt(p1) * 0.65f + TriangleAt(p2) * 0.35f;
                samples[i] = mix * env * volume;
            }

            return RegisterClip(name, samples);
        }

        private AudioClip MakeRiftOpen(string name, float duration, float volume)
        {
            int count = Mathf.Max(64, Mathf.CeilToInt(SampleRate * duration));
            var samples = new float[count];
            float[] notes = { 587.33f, 698.46f, 880f, 1046.5f, 1174.66f };
            float arpPhase = 0f;
            float subPhase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float scaled = t * notes.Length;
                int index = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(scaled));
                float localT = scaled - index;

                arpPhase += notes[index] / SampleRate;
                arpPhase -= Mathf.Floor(arpPhase);
                float subHz = Mathf.Lerp(146.83f, 293.66f, t);
                subPhase += subHz / SampleRate;
                subPhase -= Mathf.Floor(subPhase);

                float subEnv = Mathf.Clamp01(t / 0.08f) * Mathf.Pow(1f - t, 1.2f);
                float noteEnv = Mathf.Clamp01(localT / 0.06f) * Mathf.Pow(1f - localT, 0.85f);
                float tailEnv = Mathf.Clamp01((1f - t) / 0.16f);

                float sub = TriangleAt(subPhase) * subEnv * 0.55f;
                float chime = SampleWave(arpPhase, WaveKind.Triangle) * noteEnv * tailEnv * 0.70f;
                samples[i] = Mathf.Clamp((sub + chime) * volume, -0.9f, 0.9f);
            }

            return RegisterClip(name, samples);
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

        private AudioClip RegisterClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            generatedClips.Add(clip);
            return clip;
        }

        private static float MidiToHz(int midi)
        {
            return 440f * Mathf.Pow(2f, (midi - 69) / 12f);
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

        private static float PulseAt(float cycles, float duty)
        {
            float p = cycles - Mathf.Floor(cycles);
            return p < duty ? 0.7f : -0.7f;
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
