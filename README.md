# Liar's Den — handoff package

Drop the contents of this folder into the root of your new Unity project, then open Claude Code there.

- `CLAUDE.md` — read automatically by Claude Code. Project summary, architecture, build order, rules for working on this repo.
- `docs/GAME_DESIGN.md` — exact rules for both modes, the revolver, bots, timing, multiplayer, parked ideas, launch notes.
- `docs/ART_DIRECTION.md` — brief for your artist: 3D room + 2D characters, three style directions, cast, the revolver storyboard, deliverables.
- `docs/DECISIONS.md` — what we decided and why.
- `reference/web-prototype/` — the working web version (Node). `npm install && npm start`, then `node tests/simulate.js` for the engine tests.
- `reference/liars-den-single-file.html` — the whole game in one file; open it in a browser for solo play.

A good first message for Claude Code: "Read CLAUDE.md and the docs, then do step 1 of the build order: port engine.js to C# in Assets/LiarsDen/Core with NUnit tests ported from tests/simulate.js."
