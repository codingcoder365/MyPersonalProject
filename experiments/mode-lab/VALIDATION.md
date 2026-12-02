# Mode lab validation — 2 December 2026

This is an isolated browser rules experiment. No Unity gameplay, phone assets, music or build files changed. Source hashes recorded in `baseline.json` still match. The existing Windows archive remains in Downloads and the source checkpoint is pushed as `playtest/pre-mode-experiments-2026-12-02`.

## Engine and policy tests

`node --test engine.test.cjs`: **17 passed, zero failures**. Includes four-round completion, final claims, caught-card return, cap handling, invalid-action atomicity, detached private views, simultaneous exposure privacy, raise requeue, bounded wagers, tied pot settlement, conserved cards and deterministic replay. Bots receive their own views and separate random streams. Direct classic-script loading is tested as well as Node loading.

`node simulate.cjs`: **61,000 completed matches, 244,000 hands, 2,732,786 decisions**. Five hundred deal seeds are reused across all unique orderings of each tested policy lineup: twenty-four for four distinct policies, four for a three-plus-one lineup, one for a homogeneous table. These are paired comparisons, not 61,000 independent random deals. `simulation-results.json` records the exact engine hash, named policies, method and distributions. Assertions enforce legality, bounded termination, cards and chip accounting during the runs.

The results favor **testing Open Tab with people first**. In the selected mixed lineup, the balanced policy's win share varied from 34.26% to 36.56% across opponent orders. The corresponding Straight Face range was 0.63%–88.62%, so an opponent's willingness to challenge can radically affect another player's result. This is a warning about these rules and policies, not an estimate of human skill or fun. Straight Face also reaches its cap in 99.3% of all-challenge hands; passive/no-challenge tables tie every match. Its caught-final-claim/cap interaction can award the caught player a round win and is intentionally documented rather than hidden.

## Browser checks

`browser-check.cjs`: **32 checks passed, zero JavaScript errors**, using isolated Edge/Chromium contexts. It drives actual buttons/cards rather than advancing the engine directly.

- Both modes complete four-round solo and four-seat pass-and-play flows. The latter is automation driving configured human seats, not human playtester evidence.
- Private hands are absent from the DOM during handoff and bot turns; each revealed hand has the active seat's card count. The QA snapshot and exports contain public views only.
- Active hands fit at 1365×900, 390×844, 375×667, 320×568 and 844×390. Round results are also checked at the four smaller sizes. Header and primary controls remain reachable; card/button targets are at least 44px high. The public result area may scroll; private actions stay visible. Mobile safe-area/browser-toolbar behavior still needs real-device verification.
- Worked examples open and close; human hand hiding, bot pause/step, challenge reveal holds and explicit result continuation operate.
- Real emulated touch taps exercise card selection, primary submission and bot stepping in both modes.
- The feedback form and JSON download work. QA entered an explicit `AUTOMATED QA ONLY` marker; those test ratings are not research results and are not included in this package.
- Direct `file://` entry loads the engine and local artwork, supporting the no-install delivery. Default selection is Open Tab; the final packaged entry is checked separately after the source suite.

Machine-readable browser evidence: `browser-results.json`. Local screenshots are in the repository's ignored `work/mode-lab` folder. To rerun browser QA, start `node server.cjs` and run `node browser-check.cjs` with an installed `playwright-core`; `RACKET_PLAYWRIGHT_PATH` and `RACKET_BROWSER_PATH` can select existing installations. No dependencies are needed merely to play.

## What remains unknown

No actual people played these experiments during this task. The tests do not measure comprehension, enjoyment, conversation, rematch preference, real decision time or sales demand. No claim of strategic equilibrium or unique commercial novelty is made. A shared-device browser lab also differs from the polished phone-connected Unity game, so a human preference needs a later in-engine check.

The reported Unity freeze remains unconfirmed. This work did not complete an exported-player soak or a physical iPhone-plus-Android Wi-Fi session. Earlier Windows App Control blocking was respected; no policy bypass was attempted. Use `reliability-check.md` on an allowed Windows PC to collect the missing evidence.
