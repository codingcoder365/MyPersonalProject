# Game night quick start

**Latest test build:** `Downloads\TheRacket-PlaytestFixes\TheRacket.exe`. This intermediate build still has the crowded table UI; Claude's cleanup is pending. Windows Application Control blocked the automated launch, so its exported-player checks are incomplete. The previous `TheRacket-GameNight` build remains available.
If Windows asks about the firewall for this new build, allow **Private networks**. Keep every phone on the same home Wi-Fi, not a guest network with device isolation. Try one phone join before everyone sits down.

## Set up (2 minutes)

1. Plug the PC into the TV, open `TheRacket.exe`, press **F11** for fullscreen if needed, and turn the TV sound up. Check both **Sound: on** and **Music: on** at the top.
2. On the menu, click **Host a table**. The TV shows a QR code and a room code.
3. Everyone joins on their phone over the **same Wi-Fi** (not mobile data): scan the QR code, type a name, tap **Join**.
4. **The first phone to join is the host.** The host's phone has the settings:
   - **Game:** Liar's Deck (start here) or Liar's Poker.
   - **The House's punishment:** Moonshine (default) or Revolver.
   - **Deck preset:** Standard (6 Kings, 6 Queens, 6 Aces, 2 Jokers) or Shifty Deck (4/6/8 ranks randomly assigned, plus 2 Jokers). Counts describe the full 20-card deck.
   - **Round rules:** Classic (play 1–3), or First Out (play up to 5; your last play gets a final challenge or an accepted round win).
   - **Fill empty seats:** *Bots* (any number of people) or *Friends only* (needs 2–4 phones).
   - **Quick rules:** leave on for the first game.
5. The host taps **Start · quick rules first**. The rules appear on the TV and every phone says *Look at the TV*. Read them together,
   then the host taps **Everyone ready? Continue**.

## How to play Liar's Deck (say this out loud if anyone's lost)

- The TV shows the **table card** (Kings, Queens or Aces). Every play claims that rank until the fresh deal; you do not change it on your turn. Jokers count as that rank.
- On your turn, pick **1–3 cards** on your phone and **claim** they're all the table card. You can lie.
- The next player either plays their own cards or hits **LIAR!**. The cards flip on the TV:
  if anyone lied, the liar drinks; if not, the accuser drinks.
- Drinking: the Devil spiked **one of your six shots**. 1 in 6, then 1 in 5… Get the spiked one and you're out.
- In **Classic**, emptying your hand is not a win: when your turn returns, you must call LIAR. In **First Out**, the next player gets a final challenge or accepts your round win. **Last one standing wins the match.**

## Poker swap reminder

Swap is optional **on your turn**, before Call/Fold/All-in. It randomly replaces one private card and keeps your turn. You get one swap per hand, only pre-flop or on the flop, before any all-in. The phone states why it is unavailable.

## Between games

- The host's phone has the rematch button; scores carry over between games in the same room.
- Placement points count opponents outlasted. Night awards celebrate calls, bluffs and survival; expand **Night awards** on your phone to read all of them.
- A First Out round win starts a fresh deal; it is not a match win. The last survivor still wins the match.
- Try one **Revolver** game and one **Liar's Poker** game later in the night, and see which gets the bigger reaction.

## If something goes wrong

- **Phone disconnected:** reopen the page or rescan the QR code within **10 seconds** to keep your seat.
  After that, a bot takes over (or, in *Friends only*, that player forfeits the game).
- **Someone joins late:** they can scan in and watch, then play the next game.
- **No music:** check **Music: on** and **Sound: on** at the top. The room jukebox changes the same Music setting. **Music: muted** means the master Sound switch is off.
- **Totally stuck:** **Leave**, then **Host a table** again. Everyone rescans the new code. If the PC itself freezes, keep `Player.log` and the `Diagnostics` folder from `%USERPROFILE%\AppData\LocalLow\DefaultCompany\The Racket` before the next run. The freeze cause is still under investigation.

For what to watch and ask during the night, see `docs/PLAYTEST_KIT.md`.
