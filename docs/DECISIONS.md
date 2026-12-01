# Decisions log

What we decided while prototyping, and why. Newest last.

1. **Party game with Jackbox-style phones + Steam.** Phones join by room code in a browser (no install). Online play is PC-only; phones are for couch and stream play.
2. **Don't clone; need a hook.** The market has many Liar's Bar clones. Differentiators: phone controllers, a distinctive 2D-character look, both Deck and Hold'em-with-bullets, bots so lobbies are never empty.
3. **Theme: the Devil's casino.** Dark cartoon humor, not PG-cute (an egg-carton "roulette" idea was rejected as too tame), but not gore either, so streamers stay safe.
4. **Liar's Poker means Liar's Bar's version.** The first two attempts were wrong: a dollar-bill serial bidding game (that's the traditional bar game, but it plays like Liar's Dice) and a poker-hand bidding game. The final version is Texas Hold'em where you bet bullets, matching Liar's Bar's mode. Some details are our guesses (see GAME_DESIGN.md).
5. **Keep the base loop simple first.** An earlier "full loop" pitch (ghosts, side bets, dirty tricks, chaos rules) lost the designer; those ideas are parked until the base game is fun.
6. **One shared engine.** All rules live in one UI-free, network-free engine (`engine.js`) used by solo, host, and every client. Ported to C# for Unity.
7. **Host-authoritative relay** in the web prototype. Private views go only to their owner. Known weakness: the host can see every hand in memory.
8. **Moving to Unity** (from an Electron plan) for art, animation, game feel, Steam tooling, and the Asset Store. The web prototype remains the rules spec, the test oracle, the phone controller, and a playable demo.
9. **Port the engine to plain C# first,** with its simulation tests, before any visuals.
10. **2D, then refined to 3D room + 2D characters.** Cheaper art, more distinctive than Liar's Bar's 3D first-person look, more readable on phones and streams, and AI helps more with 2D/UI work. A simple 3D room and camera add depth and drama for the revolver moment.
11. **Characters must be custom art.** Store assets only for tools, effects, sounds, UI scaffolding.
12. **Steam online via Steam lobbies and relay,** so there are no server bills for online PC play. Phones connect to the host PC over LAN.
13. **AI observation loop:** bot telemetry + recorded sessions reviewed by AI (Gemini takes video directly; Claude uses frames) + human judgment for feel.
