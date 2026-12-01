using System;
using System.Collections.Generic;
using LiarsDen.Core;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Placeholder sound effects synthesized at startup, matching the web prototype's ui.js <c>sfx()</c>
    /// recipes (oscillator tones and filtered noise). Swap for real SFX in step 5.
    /// </summary>
    public sealed class Sfx : MonoBehaviour
    {
        const int Rate = 44100;
        AudioSource source, atmosphere;
        readonly Dictionary<FxKind, AudioClip> clips = new Dictionary<FxKind, AudioClip>();
        AudioClip tap, bell, thunder;
        bool muted;
        int thunderVariation;

        public bool Muted
        {
            get => muted;
            set
            {
                muted = value;
                if (source) source.mute = value;
                if (atmosphere) atmosphere.mute = value;
                var music = GetComponent<AdaptiveMusic>();
                if (music) music.SetMuted(value);
            }
        }

        void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.mute = muted;
            atmosphere = gameObject.AddComponent<AudioSource>();
            atmosphere.playOnAwake = false; atmosphere.spatialBlend = 0;
            atmosphere.priority = 240; atmosphere.mute = muted;
            var rng = new System.Random(7);

            clips[FxKind.Card] = Make("card", rng, m => m.Noise(.07f, .25f, 0, 3000));
            clips[FxKind.Deal] = Make("deal", rng, m => { for (int i = 0; i < 5; i++) m.Noise(.05f, .18f, i * .07f, 3000); });
            clips[FxKind.Bid] = Make("bid", rng, m => { m.Tone(523, .09f, Wave.Triangle, .1f); m.Tone(784, .12f, Wave.Triangle, .1f, 0, .08f); });
            clips[FxKind.Call] = Make("call", rng, m => { m.Tone(330, .3f, Wave.Saw, .09f, -180); m.Tone(247, .3f, Wave.Square, .05f, -120, .05f); });
            clips[FxKind.Spin] = Make("spin", rng, m => { for (int i = 0; i < 9; i++) m.Noise(.025f, .35f, i * .09f, 6000); });
            clips[FxKind.Click] = Make("click", rng, m => { m.Noise(.03f, .6f, 0, 8000); m.Tone(1900, .03f, Wave.Square, .05f); });
            clips[FxKind.Bang] = Make("bang", rng, m =>
            {
                m.Noise(.9f, 1f, 0, 1600);
                m.Tone(110, .5f, Wave.Sine, .5f, -70);
                m.Tone(523, .1f, Wave.Square, .06f, 0, .25f);
                m.Tone(659, .1f, Wave.Square, .06f, 0, .35f);
            });
            clips[FxKind.Lie] = Make("lie", rng, m => { m.Tone(392, .12f, Wave.Square, .07f); m.Tone(311, .25f, Wave.Square, .07f, 0, .12f); });
            clips[FxKind.Truth] = Make("truth", rng, m =>
            {
                m.Tone(523, .1f, Wave.Triangle, .1f);
                m.Tone(659, .1f, Wave.Triangle, .1f, 0, .1f);
                m.Tone(784, .2f, Wave.Triangle, .1f, 0, .2f);
            });
            clips[FxKind.End] = Make("end", rng, m =>
            {
                float[] f = { 523, 659, 784, 1047 };
                for (int i = 0; i < f.Length; i++) m.Tone(f[i], .18f, Wave.Triangle, .11f, 0, i * .12f);
            });
            tap = clips[FxKind.Card];
            bell = Make("service_bell", rng, m => {
                m.Tone(1318.5f, .65f, Wave.Sine, .12f);
                m.Tone(2637f, .38f, Wave.Sine, .04f);
                m.Tone(3550f, .22f, Wave.Sine, .015f);
            });
            thunder = MakeThunder();
        }

        public void Play(FxKind kind)
        {
            if (Muted || !source) return;
            if (clips.TryGetValue(kind, out var clip)) source.PlayOneShot(clip);
        }

        public void Tap()
        {
            if (!Muted && source) source.PlayOneShot(tap, 0.7f);
        }

        public void Bell()
        {
            if (!Muted && source) source.PlayOneShot(bell);
        }

        /// <summary>A soft, distant roll on its own channel, below the gameplay effects.</summary>
        public void DistantThunder(float strength = 1)
        {
            if (Muted || !atmosphere || !thunder) return;
            atmosphere.pitch = .94f + (thunderVariation++ % 3) * .045f;
            atmosphere.PlayOneShot(thunder, Mathf.Clamp01(strength) * .62f);
        }

        static AudioClip MakeThunder()
        {
            const float duration = 6.8f;
            var samples = new float[Mathf.CeilToInt(duration * Rate)];
            var rng = new System.Random(1707);
            float body = 0, low = 0;
            float bodyFilter = 1 - Mathf.Exp(-2 * Mathf.PI * 320 / Rate);
            float lowFilter = 1 - Mathf.Exp(-2 * Mathf.PI * 48 / Rate);
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate, noise = (float)rng.NextDouble() * 2 - 1;
                body += bodyFilter * (noise - body); low += lowFilter * (noise - low);
                float attack = Mathf.SmoothStep(0, 1, t / .7f);
                float decay = Mathf.Pow(1 - t / duration, 1.55f);
                float rolling = .65f + .23f * Mathf.Sin(t * 1.7f) + .12f * Mathf.Sin(t * 4.1f + .8f);
                samples[i] = (body * .68f + low * 1.55f) * attack * decay * rolling;
            }
            var clip = AudioClip.Create("ambience_distant_thunder", samples.Length, 1, Rate, false);
            clip.SetData(samples, 0); return clip;
        }

        void OnDestroy()
        {
            foreach (var clip in clips.Values) if (clip) Destroy(clip);
            if (bell) Destroy(bell);
            if (thunder) Destroy(thunder);
            if (source) { source.Stop(); Destroy(source); }
            if (atmosphere) { atmosphere.Stop(); Destroy(atmosphere); }
        }

        // ---------- tiny synth ----------

        enum Wave { Sine, Triangle, Square, Saw }

        static AudioClip Make(string name, System.Random rng, Action<Mixer> recipe)
        {
            var m = new Mixer(rng);
            recipe(m);
            var data = m.Render();
            var clip = AudioClip.Create("sfx_" + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        sealed class Mixer
        {
            readonly System.Random rng;
            readonly List<(float start, float[] samples)> parts = new List<(float, float[])>();

            public Mixer(System.Random rng) => this.rng = rng;

            /// <summary>Oscillator with an exponential gain decay and optional exponential pitch slide (Web Audio semantics).</summary>
            public void Tone(float freq, float dur, Wave wave, float vol, float slide = 0, float delay = 0)
            {
                int n = Mathf.CeilToInt(dur * Rate);
                var s = new float[n];
                float end = Mathf.Max(30f, freq + slide);
                double phase = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)n;
                    float f = slide != 0 ? freq * Mathf.Pow(end / freq, t) : freq;
                    phase += f / Rate;
                    float x = (float)(phase - Math.Floor(phase));
                    float v;
                    switch (wave)
                    {
                        case Wave.Sine: v = Mathf.Sin(x * Mathf.PI * 2f); break;
                        case Wave.Triangle: v = 1f - 4f * Mathf.Abs(x - 0.5f); break;
                        case Wave.Square: v = x < 0.5f ? 1f : -1f; break;
                        default: v = 2f * x - 1f; break;
                    }
                    float gain = vol * Mathf.Pow(0.0001f / vol, t);
                    s[i] = v * gain;
                }
                parts.Add((delay, s));
            }

            /// <summary>Decaying white noise through a one-pole low-pass.</summary>
            public void Noise(float dur, float vol, float delay, float lowpass)
            {
                int n = Mathf.CeilToInt(dur * Rate);
                var s = new float[n];
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * lowpass / Rate), y = 0;
                for (int i = 0; i < n; i++)
                {
                    float env = 1f - i / (float)n;
                    float x = ((float)rng.NextDouble() * 2f - 1f) * env * env;
                    y += a * (x - y);
                    s[i] = y * vol;
                }
                parts.Add((delay, s));
            }

            public float[] Render()
            {
                int len = 1;
                foreach (var p in parts) len = Mathf.Max(len, Mathf.CeilToInt(p.start * Rate) + p.samples.Length);
                var mix = new float[len];
                foreach (var p in parts)
                {
                    int o = Mathf.CeilToInt(p.start * Rate);
                    for (int i = 0; i < p.samples.Length; i++) mix[o + i] += p.samples[i];
                }
                for (int i = 0; i < len; i++) mix[i] = Mathf.Clamp(mix[i], -1f, 1f);
                return mix;
            }
        }
    }
}
