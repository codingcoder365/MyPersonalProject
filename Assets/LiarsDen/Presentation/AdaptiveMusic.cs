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
        // Leave room for the cork/click without making the sparse arrangement disappear.
        const float SpinBed = .50f, ResultBed = .62f;
        const double PlaybackGrace = .30, RecoveryFade = .12;
        readonly MusicReactionState reactions = new MusicReactionState();
        readonly MusicTableRotation tableRotation = new MusicTableRotation();
        readonly System.Collections.Generic.Dictionary<AudioClip, int> phraseBookmarks = new System.Collections.Generic.Dictionary<AudioClip, int>();
        readonly int[] deckGenerations = new int[2];
        int phraseGeneration, currentPhraseGeneration;
        sealed class LoopWatch
        {
            public AudioSource Source;
            public AudioClip Clip;
            public int Sample;
            public double RetryAt, RecoveredAt = -100;
        }
        readonly System.Collections.Generic.List<LoopWatch> loopWatches = new System.Collections.Generic.List<LoopWatch>(3);

        // Only the selected architecture allocates sources or loads its long audio clips.
        AudioSource[] decks;
        AudioClip[] themes;
        AudioSource room, pulse, edge, answer;
        AudioClip relief, bust, pendingAnswer, currentClip;
        bool generated, muted, jukeboxEnabled = true, quiet = true, started, hasView;
        bool transitioning, finishingEarly, applicationPaused, audioConfigurationChanged;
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
        public int PlaybackRecoveries { get; private set; }
        public int ObservedHands => tableRotation.HandsObserved;
        public bool IsReady => generated ? Loaded(Resolve(wantedTheme)) : Loaded(room) && Loaded(pulse) && Loaded(edge);

        void Awake()
        {
            var sfx = GetComponent<Sfx>();
            muted = sfx && sfx.Muted;
            jukeboxEnabled = PlayerPrefs.GetInt("racket.jukebox", 1) != 0;
            themes = new[] { Load("Suno/Racket_CheapSuits"), Load("Suno/Racket_AfterHours"), Load("Suno/Racket_HeldBreath"), Load("Suno/Racket_LastCall"), Load("Suno/Racket_HouseWins"), Load("Suno/Racket_CrookedSmile") };
            generated = themes[0] || themes[1] || themes[2] || themes[3] || themes[4] || themes[5];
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
            if (loop) loopWatches.Add(new LoopWatch { Source = source });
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
            if (theme == MusicTheme.Resolution && themes[(int)MusicTheme.LastCall]) return themes[(int)MusicTheme.LastCall];
            if (theme == MusicTheme.LastCall && themes[(int)MusicTheme.HeldBreath]) return themes[(int)MusicTheme.HeldBreath];
            // A partially installed soundtrack stays usable without mixing unrelated fallback stems into it.
            if (themes[(int)MusicTheme.AfterHours]) return themes[(int)MusicTheme.AfterHours];
            if (themes[(int)MusicTheme.Menu]) return themes[(int)MusicTheme.Menu];
            if (themes[(int)MusicTheme.HeldBreath]) return themes[(int)MusicTheme.HeldBreath];
            if (themes[(int)MusicTheme.LastCall]) return themes[(int)MusicTheme.LastCall];
            return themes[(int)MusicTheme.Resolution] ? themes[(int)MusicTheme.Resolution] : themes[(int)MusicTheme.CrookedSmile];
        }

        MusicTheme SelectTableTheme(MusicTheme theme) => theme == MusicTheme.AfterHours && tableRotation.Alternate &&
            themes != null && themes[(int)MusicTheme.CrookedSmile] ? MusicTheme.CrookedSmile : theme;

        /// <summary>Null is menu/lobby. Only public stakes and scenes are read; no view/hand reference is retained.</summary>
        public void Apply(GameView view)
        {
            if (tableRotation.Observe(view))
            {
                phraseBookmarks.Clear(); phraseGeneration++;
                reactions.Observe(null, 0, Time.unscaledTimeAsDouble);
                hasView = false; lastScene = -1; pendingAnswer = null; duckUntil = 0;
                if (answer) answer.Stop();
            }
            quiet = view == null || view.Over;
            Tension = PublicStakes.Danger(view);
            Suspense = PublicStakes.HoldingBreath(view);
            reactions.Observe(view, Tension, Time.unscaledTimeAsDouble);
            wantedTheme = SelectTableTheme(reactions.Theme);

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

        void OnEnable()
        {
            AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
            StartPlayback();
        }

        // Unity may reset its DSP clock/device while this component remains enabled.
        // Defer all source work to Update; never recreate sources or replay a result sting.
        void OnAudioConfigurationChanged(bool deviceWasChanged) => audioConfigurationChanged = true;
        void OnApplicationPause(bool value) { applicationPaused = value; }

        void StartPlayback()
        {
            if (started || !IsReady) return;
            if (generated)
            {
                activeDeck = 0;
                incomingDeck = -1;
                transitioning = false;
                currentClip = Resolve(wantedTheme);
                PlayPhrase(decks[activeDeck], currentClip, false);
                currentPhraseGeneration = phraseGeneration;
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
                ArmLoop(room); ArmLoop(pulse); ArmLoop(edge);
            }
            started = true;
        }

        bool Bookmarkable(AudioClip clip) => clip && themes != null &&
            (clip == themes[(int)MusicTheme.AfterHours] || clip == themes[(int)MusicTheme.CrookedSmile] || clip == themes[(int)MusicTheme.LastCall]);

        void PlayPhrase(AudioSource source, AudioClip clip, bool resume = true)
        {
            source.Stop();
            source.volume = 0;
            source.clip = clip;
            int sample = 0;
            if (resume && Bookmarkable(clip)) phraseBookmarks.TryGetValue(clip, out sample);
            source.timeSamples = Mathf.Clamp(sample, 0, Mathf.Max(0, clip.samples - 1));
            if (decks != null) for (int i = 0; i < decks.Length; i++) if (decks[i] == source) deckGenerations[i] = phraseGeneration;
            source.PlayScheduled(AudioSettings.dspTime + .04);
            ArmLoop(source, sample);
        }

        void RememberPhrase(int deck)
        {
            var source = decks[deck];
            if (deckGenerations[deck] != phraseGeneration || !source || !Bookmarkable(source.clip)) return;
            int sample = source.timeSamples;
            if (!source.isPlaying) foreach (var watch in loopWatches)
                if (watch.Source == source && watch.Clip == source.clip) sample = watch.Sample;
            phraseBookmarks[source.clip] = Mathf.Clamp(sample, 0, Mathf.Max(0, source.clip.samples - 1));
        }

        float PhraseTransitionSeconds(MusicTheme theme, AudioClip clip)
        {
            bool returning = Bookmarkable(clip) && phraseBookmarks.ContainsKey(clip);
            switch (theme)
            {
                case MusicTheme.Menu: return 1.1f;
                case MusicTheme.Resolution: return .65f;
                // A gradual rise is about one bar of the original table/suspense arrangements.
                // Public accusations and reveals still answer promptly.
                case MusicTheme.HeldBreath: return reactions.Context == MusicContext.RisingStakes ? 3.2f : 1.05f;
                case MusicTheme.LastCall: return returning ? 1.15f : 1.8f;
                default: return returning ? .65f : 1.15f;
            }
        }

        void Update()
        {
            StartPlayback(); // Background asset loading can finish after OnEnable.
            if (!started) return;
            reactions.Advance(Time.unscaledTimeAsDouble);
            wantedTheme = SelectTableTheme(reactions.Theme);
            bool resultBeat = Time.unscaledTime < duckUntil;
            float breath = Suspense ? SpinBed : resultBeat ? ResultBed : 1f;
            MaintainPlayback();
            if (generated) UpdateGenerated(breath);
            else
            {
                Mix(room, (quiet ? .32f : Mathf.Lerp(.39f, .30f, Tension)) * breath);
                Mix(pulse, (quiet ? .06f : Mathf.Lerp(.20f, .34f, Tension)) * (Suspense ? 0 : breath));
                Mix(edge, quiet || Suspense ? 0 : Mathf.SmoothStep(0, .40f, Tension) * breath);
            }
            ApplyRecoveryFade();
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
            duck = Mathf.Lerp(duck, breath, 1 - Mathf.Exp(-(breath < duck ? 5.5f : 2.2f) * dt));
            float targetLevel = quiet ? .30f : Mathf.Lerp(.38f, .32f, Tension);
            generatedLevel = Mathf.Lerp(generatedLevel, targetLevel, 1 - Mathf.Exp(-2.5f * dt));

            var next = Resolve(wantedTheme);
            // An old-match fade may still be playing when a new table starts. It cannot restore
            // or repopulate the new match's bookmarks, even when the requested recording is the same.
            bool freshPhrase = Bookmarkable(next) && currentPhraseGeneration != phraseGeneration;
            bool urgent = UrgentContext(reactions.Context);
            if (transitioning && (next != currentClip || freshPhrase) && !finishingEarly &&
                (urgent || quiet || freshPhrase))
            {
                // Ordinary stakes/track rotation may finish their current phrase entrance.
                // A real event or leaving the table gets a bounded handoff, never a gain jump.
                LimitRemainingTransition(.35f);
                finishingEarly = true;
            }
            else if (transitioning && !finishingEarly && !freshPhrase && next == currentClip &&
                wantedTheme == MusicTheme.HeldBreath && urgent)
            {
                // A reveal can arrive while the same tense recording is still fading in slowly.
                // Accelerate from its current weight without restarting either recording.
                LimitRemainingTransition(1.05f);
            }
            if (!transitioning)
            {
                if ((next != currentClip || freshPhrase) && Loaded(next))
                {
                    incomingDeck = 1 - activeDeck;
                    PlayPhrase(decks[incomingDeck], next);
                    currentClip = next;
                    currentPhraseGeneration = phraseGeneration;
                    transitionStartedAt = Time.unscaledTime;
                    transitionDuration = PhraseTransitionSeconds(wantedTheme, next);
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
                RememberPhrase(activeDeck);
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

        static bool UrgentContext(MusicContext context) => context == MusicContext.Accusation ||
            context == MusicContext.Reveal || context == MusicContext.Showdown ||
            context == MusicContext.Pull || context == MusicContext.Aftermath;

        void LimitRemainingTransition(float seconds)
        {
            if (transitionDuration - (Time.unscaledTime - transitionStartedAt) <= seconds) return;
            incomingStartWeight = BlendWeight();
            transitionStartedAt = Time.unscaledTime;
            transitionDuration = seconds;
        }

        static void Mix(AudioSource source, float target)
        {
            if (!source) return;
            float rate = target < source.volume ? 11f : 1.35f;
            source.volume = Mathf.Lerp(source.volume, target, 1 - Mathf.Exp(-rate * Time.unscaledDeltaTime));
        }

        void ArmLoop(AudioSource source, int sample = 0)
        {
            foreach (var watch in loopWatches) if (watch.Source == source)
            {
                watch.Clip = source.clip; watch.Sample = sample;
                watch.RetryAt = Time.unscaledTimeAsDouble + PlaybackGrace;
                watch.RecoveredAt = -100;
                return;
            }
        }

        void MaintainPlayback()
        {
            if (audioConfigurationChanged)
            {
                pendingAnswer = null;
                if (answer) answer.Stop();
            }
            if (applicationPaused || AudioListener.pause) return;
            double now = Time.unscaledTimeAsDouble;
            bool fallbackStopped = false;
            foreach (var watch in loopWatches)
            {
                var source = watch.Source;
                if (!source || !source.clip || !ExpectedLoop(source)) continue;
                if (source.isPlaying && !audioConfigurationChanged) watch.Sample = source.timeSamples;
                else if (source.enabled && now >= watch.RetryAt) fallbackStopped = true;
            }
            // An intentional quiet room stays quiet. A stopped loop may recover when sound is restored.
            if (muted || !jukeboxEnabled) return;
            bool force = audioConfigurationChanged;
            if (!generated && (force || fallbackStopped))
            {
                // Authored fallback stems share a single downbeat even after a device interruption.
                int sample = loopWatches.Count > 0 ? loopWatches[0].Sample : 0;
                double at = AudioSettings.dspTime + .04;
                foreach (var watch in loopWatches) RecoverLoop(watch, sample, at, now);
            }
            else if (generated)
                foreach (var watch in loopWatches)
                {
                    var source = watch.Source;
                    if (source && source.enabled && source.clip && ExpectedLoop(source) &&
                        (force || !source.isPlaying && now >= watch.RetryAt))
                        RecoverLoop(watch, watch.Sample, AudioSettings.dspTime + .04, now);
                }
            audioConfigurationChanged = false;
        }

        bool ExpectedLoop(AudioSource source) => !generated || decks != null &&
            (source == decks[activeDeck] || transitioning && incomingDeck >= 0 && source == decks[incomingDeck]);

        void RecoverLoop(LoopWatch watch, int sample, double at, double now)
        {
            var source = watch.Source;
            if (!source || !source.enabled || !Loaded(source)) return;
            if (watch.Clip != source.clip) sample = 0;
            source.Stop(); source.volume = 0;
            source.timeSamples = Mathf.Clamp(sample, 0, Mathf.Max(0, source.clip.samples - 1));
            source.PlayScheduled(at);
            watch.Clip = source.clip; watch.Sample = sample;
            watch.RetryAt = now + PlaybackGrace; watch.RecoveredAt = now;
            PlaybackRecoveries++;
        }

        void ApplyRecoveryFade()
        {
            double now = Time.unscaledTimeAsDouble;
            foreach (var watch in loopWatches)
                if (watch.Source && now - watch.RecoveredAt < RecoveryFade)
                    watch.Source.volume *= Mathf.Clamp01((float)((now - watch.RecoveredAt) / RecoveryFade));
        }

        void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
            StopAll();
            pendingAnswer = null;
            duckUntil = 0;
            hasView = false;
            started = false;
            transitioning = false;
            finishingEarly = false;
            incomingDeck = -1;
            currentClip = null;
            audioConfigurationChanged = false;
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
