# Family playtest follow-up — 1 December 2026

The family liked the art and animation. Their expectation of Indian Bluff explains some of the Liar's Deck confusion; it does not establish that the mode should be replaced. The existing rules and punishment odds remain intact.

## Confirmed findings and changes

- The standalone saved `racket.jukebox` preference was 0. Sound effects can remain on independently. A persistent Music control now shows on/off/master-muted across menu, lobby and game, and tracks the physical jukebox. Existing preferences remain respected.
- Deck bots explicitly appended a false card to an honest group. They now keep available honest plays intact; First Out uses the whole truthful group. Forced bluffs retain personality and public-risk variation.
- Poker did not explain why Swap was unavailable. It now states the specific restriction, puts the optional swap before turn-ending actions, and says it keeps the turn. A stale picker callback could send an illegal switch; it is guarded. No legal later-seat pre-flop/flop rejection was reproduced.
- The first readability pass made names larger and added persistent public counts. The user rejected that presentation as too crowded. Claude now owns the table cleanup; the nameplate/dealer-layout changes are pending separately from the reliability checkpoint.
- The one-page lesson explicitly distinguishes fixed-rank Deck, Classic's empty-hand rule, First Out's round win, and an own-turn Poker swap.

## Freezes: evidence and limits

Preserved the family GameNight Player.log and Player-prev.log before testing. The player used Direct3D11 on AMD Radeon 880M. No managed exception or crash stack appeared. Unity repeatedly reported broken vsync/frame statistics. Relevant Windows Application/System events and crash folders supplied no crash report. These logs do not establish a freeze cause.

At investigation time free memory fell below 1 GiB of 32 GiB. Two editor windows and four asset-import workers were resident, plus the earlier game and unrelated applications. This is a present-time pressure observation, not proof of conditions at each family freeze. Unrelated applications were left alone.

Unity documents that targetFrameRate is ignored while vSyncCount is nonzero: [Unity 6000.6 Application.targetFrameRate](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/application/targetframerate). The diagnostic mitigation switches to a 60 fps software cap only if Unity reports its exact broken-vsync warning. It is not a claimed crash fix.

The host transport already queues writes on background threads; no gameplay-thread socket write was found. A separate reproducible recovery defect was fixed: a hello received within the 10-second grace can sit in the event queue while the main thread is stalled, then be incorrectly expired using processing time. Trusted receipt timestamps and bounded pending-hello reservations now preserve timely returns. Isolated late arrivals still expire; wrong-code and late competing hellos cannot inherit a reserved private seat. Main-thread processing stays at 256 events per frame, pending messages/hello lookahead at 512. This is a post-stall seat-recovery fix, not a demonstrated cause of the PC stall.

Diagnostics stay in two 256 KiB files under the game's persistent Diagnostics folder. They contain no cards, names, room codes, tokens or predicted outcomes. They can miss native graphics warnings emitted before BeforeSceneLoad; they cannot guarantee a usable record after a process-wide crash.

## Validation

- Core 107/107 passes, including 11 new bot-policy cases and 80 seeded complete mixed-table matches.
- Net + Steam 223/223 passes, including 16 receipt/deadline/backlog/competing-hello regressions.
- Phone 83/83 passes, including later-seat swap and stale picker/reconnect behavior.
- The reliability-only Git checkpoint was compiled separately with the pending table UI reverted to HEAD in a scratch snapshot. All 8 runtime/test assemblies and all 4 standalone-development runtime assemblies compiled; 189 snapshot source/phone files matched the index. No dependency on Claude's pending UI helpers remains. This compilation does not substitute for executing the Windows player.
- Presentation 232 cases: 231 passed initially. The one new caption fixture checked before the first prop Update/LateUpdate; it now waits for the actual shuffle phase. The focused 25-case rerun passed, including all 8 readability cases and real phone-host/controller checks.
- Two isolated mobile-size Edge browser contexts on the LAN address completed Classic Deck, Poker and Shifty/First Out, private-hand reconnect, tutorial, swap, full-five-card reveal, accepted round win, scoring and rematch with no JavaScript errors. This does not substitute for physical iPhone/Safari Wi-Fi testing.
- Four-seat screenshots checked card/name separation, but the user's subsequent screenshot showed the overall table remained too crowded. Spatial separation alone did not satisfy the visual goal. Claude owns the replacement layout. The optional Devil lesson keeps Music/Fullscreen clear of Next and Skip.

## Windows build and remaining verification

Windows D3D11 build succeeded at 2026-12-02T03:20:11Z with 0 errors and 0 warnings. A separate copy is at `C:/Users/ghosh/Downloads/TheRacket-PlaytestFixes/TheRacket.exe`; previous builds remain untouched. The matching ZIP has 398 entries, passed CRC validation, and has SHA256 `070c86e044f825713330bca2062462b76cb45710a23a03e9a81457831d4ee6c4`.

This is an intermediate reliability build: it still contains the rejected table layout. Windows Application Control blocked its launch with "An Application Control policy has blocked this file." No alternative launch or policy override was attempted. Consequently the planned exported-player repeated-match run, audible music verification and new diagnostic-file verification were NOT completed. Do not describe the freeze as fixed or this build as fully playtested. The editor phone runs above are the available end-to-end evidence.

The user clarified that Indian Bluff's "swap" means changing the claimed rank and explicitly said the game need not adopt it. The current fixed-rank rules remain; teaching describes that distinction. No new rule redesign is underway.
