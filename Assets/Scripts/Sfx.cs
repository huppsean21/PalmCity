using System;
using UnityEngine;

namespace PalmCity
{
    /// <summary>
    /// All sound effects, synthesised in code at startup so the game needs no audio files.
    /// </summary>
    public static class Sfx
    {
        const int Rate = 44100;

        public static AudioClip Engine, Skid, Horn, Wind, Ocean;          // loops
        public static AudioClip Step, Land, Door, Cheat, Blip, Crash, Splash, Shot;   // one-shots

        /// <summary>Counts footsteps played, so the automated test can check them.</summary>
        public static int StepsPlayed { get; private set; }

        public static bool Ready => s_source != null;

        static AudioSource s_source;
        static System.Random s_rng;

        public static void Init(GameObject host)
        {
            s_rng = new System.Random(7);

            s_source = host.AddComponent<AudioSource>();
            s_source.spatialBlend = 0f;
            s_source.playOnAwake = false;

            // ---- loops (whole numbers of cycles, so they repeat without a click) ----

            Engine = Tone("Engine", 0.5f, t =>
            {
                float saw = 2f * ((t * 60f) % 1f) - 1f;
                float body = 0.45f * saw + 0.30f * Sin(t, 120f) + 0.18f * Sin(t, 180f) + 0.10f * Sin(t, 240f);
                return body * (0.8f + 0.2f * Sin(t, 30f));     // lumpy idle
            }, lowpass: 0.35f);

            Horn = Tone("Horn", 0.5f, t =>
                0.5f * Mathf.Sign(Sin(t, 420f)) * 0.5f + 0.5f * Mathf.Sign(Sin(t, 528f)) * 0.5f, lowpass: 0.25f);

            Skid = NoiseLoop("Skid", 1f, lowpass: 0.55f, highpass: 0.2f, gain: 1.6f);
            Wind = NoiseLoop("Wind", 4f, lowpass: 0.015f, highpass: 0f, gain: 6f);
            Ocean = NoiseLoop("Ocean", 4f, lowpass: 0.08f, highpass: 0f, gain: 2.5f,
                envelope: t => 0.35f + 0.65f * Mathf.Pow(Mathf.Sin(Mathf.PI * t / 4f), 2f));

            // ---- one-shots ----

            Step = Tone("Step", 0.09f, t => Noise() * Mathf.Exp(-t * 45f), lowpass: 0.25f, gain: 2f);
            Land = Tone("Land", 0.16f, t => (0.8f * Sin(t, 70f) + 0.3f * Noise()) * Mathf.Exp(-t * 24f), lowpass: 0.3f);
            Door = Tone("Door", 0.22f, t => 0.8f * Sin(t, 110f) * Mathf.Exp(-t * 30f) + (t < 0.012f ? 0.7f * Noise() : 0f), lowpass: 0.5f);
            Blip = Tone("Blip", 0.12f, t => 0.5f * Sin(t, 880f) * Mathf.Exp(-t * 28f));
            Crash = Tone("Crash", 0.4f, t => (0.9f * Noise() + 0.5f * Sin(t, 60f)) * Mathf.Exp(-t * 11f), lowpass: 0.4f);
            Shot = Tone("Shot", 0.28f, t => (Noise() * Mathf.Exp(-t * 26f) + 0.6f * Sin(t, 95f) * Mathf.Exp(-t * 18f)) * (t < 0.004f ? 2f : 1f), lowpass: 0.6f, gain: 1.6f);
            Splash = Tone("Splash", 0.7f, t => Noise() * Mathf.Exp(-t * 5f) * Mathf.Min(1f, t * 40f), lowpass: 0.3f, gain: 1.5f);

            float[] notes = { 660f, 880f, 1320f };
            Cheat = Tone("Cheat", 0.48f, t =>
            {
                int i = Mathf.Min(2, (int)(t / 0.16f));
                float local = t - i * 0.16f;
                return (0.4f * Sin(t, notes[i]) + 0.12f * Sin(t, notes[i] * 3f)) * Mathf.Exp(-local * 9f);
            });
        }

        static float Sin(float t, float hz) => Mathf.Sin(2f * Mathf.PI * hz * t);
        static float Noise() => (float)(s_rng.NextDouble() * 2.0 - 1.0);

        static AudioClip ToClip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void Filter(float[] data, float lowpass, float highpass, float gain)
        {
            float low = 0f, slow = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float x = data[i];
                if (lowpass > 0f && lowpass < 1f)
                {
                    low += lowpass * (x - low);
                    x = low;
                }
                if (highpass > 0f)
                {
                    slow += highpass * 0.1f * (x - slow);
                    x -= slow;
                }
                data[i] = Mathf.Clamp(x * gain, -1f, 1f);
            }
        }

        static AudioClip Tone(string name, float seconds, Func<float, float> wave, float lowpass = 0f, float gain = 1f)
        {
            var data = new float[Mathf.CeilToInt(seconds * Rate)];
            for (int i = 0; i < data.Length; i++)
                data[i] = wave(i / (float)Rate);
            Filter(data, lowpass, 0f, gain);
            return ToClip(name, data);
        }

        static AudioClip NoiseLoop(string name, float seconds, float lowpass, float highpass, float gain,
            Func<float, float> envelope = null)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            int fade = n / 8;
            var raw = new float[n + fade];
            for (int i = 0; i < raw.Length; i++)
                raw[i] = Noise();
            Filter(raw, lowpass, highpass, gain);

            // blend the tail into the head so the loop point is inaudible
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float v = raw[i];
                if (i < fade)
                {
                    float k = i / (float)fade;
                    v = v * k + raw[n + i] * (1f - k);
                }
                if (envelope != null)
                    v *= envelope(i / (float)Rate);
                data[i] = v;
            }
            return ToClip(name, data);
        }

        /// <summary>Plays a sound that isn't tied to a place (menus, the player's own actions).</summary>
        public static void Play(AudioClip clip, float volume = 1f)
        {
            if (s_source != null && clip != null)
                s_source.PlayOneShot(clip, volume);
        }

        public static void PlayStep(float volume)
        {
            StepsPlayed++;
            Play(Step, volume);
        }

        /// <summary>Plays a sound at a position in the world, quieter with distance.</summary>
        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
        {
            if (clip != null)
                AudioSource.PlayClipAtPoint(clip, position, volume);
        }

        public static AudioSource AddLoop(GameObject host, AudioClip clip, bool inWorld, float volume)
        {
            var source = host.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.volume = volume;
            source.spatialBlend = inWorld ? 1f : 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 6f;
            source.maxDistance = 80f;
            source.dopplerLevel = 0.3f;
            return source;
        }
    }
}
