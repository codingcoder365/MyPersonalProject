# The Racket — two experiments

Open **index.html** in a browser. It works offline with the files beside it. Choose one human to play against three labeled bots, or two to four humans for **pass-and-play on one device**. Hand the device over behind the Ready screen. This lab is not an online server or the Unity phone room.

The existing Unity game and Windows export are preserved. These experiments test decisions and consequences with the current cast portraits; they are not a replacement for the barn, animations, music or full production interface.

Start with **Open Tab**. The policy tests found much stronger seating dependence in Straight Face, which remains here as a comparison, not a recommended replacement. See `VALIDATION.md` for what was actually checked.

## What to try

**Straight Face:** empty your hand, but convince the next player your last play was honest. Cards stay out after a challenge unless that particular claim was a lie. A mistake costs one point; a round win earns three. Everyone plays all four rounds. This tests whether keeping progress and limiting the consequence improves the experience without removing bluffing.

**Open Tab:** two cards, one you choose to show. The higher total wins; Ace is14. Check or raise the stake once; facing a raise, match or fold. Folding loses only what you already put in. No poker combinations or surprise extra punishment. This tests whether choosing what to reveal gives the table enough to argue about.

These are working names, not cleared commercial names. The proposed **Spiked Hold'em** label only makes sense if the final mode actually retains Hold'em. The existing Unity menus have not been renamed during this rules experiment.

## A useful 20–30-minute comparison

1. Try both experiments in a random order, ideally with the same people who tried the Unity build. Give one practice round before judging. Do not explain every possible strategy.
2. Ask each person what wins, what a wrong challenge/fold costs, and what they could do differently. Write down misunderstandings rather than correcting the answer for them.
3. Ask which version they want to play again **before** telling them our preferred idea. Ask what felt unfair, and whether removing elimination made it less exciting.
4. Use the optional local feedback/export controls if useful. Nothing is sent to a service. An automated bot match is not a human playtest; do not fill out ratings for bots.

For a direct baseline comparison, use the saved Unity game as well. The old JavaScript prototype differs from today's C# game and is deliberately not presented as an exact control. Do not compare a polished Unity scene against this simple browser layout and attribute every preference to rules: presentation and device sharing are confounds. A promising rule still needs a phone-connected Unity test.

## Reproducible checks

Node18 or later, no packages:

```text
node --test engine.test.cjs
node simulate.cjs
node server.cjs
```

The optional server listens only at `http://127.0.0.1:8794`. Directly opening index.html needs neither Node nor a server. Seeds reproduce deals for debugging; this self-contained local experiment is not a secure multiplayer implementation. Bots consume their own player view and separate policy randomness, not other hands or the future deck.

`simulation-results.json` records the policy/seed experiment. Synthetic results check rule completion, obvious strategy problems and turn counts; they do not establish enjoyment, human decision time, demand or sales potential. `SPEC.md` is the exact rules/API contract. `baseline.json` identifies the preserved export and code checkpoint. `reliability-check.md` covers the still-needed exported-build soak and mixed physical-phone test.

## Assets

Portraits are copies of this project's original Blender-derived cast renders in `Assets/StreamingAssets/phone/art/portraits`. No third-party character art was downloaded. Alfa Slab One and Barlow Semi Condensed fonts are reused from the project with their bundled OFL license files. There are no new music downloads, generated images or paid assets in this lab. Full game provenance remains in `docs/CONTENT_SOURCES.md` in the repository.
