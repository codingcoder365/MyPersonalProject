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

## Automatic trigger follow-up

The user narrowed the freeze to the moment of firing and confirmed that the whole scene stopped moving. Normal Deck and Poker already schedule the trigger automatically after 1.7–2.3 seconds; no phone action, click, or animation callback is required. The optional local guided tutorial deliberately waits for Next at its first explanation; regular phone rooms do not use that gate. No indefinite Core punishment wait was found.

A concrete cold-work path existed at the reported moment: a public shot result changes several characters' expressions, and CharacterView.Update could synchronously load each new texture and build a tight sprite mesh/physics outline. Moving actors now use at most two asynchronous resource requests, retain their prior frame while a pose loads, and prepare only the selected actor's current-direction five poses. Completed abandoned requests drain; missing frames are cached. Sprites retain their artwork/pivot/scale but use a four-vertex rectangle and no physics shape. A new CharacterArt diagnostic tag identifies this stage if a stall recurs. The rules and shot timing are unchanged.

This removes known synchronous reaction work; it does not prove the cause of the original freeze. In particular, Unity excludes Resources-folder textures from its asynchronous GPU upload pipeline, so LoadAsync alone cannot guarantee hitch-free GPU integration. [Unity texture loading requirements](https://docs.unity.com/en-us/engine/6000.6/manual/materials-and-shaders/textures/texture-loading/loading-textureand-mesh-data-introduction/make-compatible).

Validation: all 24 new automatic-trigger/long-stall/disconnect cases passed in Unity EditMode, and all 37 focused PlayMode cases passed (real async reaction loading, diagnostics, revolver sequence, cast/roster/verdict, controller and phone-host regressions). The original native freeze has still not been reproduced. Separate current-dependency imports of Unity AI packages occurred during this work; those package edits are external to this checkpoint.

A stable editor run with two isolated mobile browser clients completed one Deck and one Poker match with Revolver, including first-phone offline/rejoin, private-hand restoration, a Poker swap, scoring and rematch; no browser JavaScript errors. The public-pull observer saw 4 resolved shots across 759 editor updates; its maximum update interval during those sections was 49.6 ms. This is editor-update timing, not a standalone GPU profile. An earlier four-seat run was discarded after a parallel script restore caused an editor domain reload and cleared the session; it is not evidence of a shipped-player freeze. Evidence: work/playtest-browser/trigger-editor-stable/live-report.json.

## Firewall check

Read-only inspection found two enabled inbound Allow rules for the family's GameNight executable on Private networks, and the current network is Private. Blocked-traffic logging was off, so these present settings do not prove the firewall state at the time of the playtest. No firewall settings were changed. The later PlaytestFixes launch refusal is separately recorded by Windows Code Integrity events 3033/3077 as a signing-policy rejection; it occurred before gameplay. Firewall filters network traffic, while App Control governs executable trust: [Windows Firewall](https://learn.microsoft.com/windows/security/operating-system-security/network-security/windows-firewall), [Windows App Control](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/app-control-for-business/appcontrol).


## Updated Ruby/UI Windows checkpoint

Ruby's requested sculpted silhouette and fitted neckline are imported in all 40 direction/expression frames and the matching phone portrait. All 55 historical Blender models and 41 image metadata files retain their prior hashes. Independent art review covered all 40 views; Unity's five existing roster/async-loading tests passed, with actual lineup/table captures under Captures/ruby-v4. These are visual/loading checks, not a new network soak.

Claude's completed compact icon toolbar, concise deck fact and animated/sounded emotes are also integrated. His initial focused Presentation run passed 83/83; after renderer and spark-spacing corrections the affected runs passed 11/11 and 14/14. Root's review caught sound tails surviving Mute emotes/leave; Claude added isolated social-voice cancellation and its regression, with the final focused rerun passing 20/20. Those runs overlap and must not be summed as unique coverage. Human listening of the new short synthesized emote sounds is still unverified.

Windows build succeeded at 2026-12-02T04:46:39.4876747Z with 0 errors and 185 shader warnings. The warnings resolve to the installed Unity AI inference package (Sentis pixel/compute shaders); none is a project C# compilation error. External Unity AI package/configuration edits remain in the shared working tree, preserved outside Codex's commits.

Separate delivery: `C:/Users/ghosh/Downloads/TheRacket-RubyRefinement/TheRacket.exe`, plus `TheRacket-RubyRefinement.zip`. The archive has 410 entries, passed CRC validation, and every packaged phone file matches the source hash. ZIP SHA256: `52a015ecd6b38aa16ef1a6aaaa55261874958e05413aa306369b79b15854d72e`. Earlier downloads are preserved. This includes the automatic-trigger reaction-loading change, compact seat tags and the completed toolbar/emote pass.

No new native-player launch was attempted after the previous Windows App Control rejection; no policy bypass was used. The original family freeze is still not reproduced or confirmed fixed. The stable two-phone editor run and trigger regressions above remain the available runtime evidence.
