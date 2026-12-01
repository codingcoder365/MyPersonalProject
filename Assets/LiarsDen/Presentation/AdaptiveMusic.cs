using LiarsDen.Core;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Whole generated arrangements crossfade on two decks; they are never treated as synchronized stems.
    /// The original offline-rendered three-stem score remains a fallback when no generated clips exist.
    /// Attach beside Sfx so the existing sound toggle controls the whole room.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AdaptiveMusic : MonoBehaviour
    {
        const string ResourceRoot = "Audio/Music/";
        const float SpinBed = .12f;
        readonly MusicReactionState reactions = new MusicReactionState();

        // Only the selected architecture allocates sources or loads its long audio clips.
        AudioSource[] decks;
        AudioClip[] themes;
        AudioSource room, pulse, edge, answer;
        AudioClip relief, bust, pendingAnswer, currentClip;
        bool generated, muted, jukeboxEnabled = true, quiet = true, started, hasView;
        bool transitioning, finishingEarly;
        MusicTheme wantedTheme = MusicTheme.Menu;
        int activeDeck, incomingDeck = -1, lastScene = -1;
        SceneKind lastKind;
        PullStage lastStage;
        float answerAt, duckUntil, transitionStartedAt, transitionDuration, incomingStartWeight;
        float duck = 1f, generatedLevel;

        public float Tension { get; private set; }
        public bool Suspense { get; private set; }
        public bool JukeboxEnabled => jukeboxEnabled;
        public bool Muted => muted;
        public bool UsesGeneratedScore => generated;
        /// <summary>The incoming theme during a crossfade, otherwise the current theme.</summary>
        public string CurrentTheme => generated ? (currentClip ? currentClip.name : string.Empty) : "Procedural";
        public bool IsTransitioning => transitioning;
        public MusicTheme RequestedTheme => wantedTheme;
        public MusicContext Context => reactions.Context;
        public bool IsReady => generated ? Loaded(Resolve(wantedTheme)) : Loaded(room) && Loaded(pulse) && Loaded(edge);

        void Awake()
        {
            var sfx = GetComponent<Sfx>();
            muted = sfx && sfx.Muted;
            jukeboxEnabled = PlayerPrefs.GetInt("racket.jukebox", 1) != 0;
            themes = new[] { Load("Suno/Racket_CheapSuits"), Load("Suno/Racket_AfterHours"), Load("Suno/Racket_HeldBreath"), Load("Suno/Racket_LastCall") };
            generated = themes[0] || themes[1] || themes[2] || themes[3];
            if (generated)
                decks = new[] { MakeSource(null, true), MakeSource(null, true) };
            else
            {
                room = MakeSource("Racket_Room", true);
                pulse = MakeSource("Racket_Pulse", true);
                edge = MakeSource("Racket_Edge", true);
            }
            answer = MakeSource(null, false);
            relief = Load("Racket_Relief");
            bust = Load("Racket_Bust");
            ApplyMute();
        }

        AudioSource MakeSource(string resource, bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0;
            source.priority = loop ? 230 : 215;
            source.volume = 0;
            source.clip = resource == null ? null : Load(resource);
            return source;
        }

        static AudioClip Load(string name)
        {
            var clip = Resources.Load<AudioClip>(ResourceRoot + name);
            if (clip && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            return clip;
        }

        static bool Loaded(AudioClip clip) => clip && clip.loadState == AudioDataLoadState.Loaded;
        static bool Loaded(AudioSource source) => source && Loaded(source.clip);

        AudioClip Resolve(MusicTheme theme)
        {
            if (themes == null) return null;
            if (themes[(int)theme]) return themes[(int)theme];
            if (theme == MusicTheme.LastCall && themes[(int)MusicTheme.HeldBreath]) return themes[(int)MusicTheme.HeldBreath];
            // A partially installed soundtrack stays usable without mixing unrelated fallback stems into it.
            if (themes[(int)MusicTheme.AfterHours]) return themes[(int)MusicTheme.AfterHours];
            if (themes[(int)MusicTheme.Menu]) return themes[(int)MusicTheme.Menu];
            return themes[(int)MusicTheme.HeldBreath] ? themes[(int)MusicTheme.HeldBreath] : themes[(int)MusicTheme.LastCall];
        }

        /// <summary>Null is menu/lobby. Only public stakes and scenes are read; no view/hand reference is retained.</summary>
        public void Apply(GameView view)
        {
            quiet = view == null || view.Over;
            Tension = PublicStakes.Danger(view);
            Suspense = PublicStakes.HoldingBreath(view);
            reactions.Observe(view, Tension, Time.unscaledTimeAsDouble);
            wantedTheme = reactions.Theme;

            if (view == null)
            {
                hasView = false;
                lastScene = -1;
                pendingAnswer = null;
                duckUntil = 0;
                if (answer) answer.Stop();
                return;
            }
            var scene = view.Scene;
            if (scene != null)
            {
                // Late joins/reconnects to a result must not replay a celebratory cue.
                if (hasView && scene.Kind == SceneKind.Pull && scene.Stage == PullStage.Result &&
                    (scene.Id != lastScene || lastKind != SceneKind.Pull || lastStage != PullStage.Result))
                {
                    pendingAnswer = !muted && jukeboxEnabled && isActiveAndEnabled ? (scene.Dead ? bust : relief) : null;
                    answerAt = Time.unscaledTime + (scene.Dead ? .82f : .32f);
                    duckUntil = Time.unscaledTime + (scene.Dead ? 2.1f : 1.65f);
                }
                lastScene = scene.Id;
                lastKind = scene.Kind;
                lastStage = scene.Stage;
            }
            if (Suspense)
            {
                pendingAnswer = null;
                if (answer) answer.Stop();
            }
            hasView = true;
        }

        /// <summary>The master sound setting never restarts a musical phrase.</summary>
        public void SetMuted(bool value)
        {
            muted = value;
            if (value)
            {
                pendingAnswer = null;
                if (answer) answer.Stop();
            }
            ApplyMute();
        }

        /// <summary>The physical jukebox controls music alone, independently of the master sound setting.</summary>
        public void SetJukeboxEnabled(bool value)
        {
            if (jukeboxEnabled == value) return;
            jukeboxEnabled = value;
            PlayerPrefs.SetInt("racket.jukebox", value ? 1 : 0);
            if (!value)
            {
                pendingAnswer = null;
                if (answer) answer.Stop();
            }
            ApplyMute();
        }

        void ApplyMute()
        {
            bool silent = muted || !jukeboxEnabled;
            if (decks != null) foreach (var source in decks) if (source) source.mute = silent;
            if (room) room.mute = silent;
            if (pulse) pulse.mute = silent;
            if (edge) edge.mute = silent;
            if (answer) answer.mute = silent;
        }

        void OnEnable() => StartPlayback();

        void StartPlayback()
        {
            if (started || !IsReady) return;
            if (generated)
            {
                activeDeck = 0;
                incomingDeck = -1;
                transitioning = false;
                currentClip = Resolve(wantedTheme);
                PlayPhrase(decks[activeDeck], currentClip);
                generatedLevel = 0;
                incomingStartWeight = 0; finishingEarly = false;
            }
            else
            {
                // Only the original authored stems share one downbeat and sample length.
                double at = AudioSettings.dspTime + .12;
                room.PlayScheduled(at);
                pulse.PlayScheduled(at);
                edge.PlayScheduled(at);
            }
            started = true;
        }

        static void PlayPhrase(AudioSource source, AudioClip clip)
        {
            source.Stop();
            source.volume = 0;
            source.clip = clip;
            source.timeSamples = 0;
            source.PlayScheduled(AudioSettings.dspTime + .04);
        }

        void Update()
        {
            StartPlayback(); // Background asset loading can finish after OnEnable.
            if (!started) return;
            reactions.Advance(Time.unscaledTimeAsDouble);
            wantedTheme = reactions.Theme;
            bool resultBeat = Time.unscaledTime < duckUntil;
            float breath = Suspense ? SpinBed : resultBeat ? .28f : 1f;
            if (generated) UpdateGenerated(breath);
            else
            {
                Mix(room, (quiet ? .32f : Mathf.Lerp(.39f, .30f, Tension)) * breath);
                Mix(pulse, (quiet ? .06f : Mathf.Lerp(.20f, .34f, Tension)) * (Suspense ? 0 : breath));
                Mix(edge, quiet || Suspense ? 0 : Mathf.SmoothStep(0, .40f, Tension) * breath);
            }
            if (pendingAnswer && Time.unscaledTime >= answerAt)
            {
                if (!muted && jukeboxEnabled && Loaded(pendingAnswer))
                {
                    answer.volume = .48f;
                    answer.PlayOneShot(pendingAnswer);
                }
                pendingAnswer = null;
            }
        }

        void UpdateGenerated(float breath)
        {
            float dt = Time.unscaledDeltaTime;
            duck = Mathf.Lerp(duck, breath, 1 - Mathf.Exp(-(breath < duck ? 16f : 2.2f) * dt));
            float targetLevel = quiet ? .30f : Mathf.Lerp(.38f, .32f, Tension);
            generatedLevel = Mathf.Lerp(generatedLevel, targetLevel, 1 - Mathf.Exp(-2.5f * dt));

            var next = Resolve(wantedTheme);
            if (transitioning && next != currentClip && !finishingEarly)
            {
                // A public accusation may arrive during the menu fade. Finish that overlap smoothly
                // in 160ms, then enter the tense phrase; never wait eight seconds or allocate a third deck.
                incomingStartWeight = BlendWeight();
                transitionStartedAt = Time.unscaledTime;
                transitionDuration = .16f;
                finishingEarly = true;
            }
            if (!transitioning)
            {
                if (next != currentClip && Loaded(next))
                {
                    incomingDeck = 1 - activeDeck;
                    PlayPhrase(decks[incomingDeck], next);
                    currentClip = next;
                    transitionStartedAt = Time.unscaledTime;
                    transitionDuration = quiet ? .65f : wantedTheme == MusicTheme.HeldBreath ? .72f : 1.15f;
                    incomingStartWeight = 0;
                    transitioning = true;
                    finishingEarly = false;
                }
            }

            float gain = generatedLevel * duck;
            if (!transitioning)
            {
                decks[activeDeck].volume = gain;
                decks[1 - activeDeck].volume = 0;
                return;
            }
            float progress = Mathf.Clamp01((Time.unscaledTime - transitionStartedAt) / transitionDuration);
            float blend = BlendWeight();
            // Convex weights sum to one, preventing a gain bump when unrelated full mixes overlap.
            decks[activeDeck].volume = gain * (1 - blend);
            decks[incomingDeck].volume = gain * blend;
            if (progress >= 1)
            {
                Stop(decks[activeDeck]);
                decks[activeDeck].clip = null;
                activeDeck = incomingDeck;
                incomingDeck = -1;
                transitioning = false;
                finishingEarly = false;
            }
        }

        float BlendWeight()
        {
            float progress = Mathf.Clamp01((Time.unscaledTime - transitionStartedAt) / transitionDuration);
            return Mathf.Lerp(incomingStartWeight, 1, Mathf.SmoothStep(0, 1, progress));
        }

        static void Mix(AudioSource source, float target)
        {
            if (!source) return;
            float rate = target < source.volume ? 11f : 1.35f;
            source.volume = Mathf.Lerp(source.volume, target, 1 - Mathf.Exp(-rate * Time.unscaledDeltaTime));
        }

        void OnDisable()
        {
            StopAll();
            pendingAnswer = null;
            duckUntil = 0;
            hasView = false;
            started = false;
            transitioning = false;
            finishingEarly = false;
            incomingDeck = -1;
            currentClip = null;
            duck = Suspense ? SpinBed : 1;
            generatedLevel = 0;
        }

        void StopAll()
        {
            if (decks != null) foreach (var source in decks) Stop(source);
            Stop(room); Stop(pulse); Stop(edge); Stop(answer);
        }

        static void Stop(AudioSource source)
        {
            if (!source) return;
            source.Stop();
            source.volume = 0;
        }

        void OnDestroy()
        {
            // Imported Resources clips can be shared. Only this component's AudioSources are owned.
            StopAll();
            if (decks != null) foreach (var source in decks) if (source) Destroy(source);
            if (room) Destroy(room);
            if (pulse) Destroy(pulse);
            if (edge) Destroy(edge);
            if (answer) Destroy(answer);
        }
    }
}
