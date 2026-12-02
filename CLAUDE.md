# CLAUDE.md — The Racket

**Parallel work active (2026-12-01): read `docs/AGENT_COORDINATION.md` before editing or using Unity. The user requested Claude/Codex coordination; add your acknowledgement and file ownership there to avoid collisions.**

You're picking up a project that already has a working, tested web prototype. Read this file first, then `docs/GAME_DESIGN.md` (rules), `docs/ART_DIRECTION.md` (look), and `docs/DECISIONS.md` (why things are the way they are).

## What this game is

**The Racket** (formerly Liar's Den) is a bluffing party game set in **The Racket**, a dilapidated barn converted into a sleazy cartoon casino run by the Devil. Four degenerates are trying to look classy in a building that is falling apart. Four seats at a table; empty seats are filled by bots. Lose a bluff and take the House's moonshine pour; the revolver remains an optional house rule with identical odds. Last one alive wins. The existing `LiarsDen` project folder, namespaces and protocol identifiers remain internal names.

- **Two modes:** *Liar's Deck* (play cards face down and lie about them) and *Liar's Poker* (Texas Hold'em where you bet bullets instead of chips).
- **Three ways to play:** solo against bots; **couch/stream** (PC or TV shows the table, everyone plays from their phone's browser with a 4-letter room code, Jackbox style); and **online PC** (everyone on their own PC, via Steam).
- **Tone:** dark cartoon humor. Death is a gag (a "BANG!" flag pops out, you become a ghost), never gore. It must stay stream-safe.
- **Inspiration and legal line:** inspired by Liar's Bar (Curve Animation). The card-game mechanics are generic, but never use Liar's Bar's name, characters, art, or bar setting.

## Current status

- `reference/web-prototype/` is a complete, working version in plain JavaScript: both modes, bots, the revolver, solo, host-and-join with phones, a Node relay server. It was tested with 600 simulated games plus browser tests of a TV host with a phone and a host with a remote PC. Run it with `npm install && npm start` inside that folder.
- `reference/web-prototype/public/engine.js` is the **source of truth for the rules**. When this file and the docs disagree, the engine wins (and the docs should be fixed).
- `reference/web-prototype/tests/simulate.js` is the test harness to port.
- `reference/liars-den-single-file.html` is the same game as one HTML file (the claude.ai prototype).
- **Unity build order step 1 is done:** `Assets/LiarsDen/Core/` is the C# port of `engine.js` (`GameEngine.Create/Act/Tick/View/Botify`, seeded `System.Random`), and `Assets/LiarsDen/Core.Tests/` holds 46 EditMode tests (the `simulate.js` port plus rule, hand-ranking and view-privacy tests). 
- **Step 2 is done (placeholder art):** `Assets/LiarsDen/Scenes/Solo.unity` (first scene in Build Settings) plays solo Deck and Poker against the bots. The room, table, lamp and revolver prop are scene objects; `Assets/LiarsDen/Presentation/` draws everything else in code (procedural 2D characters and card backs, uGUI HUD, reveal/showdown/revolver overlays, camera push-in and shake, synthesized SFX). `TableController` (formerly `SoloGameController`, original scene GUID retained) has testing aids: `AutoPlay` (a simple policy plays the local host seat) and `CaptureMoments` (screenshots to `<project>/Captures/` after each reveal, showdown, pull stage and game over). Player setting "Run In Background" is on so the game keeps running when OBS or another window has focus.
- **Step 3 is implemented and locally tested (2026-11-30):** `Assets/LiarsDen/Net/` contains pure-C# JSON/protocol/session code and an embedded HTTP/WebSocket phone server. **Host a game** opens `LobbyScreen`: room code, actual LAN URL, four seats, mode choice, host-name input and the host-playing toggle. TV mode renders the public view without hand controls; host-playing uses seat 0. Each phone receives only its own hand. Empty seats become bots; extra and late guests watch. A disconnected player has a ten-second grace period, then a bot takes over. Rematch returns connected guests to the same lobby. Leave/scene destruction closes the server.
- **Validation (2026-12-01 final finesse checkpoint):** Core/Net EditMode 213/213 passed. The full 172-case Presentation run passed 170 cases; one obsolete finale expectation and one genuine unused-Poker-seat projection bug were corrected, then all 5 affected cases passed. Final reveal-copy checks passed 5/5, and UI-first shutdown/listener checks passed 2/2 including a new teardown regression. Phone Node 59/59 passed. Actual Unity captures in Captures/finesse verify the cast, initial QR lobby, guide, public table and felt reveal. Controlled visual fixtures are separate from real WebSocket integration tests. Physical-phone Wi-Fi, two-account Internet voice and a prolonged GPU soak remain unverified.
- **Original Blender cast:** eight playable regulars—Rook, Velvet, Pockets, Professor Plumage, Eight-Ball, Rudy, Ruby and Dorian—share the Unity/phone avatar list. Ruby is an adult cat lounge singer in a fitted burgundy gown; Dorian is an adult wolf card shark in midnight tailoring. Lou, Vex and Tony remain House bots; the Devil hosts. Honey, Pearl, Graves and Moxie remain retired with their original renders preserved. All 16 models have eight directions × five expressions. The Lineup fits eight selectable figures and retains character quotes, rap sheets and the read-only House tab. Cosmetics never change odds or bot behavior.
- **Versioned expression polish:** the nine active existing actors have revised worried/smug/shocked facial geometry; their neutral/blink images and all 18 pre-existing base `.blend` files are unchanged. Editable eyelid, brow, cheek/jaw and mouth poses live in `ArtSource/Expressions/v2/`, with `manifest.json` and `asset-hashes.json`; builders are `tools/art/refine_expressions.py` and `build_glamour_cast.py`. Ruby/Dorian include complete new renders and phone portraits. Reactions and authored habits consume public events only. Final integrated validation/build evidence is recorded below and in docs/AGENT_COORDINATION.md.
- **Current environment direction:** the user replaced the earlier polished lounge with a dilapidated barn used as a makeshift casino. `CasinoAtmosphere` builds weathered timber, rafters, patched cloth, mismatched seating, moonlit gaps, a moving warm pendant light, a localized distant storm and a clickable service bell. Original Blender prop modules in `Resources/Environment/CasinoProps.fbx` add salvaged furniture and barn clutter. Hold right mouse to orbit; Home recenters. Character/environment art is original AI-assisted work. Licensed cards and fonts are documented in `CONTENT_SOURCES.md`. Steam online integration is now being validated; see the communication status below.
- **Latest UI/card identity:** display title and Unity productName are **The Racket**. Alfa Slab One is the title/sign font, Barlow Semi Condensed the UI font; both are bundled offline with OFL licenses. Opaque seat boxes are gone, private controls are smaller, and held card fans lift on local/phone selection. **Classic** is the default card pack, using a CC0 conventional 52-card deck plus historical Joker and patterned backs. **House** preserves the cast-art pack; **Moonshine** and **Gilded** add navy/silver and ink/gold traditional themes. All traditional textures retain their 512x712 proportions, with one matching card silhouette. Both Unity and phones cycle and remember all four cosmetic packs. `CardArtwork` controls the Unity choice; the phone stores its own local choice. The count-only `choice` message never contains card indices/faces and never changes rules state.

- **Stakes polish and audio (2026-12-01):** `PublicStakes` derives tension from public odds, bets and scenes only. Cast motion quiets during danger, witnesses react in staggered beats, reveals flip before verdicts, and room fill yields to the warm table light during a spin. `AdaptiveMusic` crossfades four officially downloaded Suno Pro loop edits on two AudioSources: Cheap Suits/menu, After Hours/gameplay, a sparse voice-free Everyone Is Watching excerpt/high stakes, and Last Call/finale. Last Call latches after half the original table is eliminated or an alive player survives three shots in a two-player Deck game; public reveal/pull scenes still take musical priority. Public-risk hysteresis and dwell avoid track thrashing; one envelope ducks both decks during a spin. Original synchronized 48-second stems remain a missing-asset fallback; original result cues remain active. Master sound covers music/effects/weather; clicking the jukebox toggles music alone. Decorative lucky dice can be tossed without changing game rules. Offline fallback source is `tools/audio/build_racket_music.py`; licensed edits are reproducible with `tools/audio/prepare_suno_loops.py` and traced in `ArtSource/Music/Suno/`. Four official paid downloads used;16 remained after Last Call. Numerical loop/loudness checks and model listening of actual wraps pass; human taste review remains. PlayMode tests cover public-only mood, two-track transitions/hysteresis, ducking during crossfades, result deduplication/cancellation, music mute/cleanup, lighting recovery and cosmetic interactions.

- **Moonshine identity and stability (2026-12-01):** Moonshine is now the default host/solo punishment presentation; Revolver remains selectable. The rules and RNG are unchanged. A ceramic XXX jug lifts for the drink; only a public result triggers a green comic cloud/skull and ghost reaction. Exact Deck/Poker odds and the 5% full-load escape remain. Phones receive the frozen host choice as outer-envelope metadata. Thunder is12.9dB quieter with no overlap and a12s cooldown; effect voices/peaks are bounded and muted tails stop. The observed native crash was D3D12 device-hung (0x887A0006); editor and Windows builds now use D3D11 as a mitigation, with VSync enabled. Source recovery script: `tools/open-unity.ps1`. Long exported-player/GPU soak still remains. Git/LFS baseline is pushed to `origin/racket/development`; do not force-push or overwrite main.

- **Revolver model and close-up (2026-12-01, Claude session):** the primitive gun is replaced at runtime by an original Blender model (`tools/art/build_revolver.py` → `ArtSource/Revolver.blend`, `Resources/Environment/Revolver.fbx` + manifest; four parts: frame, spinning cylinder, cocking hammer, Devil's hand). `RevolverView` loads it (auto-corrects the FBX X mirror), hides the scene's placeholder primitives without editing `Solo.unity`, spins the cylinder through the spin, drops the hammer on the result, shows the Devil's hand only while the gun is raised, and holds the gun above the victim on their outer side so the arm never crosses a neighbour. Revolver close-up only: `CameraDirector.Focus(point, push, zoom)` (defaults unchanged, so Moonshine framing is untouched) frames between head and gun with less push-in. Both pull styles fade `Controls` via `Controls.SetFocus`. Uncommitted at time of writing; Presentation PlayMode suite passed with these changes.

- **"Learn from the Devil" tutorial (2026-12-01, Claude session):** optional guided Liar's Deck round, opened only from the menu's "New here? Learn from the Devil" button; **Skip lesson** is always on screen. `DevilTutorial` (runs before `TableController`, `[DefaultExecutionOrder(-20)]`) shows a shadowy House in a top coach panel: tinted Devil render, glowing eyes, typewriter text, a bouncing pointer (table card, hand, Claim, Liar!). `TableController.Tutorial.cs` is the wiring and `StartTutorial()`. **Core is untouched:** Lou/Vex/Tony sit as engine "humans" played by the script, two rounds get arranged hands (Kings: an honest play that Lou wrongly calls; Queens: Tony's impossible three-card bluff to count and call), lesson pours are survived, and gated beats freeze the engine by pushing `Game.Wait.At`. At the finale ("Keep playing") or on Skip, each opponent goes to its real bot via `Botify` with its own name/profile restored, and every live chamber is redrawn from its true posterior. Wording follows Moonshine/Revolver. Covered by `DevilTutorialTests` (5 PlayMode tests: menu entry, honest path to finale and bot handover, lie path, skip, leave/new game).

- **Latest Devil/shot presentation (2026-12-01):** cards remain opaque off-turn (only input/selection is disabled), and their enlarged index paper matches each traditional pack. `DealerShadow` briefly reuses the original horned silhouette during a public new-hand deal, with late-join/deduplication guards and a subtle original soft-edge shader. Claude's original `DevilSpike` vial model and shot-glass row are integrated. The user then requested **one shared Deck serving tray**, replacing four visible trays: it spikes/shuffles once, slides to the drinker with the original Devil hand, and returns. The visible full/empty glasses follow that seat's public survived-shot count; Core odds are unchanged. A `.44s` original `PoisonRipple` shader fades fully before shuffle. Extra shaders are confined to these Devil effects; the proposed generic glass sheen was explicitly dropped. Phone shot wording matches Unity. Runtime source, shaders, models and attribution are versioned; work/ staging is disposable.

- **Devil effects checkpoint validation (2026-12-01):** full Presentation suite125/125 passed; after camera/tray placement and sleeve-pose adjustments, the16 relevant tray/controller tests passed again. Phone Node checks35/35 passed. Both original URP shaders report supported with no compile errors. Actual-camera captures verified the ripple, fade, readable waiting cards, uncluttered tray home and passing hand (`Captures/dealer/final-*.png`). Windows D3D11 build succeeded with0 errors and0 warnings in24 seconds. Delivered `Downloads/TheRacket-DevilsDeal/TheRacket.exe` and matching ZIP; prior Downloads copies remain. The test runner's temporary preloaded-input-asset change was restored.

## Target stack

- **Unity 6**, URP.
- **Look:** a barn casino built in 3D with **2D characters, cards, and UI**. Characters currently use eight-direction Blender renders, five expressions and Unity-composed motion. Skeletal acting is an optional later improvement. See `docs/ART_DIRECTION.md`.
- **Steam:** Facepunch.Steamworks (or Steamworks.NET) for lobbies, invites, and Steam's relay networking. Online PC play should need no game servers of our own.
- **Phones stay web.** Phones never install anything. The Unity host serves the phone controller page over HTTP and talks to it over WebSocket on the local network.
- **Version control:** Git with Git LFS from the first commit (art, audio, and binary Unity files).

## Architecture

```
Assets/
  LiarsDen/
    Core/            Pure C#. NO UnityEngine references. Port of engine.js.
                     Own asmdef (noEngineReferences: true). Game state, rules, bots, hand evaluation, views.
    Core.Tests/      NUnit EditMode tests. Port of tests/simulate.js plus rule tests.
    Net.Tests/       Protocol/privacy/room tests and real-socket HTTP/WebSocket regressions.
    Presentation.Tests/ PlayMode tests using Solo.unity and actual phone sockets.
    Presentation/    MonoBehaviours that render a View: seats, table, cards, revolver scene, UI.
    Net/
      PhoneServer/   Embedded HTTP + WebSocket server on the host PC for phone controllers (LAN).
      Steam/         Steam lobbies + P2P for online PC play.
    Bots/            (optional) if bot logic grows, split it out of Core; keep it engine-agnostic.
  StreamingAssets/
    phone/           The phone controller web page (adapted from the web prototype's public/).
```

### The engine contract (keep it exactly this shape)

The JS engine is a pure state machine. Port it 1:1 first, then improve.

- `Create(mode, humans, now)` → game. `humans` is 1–4 seats with name, emoji/avatar, and a network key. Bots fill to 4.
- `Act(game, seat, action, now)` → `null` on success or an error string. Actions: Deck `{play, idx[]}`, `{liar}`. Poker `{call}`, `{fold}`, `{coward}`, `{allin}`, `{match}`, `{switch, idx}`.
- `Tick(game, now)` → `bool` (did anything change). All timing (bot thinking, reveals, the revolver spin) is a scheduled `wait` that `Tick` advances. Call it every frame or every 100 ms.
- `View(game, seat)` → only what that seat may see. Seat `-1` is a spectator / TV view. **Never** include another player's hand except inside a reveal or showdown scene.
- `Botify(game, seat, now)` → a disconnected human's seat becomes a bot so the game never stalls.
- The game exposes a `scene` (deck reveal, showdown, revolver pull with `spin` then `result` stage) and `fx` / `bubbles` with increasing counters so every client plays each sound and speech bubble once.

Make the RNG injectable (`System.Random` with a seed) so tests are deterministic. The JS version uses `Math.random`.

### Authority and networking

- **The host is authoritative.** Only the host runs `Core`. Clients send actions and receive their own `View`.
- **Never broadcast private views.** Each player's view goes only to that player. (The web prototype's relay already does targeted delivery; keep that property.)
- Couch/stream: host = Unity on the PC/TV, phones = web page served by the host. Room code = 4 letters from `ABCDEFGHJKMNPQRSTUVWXYZ`.
- Online PC: Steam lobby owner hosts; other PCs are Unity clients rendering the same Presentation layer with their own hand.
- Known weakness inherited from the prototype: whoever hosts can technically see every hand in memory. Acceptable for couch play. For online, consider a dedicated authoritative server later.

## Build order (do these in order, and keep each step working before the next)

1. **Port `engine.js` to `Core/` in C#** and port `tests/simulate.js` to NUnit: hundreds of full games per mode with random legal actions must always finish, with no stalls and no exceptions, and views must never leak other hands. Add focused rule tests (hand rankings including the A-2-3-4-5 straight, forced call when out of cards, all-in flow, coward's fold once per game, revolver odds).
2. **Unity solo mode with placeholder art:** 3D table and camera, 2D placeholder characters, cards, bubbles, the revolver scene. Match the web prototype's flow and timing.
3. **Phone controllers on LAN:** embedded HTTP/WebSocket server, serve `StreamingAssets/phone/`, room codes, lobby, TV mode vs "host plays too". Disconnect → `Botify`.
4. **Steam:** lobbies, invites, P2P relay; online PC play with private views.
5. **Real art and audio** once the artist delivers; juice the revolver moment (camera push-in, shake, slow-mo, punchline).
6. **Playtest loop:** bot telemetry (round length, deaths per round, wait times, win rate per move), recorded sessions reviewed by AI, then human judgment.
7. Steam page, trailer clips, wishlists, then an itch.io or Steam playtest.

## Working agreements

- Keep `Core` free of Unity types so it stays testable and portable.
- Run the Core tests after every rules change.
- Don't add paid Asset Store packages without asking. Tools and effects packs (tweening, "game feel", SFX, UI scaffolding) are fine to propose; **characters must be custom art, never store-bought**.
- Steam requires disclosing AI-generated content. Keep a running list in `docs/CONTENT_SOURCES.md` of any AI-generated or third-party assets and their licenses.
- Prefer small, reviewable changes. Explain trade-offs before big refactors.

## AI tooling notes (verify; these move fast)

- Unity's official MCP server shipped in the Unity AI open beta (May 2026). It needed Unity 6+, the AI Assistant package, a project connected to Unity Cloud, and an AI tools trial or subscription. Later Unity docs mark the MCP server as deprecated in favor of a **Unity CLI**. Check what's current before setting up. Community open-source Unity MCP servers also exist.
- For "watching" gameplay: screenshot the Game view through MCP/CLI tools, or record clips (OBS) for review. Gemini accepts video directly; Claude works from images/frames. AI is good at spotting readability, dead time, and UI problems; it can't judge whether the tension and comedy land. People do that.


## Online communication implementation (2026-12-01)

Steam online uses Facepunch.Steamworks 2.5.2, namespaced room discovery, authenticated relay peers, a host-authoritative HostSession and a strict typed ClientSession. TableController renders remote GameViews without creating or ticking a client rules engine. Empty rooms offer explicit bots. A production Steam App ID must be configured in Assets/Resources/SteamSettings.json (or RACKET_STEAM_APP_ID); App480 is only allowed for Editor/development. Host migration is not implemented.

OnlineCommsPanel supplies bounded text chat and opt-in V push-to-talk. Voice uses Steam's codec, authenticated membership, bounded packets/playback, and stops capture on typing, focus loss, mute and disconnect. EmotePicker/TableEmotes use six original cast expressions on a separate authenticated social channel with host cooldowns. Phone controllers have the same six emotes; local phone text/voice is not required because couch players share a room. Count-only card selection metadata is cosmetic and never carries private indices or faces.

Validation status is recorded in docs/AGENT_COORDINATION.md. Do not claim an Internet voice test or two-account Steam playtest from synthetic codec and in-memory protocol tests. Microphone capture must remain an explicit player action; automated checks use the fake codec.

## Display, readability and score follow-up (2026-12-01)
DisplaySettings starts standalone play at the current monitor's native borderless resolution unless the player deliberately chose windowed mode or supplied display CLI flags. The always-accessible button and F11 use the same toggle. CanvasScaler Expand and ScreenFit preserve layout/camera proportions. Larger hand/public cards use live values and vector suits; do not expose readable indices before ApplyFace's flip midpoint or on card backs. Optional tutorial hides the House line and moves the display button clear of Next/Skip.
AdaptiveMusic delegates pacing to MusicReactionState: public accusations/reveals/pulls select HeldBreath immediately, late public risk sustains it, and calm play recovers to AfterHours. No hidden outcome may affect the tense track; keep the bounded common mix envelope. The full104-case Presentation suite passed after integrating the tutorial/cast work. Native player started at1920x1200 borderless and the display button successfully switched to a1632x1020 window and back. Synthetic F11 input could not be confirmed by the desktop helper; the code uses standard InputSystem key polling.

## Drawn reactions and Devil motion checkpoint — 2026-12-01
The Devil now uses latched world-side reach/slide/withdraw paths and one shared hand/shadow pose; actual diffuse shadow filtering replaces the outlined effect. Six original vector cast stickers replace emote text boxes in Unity and phones. The cylinder finishes at0.95s then holds the hammer until the public result; Deck Moonshine shuffles, serves and sips at the mouth. The Joker no longer has a WILD overlay. Deck names disclose quiet details on hover/tap, important stakes stay visible, and an empty pile is hidden. The Deck punishment banner is compact and uses the physical tray instead of duplicate HUD glasses.
Validation: full Presentation139 tests yielded138 passes and one result-pose floating-point boundary failure; fixed AtMouth to honor an already-public settled result, then all9 affected Moonshine/tray/overlay tests passed. Phone37/37 passed. Actual camera captures: Captures/refinement/. User has subsequently requested explicit phone-table bot choice, friends-only matches, room scores and cosmetic character habits; that work is staged outside Assets for the next checkpoint.


## Phone parties and cosmetic tells — 2026-12-01
The host lobby now has explicit bot fill (default on) or friends-only play with at least two connected humans. Core preserves four seat slots; `Participating=false` marks unused seats. Two players sit at opposite ends, three spread out, and rematches restore the original four-seat layout. Inactive actors/nameplates/cards are hidden and empty chairs do not escalate music/lighting. Default seeded four-player behavior remains compatible.

HostSession owns a room-lifetime score ledger, exported as bounded public metadata outside GameView using opaque room-local IDs. Scores survive rematches/reconnects and reset on a new room. After the existing ten-second reconnect grace, friends-only departures forfeit; bot-fill retains Botify. Simultaneous expiry is atomic. Poker forfeit resolves uncontested active hands before another action without interrupting a different player's already-public punishment.

Each cast member has a small authored public-turn habit via CharacterMannerisms. It uses no private card/truth/future result data or Core RNG. Larger public reactions take precedence. Winner poses have one original cast-specific line, echoed in results on Unity and phones. Drawn emotes rise eight pixels during their final fade; card choices survive metadata-only score/reaction updates.

Validation: final Core/Net EditMode193/193, Presentation PlayMode145/145, phone Node44/44. The scene integration uses a real WebSocket phone for 2-player seating, disconnect/score, rematch and 4-player restoration. Full-game simulations cover320 two/three-human games across Deck/Poker. Actual Unity screenshots are in Captures/party; no browser mocks were used for visual review. The final Poker-only repair was checked with five new legal-sequence regressions in the full193-case run. Package/build delivery follows in the coordination log.


### Final phone-screen correction
User removed local PC participation from LAN rooms. LobbyScreen now exposes only game/punishment/bot settings and phone joining; everyone, including the host, uses a phone. TableController enforces LAN HostPlays=false on start. Solo and online PC host participation are unchanged. The final deliverable is Downloads/TheRacket-PhoneParty; the earlier PartyPolish folder is an intermediate checkpoint with the superseded checkbox. Updated scene coverage uses two real phone WebSockets and asserts no private hand or input controls appear on the TV.

### Player lobby and animated standings
The waiting room now centers four original cast portraits and compact bottom controls. Start moves directly into the public table. Top-right Invite opens the shared QR/address panel on demand in both lobby and gameplay; starting/returning/leaving closes it. Everyone in a LAN room plays on a phone. Ranked portrait rows replace score strings on Unity and phones, ease up/down on observed wins, persist across rematches and clear on a new room. Lobby standings open after a result and can be collapsed; initial rooms have no empty standings button. Disconnected phones are not counted as spectators.

Latest validation supersedes the earlier UI counts: Core/Net193/193, full Presentation152/152, final lobby regressions3/3, phone48/48. Scene tests use two actual phone WebSockets to validate private hands, TV controls, scores, rematch and seat restoration. Captures/party/final-*.png are actual Unity render checks using a controlled two-player fixture; phone leaderboard markup was separately checked in a local headless browser. Native build/delivery evidence is in docs/AGENT_COORDINATION.md.

### Phone-owned room and one-page introduction
LAN HostSession enables PhoneControlsEnabled; the first joined phone owns validated configure/start/continue/cancel/rematch/invite commands. Ownership follows reconnect identity and transfers after expiry; spectators cannot control a live game and stale sockets never command. If a finished table has no seated human or reconnect reservation left, its first connected waiting phone may recover rematch control while retaining a public spectator view. The persistent lobby QR is visible from creation. TV settings and the result screen defer to the phone. Optional quick rules default on for the first game: PartyQuickRules is one TV page, all phones show Look at the TV, and only the owner has Continue/Back to lobby. No Core game exists during briefing; Continue clears ShowQuickRules for rematches, and hosts can re-enable it.

Deck reveals now use up to three pooled public cards on the felt, followed by a compact verdict after their flip completes. The ordinary pile/claim readout yields during the reveal. Nameplate details have a steady information marker, risk labels clear the seat decoration, the camera hint clears the toolbar, and Classic Aces retain their licensed artwork with a stronger central pip. These changes preserve private backs and public-event timing.

The earlier networking143/143 and phone56/56 checkpoint is superseded by the final finesse validation below. Actual two-socket scene checks cover unauthorized Continue, host cancellation/re-entry, private hands, phone rematch/configure, and host transfer during the introduction. Captures/phone-host retains the earlier Unity lobby/guide views.

## Final cast, felt reveal and finale checkpoint — 2026-12-01

Ruby now has the requested fuller fitted-gown silhouette, rendered in all eight directions and five poses; Dorian is also selectable on PC and phone. All 18 original Blender sources and 144 original neutral/blink images remain byte-identical. New expression geometry is editable under ArtSource/Expressions/v2. The generic round-mouth reactions were replaced on the active cast. Felt reveals and compact verdicts preserve faces; the Devil shadow is slightly more present, and the lineup toolbar clears fullscreen.

Core/Net EditMode 213/213 passed. The full 172-case Presentation run passed 170 cases; one obsolete finale expectation and one genuine unused-Poker-seat projection bug were corrected, then all 5 affected cases passed. Final reveal-copy checks passed 5/5, and UI-first shutdown/listener checks passed 2/2 including a new teardown regression. Phone Node 59/59 passed. Actual Unity captures in Captures/finesse verify the cast, initial QR lobby, guide, public table and felt reveal. Controlled visual fixtures are separate from real WebSocket integration tests. Physical-phone Wi-Fi, two-account Internet voice and a prolonged GPU soak remain unverified.

Unused Poker slots now publish neutral folded/bet values, so strict remote clients accept two/three-player start and deal snapshots without weakening validation. Finished empty phone tables can transfer rematch control to a waiting connected phone. Scene shutdown uses Unity-object lifetime guards so an already-destroyed invite/guide cannot prevent server disposal.

Windows D3D11 development build succeeded with 0 errors/0 warnings, 496523724 bytes. The delivered executable remained responsive through a 40-second 1280x720 startup smoke, with no exception/device-hang/shader-error markers. This is a startup check, not a long soak. Only the smoke-owned process was stopped after checking its executable path.

Delivered Downloads/TheRacket-Finesse/TheRacket.exe and TheRacket-Finesse.zip. ZIP 306492494 bytes, 398 entries, CRC verified; SHA256 2ce0a4b5374571ce0e7909940c22aad16407b9faf6268520859b1979c9970652. Older Downloads folders are preserved. Input preload is restored and Unity is out of Play.

## Character anatomy and gameplay polish — 2026-12-01

The user expanded the next art pass to distinct body silhouettes/wardrobes for all eleven active actors and a fuller modeled bust with clear central cleavage inside Ruby's existing sweetheart gown. The v3 body and expression sources live separately under ArtSource/Bodies/v3 and ArtSource/Expressions/v3, with versioned builders and SHA256 manifests. All 32 historical base/v1/v2 Blender scenes are preserved. Runtime neutral/blink frames may now change because the body pass supersedes the earlier neutral-image preservation requirement. Birds articulate their existing beaks; other mouths follow each species' muzzle/jaw. The active selectable roster and game odds stay unchanged.

The latest dealer requirement is a latched bottom-right screen entry for vial, serving hand and revolver, with shadow driven by the same cosmetic pose. Destination side no longer selects left/right entry. The revolver prepares low, settles its cylinder, then aims and holds before the public result. Reveals gate acting, dialogue and effects on the actual final card flip. Optional room toys now have small prop hints and a separate bounded audio channel, yield during public scenes, and the jukebox indicator no longer controls the pendant bulb.

Online Find me a table searches compatible rooms, confirms an authenticated player seat, then falls back to a public 20-second waiting room with clearly identified House bots. Late Steam members receive bounded handshake grace (maximum 28-second search); cancel/leave invalidates pending operations. Voice remains opt-in push-to-talk, with received volume, speaking indicators and per-player mute in Settings. Chat/voice identities still come from authenticated membership.

Runtime checkpoint d097d43 passed the full 193-case Presentation PlayMode suite, 16 Steam EditMode tests and 59 phone Node tests. A real Steam App 480 search created a room and started one human plus three bots after 22.19 seconds including discovery/creation; leaving closed the room. Voice roster screenshots use synthetic peers; two-account Internet voice remains unverified. Final art integration/build evidence is recorded in docs/AGENT_COORDINATION.md.

Latest table-polish follow-up: held-card metadata repaints preserve staggered deals; Deck captions clear the jug and Poker cards clear inner-seat risks; spectator voice controls explain eligibility and require fresh opt-in on taking a seat. All 19 focused cases passed, followed by four final HUD checks. New delivery and visual evidence: docs/AGENT_COORDINATION.md (TheRacket-TablePolish).


## House lights, glasses and music — 2026-12-01
Original Blender shot glasses replace the flat world sprites. Each of the six shared-tray glasses has a hollow shell, rolled rim/heavy base, separate amber volume/surface, a light-responsive transparent URP shader, and a physical tip toward the mouth. The initial ripple, shuffle/serve/sip timing, public per-player counters and privacy boundaries remain. Source: ArtSource/Props/v1/ShotGlass-v1.blend; builder: tools/art/build_shot_glass_v1.py. UI/phone shot counters stay compact icons.

The Devil's soft horns are vertically fitted below the foreground sign, which previously pushed their tips outside the camera frame. Reach still controls a small rise/scale/lean, using the existing latched lower-right hand source. The felt shader retains the same texture/tint and adds only a subtle cloth normal/roughness response; it can independently revert to ordinary URP Lit. No new Marketplace package, postprocess stack or lights were imported.

AdaptiveMusic retains the four liked tracks, raises excessive suspense/result ducking, and recovers stopped owned loops near their last sample after interruptions. It respects deliberate mute, jukebox-off and pause, and never replays old one-shots. House Wins is a fifth officially downloaded Suno Pro cue for public match completion; null/menu returns to Cheap Suits. The user explicitly approved one download credit, leaving15. Source/analysis/listening review/manifests are in ArtSource/Music/Suno, with reproducible -21LUFS loop preparation in tools/audio/prepare_house_wins.py. Exact validation/delivery is recorded in docs/AGENT_COORDINATION.md.
