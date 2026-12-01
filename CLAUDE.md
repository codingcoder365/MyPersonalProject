# CLAUDE.md — Liar's Den

You're picking up a project that already has a working, tested web prototype. Read this file first, then `docs/GAME_DESIGN.md` (rules), `docs/ART_DIRECTION.md` (look), and `docs/DECISIONS.md` (why things are the way they are).

## What this game is

**Liar's Den** is a bluffing party game set at a sleazy cartoon casino run by the Devil. Four seats at a table; empty seats are filled by bots. Lose a bluff and you take a turn with the Devil's revolver. Last one alive wins.

- **Two modes:** *Liar's Deck* (play cards face down and lie about them) and *Liar's Poker* (Texas Hold'em where you bet bullets instead of chips).
- **Three ways to play:** solo against bots; **couch/stream** (PC or TV shows the table, everyone plays from their phone's browser with a 4-letter room code, Jackbox style); and **online PC** (everyone on their own PC, via Steam).
- **Tone:** dark cartoon humor. Death is a gag (a "BANG!" flag pops out, you become a ghost), never gore. It must stay stream-safe.
- **Inspiration and legal line:** inspired by Liar's Bar (Curve Animation). The card-game mechanics are generic, but never use Liar's Bar's name, characters, art, or bar setting.

## Current status

- `reference/web-prototype/` is a complete, working version in plain JavaScript: both modes, bots, the revolver, solo, host-and-join with phones, a Node relay server. It was tested with 600 simulated games plus browser tests of a TV host with a phone and a host with a remote PC. Run it with `npm install && npm start` inside that folder.
- `reference/web-prototype/public/engine.js` is the **source of truth for the rules**. When this file and the docs disagree, the engine wins (and the docs should be fixed).
- `reference/web-prototype/tests/simulate.js` is the test harness to port.
- `reference/liars-den-single-file.html` is the same game as one HTML file (the claude.ai prototype).
- **Nothing exists in Unity yet.** You are starting the Unity version.

## Target stack

- **Unity 6**, URP.
- **Look:** a simple 3D room (the bar, the table, lights, a moving camera) with **2D characters, cards, and UI**. Characters are drawn art animated with 2D skeletal animation (Unity's 2D Animation package or Spine). See `docs/ART_DIRECTION.md`.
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
