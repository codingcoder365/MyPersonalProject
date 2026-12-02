# Liar's Den — Game Design

The web prototype's `engine.js` implements everything here. If you change a rule, change it there (or in the C# port) and update this doc.

## Core loop

Four seats at the Devil's table. Humans take seats 0..n-1, bots fill the rest. Each mode is a loop of: bluff → someone gets called or loses → that player pulls the revolver → next round. A game ends when one player is left alive, or when no humans are left alive ("The House wins").

## The revolver

### Liar's Deck: 6-chamber, persistent per player
- Each player has their own revolver for the whole game, with one bullet in a random chamber.
- Every pull you survive advances the chamber, so your odds get worse: 1 in 6, then 1 in 5, then 1 in 4… The 6th pull is certain death.
- Seats show remaining chambers as dots plus "1 in N to die".

### Liar's Poker: 8-chamber, reloaded every hand
- Bullets are your bet. You load as many bullets as you bet that hand, spin, and pull once. Death chance = bullets / 8.
- Fully loaded (8 bullets) the gun **jams 5% of the time** (95% death). This matches Liar's Bar's poker mode.
- Bullets reset every hand.

### The pull scene (both modes)
1. Overlay: "<name> got caught lying / called it wrong / folded / lost the showdown. Odds: …"
2. **Spin** stage, about 1.7–2.3 s: gun and victim shake, cylinder clicks.
3. **Result** stage, about 2.1 s: either `*click*` (or "It JAMMED!") or the cartoon gag: a "BANG!" flag pops out of the barrel, the victim turns into a ghost 👻 and floats up, and a death line plays ("See you downstairs.", "The House collects.").
4. Survivors say a survive line in a speech bubble. Phones vibrate when you die.

## Mode 1: Liar's Deck

- **Deck:** 6 Kings, 6 Queens, 6 Aces, 2 Jokers (wild) = 20 cards. Each living player is dealt 5.
- **Optional Shifty Deck:** the host can choose this preset before starting. Each round randomly assigns 4, 6 and 8 copies to Kings, Queens and Aces, plus the same 2 Jokers. The full deck still has 20 cards and each living player still gets 5. The TV and phones disclose the full deck mix; they never disclose which cards are undealt when fewer than four players remain. Standard is the default, and the preset does not affect Poker or punishment odds.
- **Optional First Out:** play up to all 5 cards. When a play empties your hand, the next player must call Liar or accept your round win. Acceptance announces the winner and starts a fresh deal; a challenge uses the normal reveal and punishment. Emptying a hand never skips the final challenge or wins the whole match. Classic keeps its existing 1–3-card rule.
- **Table card:** each round picks Kings, Queens, or Aces at random. Every play is a claim that the cards are the table card.
- **Your turn:** play 1–3 cards face down claiming they're all the table card, **or** call "Liar!" on the previous play.
- **Truth:** a card is truthful if it matches the table card or is a Joker. A play is a lie if *any* card in it isn't truthful.
- **Call resolves:** reveal the cards. Lie → the player who played takes the gun. Truth → the caller takes the gun.
- **Out of cards:** if it's your turn and you have no cards, you **must** call liar on the previous play. (Our rule. In Liar's Bar, when everyone else has emptied their hand the last player is auto-forced to call; ours is a simpler version that always terminates.)
- **Next round:** fresh deal and new table card. The loser starts if they survived; otherwise the next living player.

## Mode 2: Liar's Poker (Texas Hold'em with bullets)

Researched from Liar's Bar's poker mode (added June 2025, rebalanced July 2026). Their exact numbers aren't public, so items marked *(our guess)* are tunable.

