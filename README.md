# The Racket

Unity 6 bluffing party game set in a dilapidated barn casino: Liar's Deck and Liar's Poker, solo or with phone controllers on the same local network. Formerly titled Liar's Den; internal project paths retain that name. The main game, table, and authoritative rules run in Unity. Phones use the locally served controller page.

The menu's **Cards** button cycles Classic, House illustrated, Moonshine and Gilded. Classic remains the default; the two new themes preserve conventional ranks, suits and courts with matching patterned backs. **Meet the cast / choose avatar** browses all 14 matching Blender characters and selects a solo avatar. Right-drag to look around the table; Home recenters. Click the service bell for bad advice, toss the decorative lucky dice, or click the jukebox to toggle music. Phone selections lift only card backs in the Unity view; private card identities stay on their owner's controller.

The Suno soundtrack, character acting and room lighting follow public stakes. Three edited instrumental loops cover the lobby, normal play and sustained danger, with smooth track changes. The room holds its breath during a revolver spin and releases after the result. The sound button controls music, effects and thunder together; the jukebox controls music independently. Cosmetic reactions never inspect hidden hands or advance the rules.

The default **Moonshine** punishment uses the same odds as the revolver: take the house pour, survive with a cough, or become a ghost in a green skull cloud. The host can choose **Revolver** instead before a match. Phones follow that choice. Thunder and effects have conservative levels, overlap limits and mute cleanup.

## Play in Unity

1. Open this project (or run `tools/open-unity.ps1` to explicitly use Direct3D11 after a graphics-driver crash) and `Assets/LiarsDen/Scenes/Solo.unity`, then enter Play mode.
2. Choose a mode and **Play solo**, or choose **Host a game**.
3. For hosted play, connect phones to the same Wi-Fi/network, open the address shown in the Unity lobby, enter its room code and a name, and tap **Join**.
4. Leave **I'm playing on this screen too** off for a public TV view. Turn it on to play seat 0 from the PC; that screen will show the host's own hand.
5. Press **Start game** in Unity. Bots fill empty seats; extra guests watch. **Play again** returns the room to its lobby. **Leave** closes it.

If Windows asks, allow Unity on your trusted private network so other devices can reach the lobby. No port-forwarding is needed. Guest Wi-Fi/client isolation can prevent phones reaching the PC. A phone has ten seconds to reconnect before a bot takes its seat; after expiry it watches until the next game.

The host tries ports 3000–3009. Always use the URL shown in the lobby. `localhost`/`127.0.0.1` are useful for testing on the host PC only, not for phones.

## Verify changes

- Unity Test Runner, **EditMode**: `LiarsDen.Core.Tests` and `LiarsDen.Net.Tests` (rules, simulated games, private wire views, room lifecycle, real HTTP/WebSocket sockets).
- Unity Test Runner, **PlayMode**: `LiarsDen.Presentation.Tests` (the actual Solo scene, menu/lobby, four WebSocket phones, public HUD updates, host play, rematch, shutdown, and solo modes).
- From the project root: `node --test tests/phone-controller.test.cjs tests/phone-ui-selection.test.cjs` (reconnect, stale callbacks, selection privacy and cosmetic packs; no npm install needed).
- `python tools/audio/build_racket_music.py --check` checks the original fallback score.
- `python tools/audio/prepare_suno_loops.py --check` verifies licensed loop hashes, duration, -21 LUFS loudness, true peaks and wrap samples (requires numpy, scipy, soundfile and pyloudnorm).

## Project notes

- `CLAUDE.md`: architecture, current milestone, and working agreements.
- `docs/GAME_DESIGN.md`: rules; the prototype's `engine.js` is the rules oracle.
- `docs/ART_DIRECTION.md`: the deferred visual pass, including the latest charm/readability and eight-direction sprite ideas.
- `docs/DECISIONS.md` and `docs/CONTENT_SOURCES.md`: technical choices and content provenance.
- `reference/web-prototype/`: original runnable web prototype, retained as a reference.

The current visual pass includes original Blender cast renders, barn scenery, traditional card packs and three licensed Suno background themes, plus original synthesized effects/result cues. Physical-phone playtesting, exported-player QA, a human music listening review and Steam online PC networking remain outstanding release work.
