using System;
using System.Collections.Generic;
using LiarsDen.Core;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Small original procedural effects, with bounded voices and conservative gains.
    /// Public event cues select the sounds; cosmetics never change game timing or randomness.
    /// </summary>
    public sealed class Sfx : MonoBehaviour
    {
        const int Rate = 44100;
        const float EffectVolume = .55f, EffectPeak = .60f, ThunderVolume = .14f, ToyVolume = .36f, SocialVolume = .42f;
        AudioSource source, atmosphere, voice, toy;
        AudioSource[] effects, social;
        readonly float[] effectBusyUntil = new float[2];
        readonly float[] socialStarted = new float[2];
        readonly Dictionary<string, AudioClip> emoteClips = new Dictionary<string, AudioClip>();
        readonly float[] cueReadyAt = new float[(int)FxKind.End + 1];
        readonly Dictionary<FxKind, AudioClip> clips = new Dictionary<FxKind, AudioClip>();
        readonly Dictionary<FxKind, AudioClip> moonshineClips = new Dictionary<FxKind, AudioClip>();
        readonly Dictionary<FxKind, AudioClip> vocals = new Dictionary<FxKind, AudioClip>();
        AudioClip tap, bell, thunder;
        bool muted;
        int thunderVariation;
        float thunderReadyAt = -100, bellReadyAt = -100, voiceReadyAt = -100, tapReadyAt = -100, toyBusyUntil;

        public bool Muted
        {
            get => muted;
            set
            {
                muted = value;
                if (effects != null) foreach (var channel in effects) if (channel) channel.mute = value;
                if (atmosphere) atmosphere.mute = value;
                if (voice) voice.mute = value;
                if (toy) toy.mute = value;
                if (social != null) foreach (var channel in social) if (channel) channel.mute = value;
                if (value) StopSounds(); // Unmuting must not resume an old thunder roll or gag.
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
            source.volume = EffectVolume;
            var second = gameObject.AddComponent<AudioSource>();
            second.playOnAwake = false; second.spatialBlend = 0; second.mute = muted; second.volume = EffectVolume;
            effects = new[] { source, second };
            atmosphere = gameObject.AddComponent<AudioSource>();
            atmosphere.playOnAwake = false; atmosphere.spatialBlend = 0;
            atmosphere.priority = 240; atmosphere.mute = muted; atmosphere.volume = ThunderVolume;
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false; voice.spatialBlend = 0; voice.priority = 220;
            voice.mute = muted; voice.volume = .38f;
            toy = gameObject.AddComponent<AudioSource>();
            toy.playOnAwake = false; toy.spatialBlend = 0; toy.priority = 230;
            toy.mute = muted; toy.volume = ToyVolume;
            social = new AudioSource[2];
            for (int i = 0; i < social.Length; i++)
            {
                var channel = gameObject.AddComponent<AudioSource>();
                channel.playOnAwake = false; channel.spatialBlend = 0; channel.priority = 225;
                channel.mute = muted; channel.volume = SocialVolume;
                social[i] = channel;
            }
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
            atmosphere.clip = thunder;
            BuildMoonshine(rng);
            BuildVocals(rng);
            BuildEmotes(rng); // Last, so every earlier clip keeps its exact samples.
        }

        /// <summary>
        /// A short original sound for a public table emote, on its own two-voice channel so a reaction never
        /// cuts off a gameplay cue. A third emote at once only replaces a voice that has already been heard.
        /// </summary>
        public bool Emote(string id, int seat = 0)
        {
            if (Muted || !isActiveAndEnabled || social == null || id == null || !emoteClips.TryGetValue(id, out var clip)) return false;
            float now = Time.unscaledTime;
            int pick = -1;
            for (int i = 0; i < social.Length; i++) if (social[i] && !social[i].isPlaying) { pick = i; break; }
            if (pick < 0)
            {
                pick = socialStarted[0] <= socialStarted[1] ? 0 : 1;
                if (now - socialStarted[pick] < .35f) return false;
            }
            var channel = social[pick];
            // Stable seat colour, like the character gags; it never reads the game's RNG.
            int color = ((seat % 4) + 4) % 4;
            channel.pitch = color == 0 ? 1f : color == 1 ? 1.12f : color == 2 ? .88f : .95f;
            channel.clip = clip; channel.volume = SocialVolume; channel.Play();
            socialStarted[pick] = now;
            return true;
        }

        /// <summary>Silences only the two emote voices (Mute emotes, leaving a table); gameplay cues and music keep playing.</summary>
        public void StopEmotes()
        {
            if (social == null) return;
            foreach (var channel in social) if (channel) channel.Stop();
            socialStarted[0] = socialStarted[1] = 0;
        }
        public bool EmotePlaying
        {
            get { if (social != null) foreach (var channel in social) if (channel && channel.isPlaying) return true; return false; }
        }

        void BuildEmotes(System.Random rng)
        {
            emoteClips["laugh"] = Make("emote_laugh", rng, m => {          // "ha-ha-ha"
                m.Vocal(205, .085f, .17f, -25, 0, 720); m.Vocal(195, .085f, .16f, -25, .115f, 700);
                m.Vocal(180, .12f, .15f, -40, .23f, 660);
            });
            emoteClips["suspect"] = Make("emote_suspect", rng, m => {      // a doubtful "hmm?" that rises
                m.Vocal(120, .16f, .15f, 6, 0, 360); m.Vocal(132, .24f, .16f, 80, .17f, 430);
            });
            emoteClips["panic"] = Make("emote_panic", rng, m => {          // "uh-oh"
                m.Vocal(215, .12f, .17f, -8, 0, 560); m.Vocal(158, .26f, .17f, -30, .16f, 470);
            });
            emoteClips["gg"] = Make("emote_gg", rng, m => {                // two claps and a warm chime
                m.Noise(.05f, .32f, 0, 2600); m.Noise(.05f, .30f, .13f, 2600);
                m.Tone(784, .22f, Wave.Triangle, .08f, 0, .05f); m.Tone(1175, .34f, Wave.Triangle, .07f, 0, .17f);
            });
            emoteClips["taunt"] = Make("emote_taunt", rng, m => {          // finger snap, then a cheeky "mm-hm"
                m.Noise(.03f, .50f, 0, 7500); m.Tone(1800, .025f, Wave.Square, .035f);
                m.Vocal(138, .12f, .14f, 22, .14f, 400); m.Vocal(126, .18f, .14f, -14, .30f, 380);
            });
            emoteClips["cheers"] = Make("emote_cheers", rng, m => {        // two glasses clink
                m.Noise(.02f, .12f, 0, 9000); m.Tone(2637, .40f, Wave.Sine, .085f); m.Tone(3951, .26f, Wave.Sine, .035f);
                m.Noise(.02f, .10f, .15f, 9000); m.Tone(2794, .36f, Wave.Sine, .075f, 0, .15f); m.Tone(4186, .22f, Wave.Sine, .03f, 0, .15f);
            });
        }

        public void Play(FxKind kind, bool moonshine = false)
        {
            if (Muted || !isActiveAndEnabled) return;
            AudioClip clip = null;
            if (!(moonshine && moonshineClips.TryGetValue(kind, out clip)) && !clips.TryGetValue(kind, out clip)) return;
            int index = (int)kind;
            float now = Time.unscaledTime;
            if (now < cueReadyAt[index]) return;
            float cooldown = kind == FxKind.Spin ? 1f : kind == FxKind.Bang ? .95f : kind == FxKind.Deal ? .3f : .08f;
            if (TryEffect(clip, kind == FxKind.Bang ? .7f : 1f)) cueReadyAt[index] = now + cooldown;
        }

        public void Tap()
        {
            if (Muted || !isActiveAndEnabled || Time.unscaledTime < tapReadyAt) return;
            if (TryToy(tap, .7f)) tapReadyAt = Time.unscaledTime + .12f;
        }

        public void Bell()
        {
            if (Muted || !isActiveAndEnabled || Time.unscaledTime < bellReadyAt) return;
            if (TryToy(bell, .8f)) bellReadyAt = Time.unscaledTime + .8f;
        }

        bool TryToy(AudioClip clip, float gain)
        {
            if (!toy || !clip || toy.isPlaying || Time.unscaledTime < toyBusyUntil) return false;
            toy.clip = clip; toy.volume = ToyVolume * Mathf.Clamp01(gain); toy.Play();
            toyBusyUntil = Time.unscaledTime + clip.length + .025f;
            return true;
        }

        /// <summary>Optional room sounds yield without interrupting any gameplay or voice cue.</summary>
        public void StopToySounds()
        {
            if (toy) toy.Stop();
            toyBusyUntil = 0;
        }

        bool TryEffect(AudioClip clip, float gain)
        {
            if (!clip || effects == null) return false;
            float now = Time.unscaledTime;
            // A fixed two-voice pool bounds bursts, even if a UI or external caller repeats a cue.
            for (int i = 0; i < effects.Length; i++)
            {
                var channel = effects[i];
                if (!channel || now < effectBusyUntil[i] || channel.isPlaying) continue;
                channel.clip = clip; channel.volume = EffectVolume * Mathf.Clamp01(gain);
                channel.Play();
                effectBusyUntil[i] = now + clip.length + .025f;
                return true;
            }
            return false;
        }

        public void MoonshineSwig() => Play(FxKind.Spin, true);
        public void MoonshineCough() => Play(FxKind.Click, true);
        public void MoonshinePoof() => Play(FxKind.Bang, true);

        /// <summary>Short nonverbal cartoon reactions, selected from public cues only. No recorded or cloned voice.</summary>
        public void CharacterGag(FxKind publicCue, int seat = 0)
        {
            if (Muted || !isActiveAndEnabled || !voice || voice.isPlaying || Time.unscaledTime < voiceReadyAt) return;
            if (!vocals.TryGetValue(publicCue, out var clip)) return;
            // Stable seat color, entirely separate from the game's RNG and concealed cards.
            int color = ((seat % 4) + 4) % 4;
            voice.pitch = color == 0 ? 1f : color == 1 ? 1.13f : color == 2 ? .84f : .94f;
            voice.clip = clip; voice.Play();
            voiceReadyAt = Time.unscaledTime + 3f;
        }

        /// <summary>A soft, distant roll on its own channel, below the gameplay effects.</summary>
        public void DistantThunder(float strength = 1)
        {
            if (Muted || !isActiveAndEnabled || !atmosphere || !thunder || atmosphere.isPlaying || Time.unscaledTime < thunderReadyAt) return;
            if (float.IsNaN(strength) || float.IsInfinity(strength) || strength <= 0) return;
            atmosphere.pitch = .94f + (thunderVariation++ % 3) * .045f;
            atmosphere.volume = ThunderVolume * Mathf.Clamp01(strength);
            atmosphere.Play();
            thunderReadyAt = Time.unscaledTime + 12f;
        }

        void BuildMoonshine(System.Random rng)
        {
            moonshineClips[FxKind.Spin] = Make("moonshine_swig", rng, m => {
                m.Noise(.06f, .09f, .02f, 650); m.Tone(210, .09f, Wave.Sine, .09f, -100, .02f);
                for (int i = 0; i < 4; i++) {
                    float at = .45f + i * .18f;
                    m.Tone(155 + i * 13, .12f, Wave.Sine, .12f, -65, at);
                    m.Noise(.07f, .045f, at, 480);
                }
            });
            moonshineClips[FxKind.Click] = Make("moonshine_cough", rng, m => {
                m.Vocal(122, .15f, .17f, -20, .10f, 420);
                m.Noise(.14f, .12f, .10f, 1050);
                m.Vocal(112, .20f, .13f, -15, .31f, 390);
                m.Noise(.18f, .08f, .31f, 850);
            });
            moonshineClips[FxKind.Bang] = Make("moonshine_poof", rng, m => {
                m.Noise(.58f, .27f, .18f, 720);
                m.Tone(92, .30f, Wave.Sine, .12f, -48, .20f);
                m.Vocal(105, .18f, .13f, -25, .40f, 410);
            });
        }

        void BuildVocals(System.Random rng)
        {
            vocals[FxKind.Card] = Make("vocal_hmm", rng, m => m.Vocal(118, .25f, .18f, 14, 0, 330));
            vocals[FxKind.Call] = Make("vocal_hey", rng, m => m.Vocal(150, .28f, .18f, -24, 0, 570));
            vocals[FxKind.Lie] = Make("vocal_uh", rng, m => m.Vocal(134, .26f, .16f, -35, .05f, 440));
            vocals[FxKind.Truth] = Make("vocal_chuckle", rng, m => {
                m.Vocal(119, .11f, .15f, 9, 0, 470); m.Vocal(130, .15f, .13f, -17, .15f, 450);
            });
            vocals[FxKind.Click] = Make("vocal_relief", rng, m => {
                m.Vocal(145, .33f, .15f, -41, .08f, 370); m.Noise(.22f, .04f, .16f, 900);
            });
            vocals[FxKind.Bang] = Make("vocal_ghost", rng, m => m.Vocal(170, .38f, .13f, 44, .18f, 350));
            vocals[FxKind.End] = Make("vocal_gloat", rng, m => {
                m.Vocal(120, .13f, .16f, 18, 0, 430); m.Vocal(140, .22f, .17f, -10, .17f, 470);
            });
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

        void StopSounds()
        {
            if (effects != null) foreach (var channel in effects) if (channel) channel.Stop();
            if (atmosphere) atmosphere.Stop();
            if (voice) voice.Stop();
            if (social != null) foreach (var channel in social) if (channel) channel.Stop();
            StopToySounds();
            for (int i = 0; i < effectBusyUntil.Length; i++) effectBusyUntil[i] = 0;
        }

        void OnDisable() => StopSounds();

        void OnDestroy()
        {
            StopSounds();
            foreach (var clip in clips.Values) if (clip) Destroy(clip);
            foreach (var clip in moonshineClips.Values) if (clip) Destroy(clip);
            foreach (var clip in vocals.Values) if (clip) Destroy(clip);
            foreach (var clip in emoteClips.Values) if (clip) Destroy(clip);
            if (social != null) foreach (var channel in social) if (channel) Destroy(channel);
            if (bell) Destroy(bell);
            if (thunder) Destroy(thunder);
            if (effects != null) foreach (var channel in effects) if (channel) Destroy(channel);
            if (atmosphere) Destroy(atmosphere);
            if (voice) Destroy(voice);
            if (toy) Destroy(toy);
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

            // Formant-shaped harmonic pulse with a little breath: an original nonverbal cartoon voice.
            public void Vocal(float freq, float dur, float vol, float slide, float delay, float formant)
            {
                int n = Mathf.CeilToInt(dur * Rate);
                var s = new float[n];
                double phase = 0;
                float breath = 0;
                for (int i = 0; i < n; i++)
                {
                    float age = i / (float)Rate, t = i / (float)n;
                    float f = Mathf.Max(55, freq + slide * t) * (1 + .012f * Mathf.Sin(age * 43));
                    phase += f / Rate;
                    float value = 0, weights = 0;
                    for (int h = 1; h <= 12; h++)
                    {
                        float d1 = (h * f - formant) / 190, d2 = (h * f - 1250) / 330;
                        float weight = .08f / h + Mathf.Exp(-d1 * d1) + .28f * Mathf.Exp(-d2 * d2);
                        value += Mathf.Sin((float)(phase * h * Math.PI * 2)) * weight;
                        weights += weight;
                    }
                    breath += .16f * ((float)rng.NextDouble() * 2 - 1 - breath);
                    float envelope = Mathf.Sin(t * Mathf.PI) * Mathf.Min(1, age / .015f);
                    s[i] = (value / Mathf.Max(1, weights) + breath * .11f) * envelope * vol;
                }
                parts.Add((delay, s));
            }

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
                float peak = 0;
                for (int i = 0; i < len; i++) peak = Mathf.Max(peak, Mathf.Abs(mix[i]));
                float gain = peak > EffectPeak ? EffectPeak / peak : 1;
                int fade = Mathf.Min(len / 2, Mathf.CeilToInt(Rate * .003f));
                for (int i = 0; i < len; i++)
                {
                    float edge = fade > 0 ? Mathf.Min(1, Mathf.Min(i, len - 1 - i) / (float)fade) : 1;
                    mix[i] *= gain * edge;
                }
                return mix;
            }
        }
    }
}