- **Deal:** each living player gets 2 private cards; 5 community cards are dealt face down.
- **Ante:** everyone starts the hand with 1 bullet bet.
- **Betting rounds:** pre-flop, flop (3 cards shown), turn (4th), river (5th): **4 decision rounds** *(our guess)*. In each, every player still in acts once, starting from the hand's starter.
- **Actions:**
  - **Call:** +1 bullet to your bet (max 8).
  - **Fold:** you're out of the hand, and at the end of the hand you pull with the bullets you've bet. *(Our guess: folders pull at the end of the hand, not immediately.)*
  - **Coward's fold:** fold without pulling at all. **Once per game.**
  - **All in:** your bet becomes 8. Every other player still in must **match** (bet becomes 8) or fold (or coward's fold). After that, the rest of the board is revealed and it goes straight to showdown.
  - **Switch:** swap one of your 2 cards for a new one. **Once per hand, only pre-flop or on the flop, not after an all-in** *(our guess)*. Doesn't end your turn. Everyone sees that you switched.
- **Showdown:** best 5-card hand from your 2 + the 5 community cards. Standard poker rankings, Ace counts low in A-2-3-4-5. Ties split (all tied players win).
- **Who pulls:** every showdown loser (with their bet), plus every normal folder (with their bet). Winners and coward-folders don't pull. If everyone else folds, the last player wins the hand without a showdown.
- **Next hand:** starter moves to the next living player after the previous starter.
- **Your-best-hand helper:** the player's UI always shows their best current hand ("Your best hand: a pair of Kings").

## Bots

Three personalities. `bluff` makes them lie and gamble more; `suspicion` makes them call more.

| Bot | Emoji | bluff | suspicion | Personality |
|---|---|---|---|---|
| Lucky Lou | 🐀 rat | 0.50 | 0.04 | Chancer, small-time hustler, talks fast |
| Madame Vex | 🐍 snake | 0.25 | 0.12 | Fortune-teller diva, reads souls, calls a lot |
| Big Tony | 🐷 pig | 0.65 | −0.04 | Mob tough guy, reckless, easily insulted |

Avoid ethnic or national stereotypes in their voice lines (Tony is a generic tough guy, not an Italian caricature).

**Deck bot logic:** if it can't possibly be true (claims by others exceed the truthful cards the bot can't account for: 8 truthful cards total minus the bot's own), always call. Otherwise call with probability `0.16 + 0.13*(cardsPlayed-1) + 0.4*(othersClaims/maxPossible) + suspicion`, +0.2 if the bot holds no truthful cards, +0.1 if the accused just emptied their hand, clamped to 0.05–0.92. When playing, keeps available truthful cards together without adding a false card. Classic varies the honest group from 1–3; First Out plays the complete available truthful group, including a fully truthful finish. With no truthful cards, bluffs 1–2 cards; personality and public survived-shot risk influence the group size.

**Poker bot logic:** estimates win chance by simulating 220 random deals of the unknown cards (Monte Carlo). Folds if win chance is below `(1/playersIn) * (1.05 - bluff*0.5) * (1 - (bet-1)*0.12)` ± noise, using the coward's fold if win chance < 0.3 and bet ≥ 2. Goes all in from the flop on with win chance above ~0.78 (sometimes as a bluff). Facing an all-in, matches if `(1-win)*0.95*(1-bluff*0.35)` is less than `bet/8 + 0.1` ± noise. Often switches a low unpaired card pre-flop.

Each bot has voice lines for: play, call, caught, survive. Humans get short defaults ("LIAR!", "Phew.").

## Timing (milliseconds, from the engine)

| Event | Time |
|---|---|
| Bot thinking | 900–1800 |
| After any action | 650 |
| Pause after "Liar!" before reveal | 1100 |
| Deck reveal on screen | 2800 |
| Poker showdown on screen | 3800 |
| Revolver spin | 1700 + up to 600 |
| Revolver result | 2100 |
| New round | 1000 |
| Poker stage reveal | 1100 |
| Everyone-folded message | 1400 |

## Multiplayer design

- **Menu:** Play solo · Host a game · Join a game, plus a mode toggle (Deck / Poker).
- **Hosting:** shows a big 4-letter room code. One switch: **"I'm playing on this screen too"**.
  - Off = **TV / stream mode**: the screen is just the table; everyone plays from phones.
  - On = **online style**: the host plays on their own screen; others join from phones or PCs.
- **Joining:** room code + name (max 12 characters) + tap-to-cycle avatar emoji. Waiting screen lists who's in.
- **Seats:** max 4 humans. Extra joiners watch as spectators (they see the spectator view).
- **Disconnects:** a player who leaves mid-game is replaced by a bot (their name gets 🤖).
- **"Play again"** returns everyone to the lobby.
- **Phone UI:** only your own hand and big buttons, plus a compact view of seats and table. Big tap targets.

## Parked ideas (discussed, not built; base game first)

- Ghosts haunt the table: dead players can mess with one player's view, whisper fake tips, or bet on who dies next.
- Side bets on who loses the next call (players and stream audience).
- A random "chaos rule" each round ("bids can't be even", "everyone passes a card left").
- Earnable dirty tricks for surviving a pull: marked card, swap a card, force a re-bid.
- Stream chat voting on chaos rules; audience joins as an "extra" player.
- Character passives (e.g. one character peeks at one card per round).
- Bot voice and speech: text-to-speech voice lines.

## Business and launch notes

- **Steam Direct fee:** $100 per game, recouped once the game earns $1,000 (verify current terms).
- **Wishlists before launch** decide a launch. Start sharing short clips (TikTok, YouTube Shorts) early; the revolver moment is the hook.
- **Playtest first:** itch.io or Discord groups, watch whether people ask to play again.
- **Steam AI disclosure:** required for AI-generated content.
- **Hook needed:** "Liar's Bar but X" alone isn't enough. Our differentiators: phone controllers with no install (couch and stream play), a distinctive 2D-characters look, Hold'em-with-bullets plus Deck in one package, and bots so lobbies are never empty.
- **Reference point:** MOUSE: P.I. For Hire (Unity, April 2026) sold about 730,000 copies in its first month and recouped its costs, largely on the strength of a distinctive art style shared for years before launch. It was a full studio with a publisher; use it as proof that a distinctive look sells, not as a sales target.
