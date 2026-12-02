# Phone fit and soundtrack refinement — 2026-12-02

The main phone play view reserves room for the private cards and primary actions, with optional controls in an Options drawer. Existing art and gameplay rules are preserved. Crooked Smile take 2 adds one normal-table arrangement; the five original recordings are byte-identical. Returning calm/finale tracks resume their phrases. Revised fade durations and a fuller suspense bed retain the two-source limit and common .38 gain ceiling.

## Automated checks

- Phone Node suite: 85/85 passed against the imported Assets files.
- Browser fixture: 131 geometry/state checks passed across 375×667, 390×844, 360×740, 360×560, 844×390, 667×375 and 740×360. Primary controls fit without page scrolling; touch targets remain at least 44px. Includes selection, swap, Options, reconnect, tutorial and rematch. This fixture used a fake authoritative server.
- Full Unity Presentation run: 258/260 initially. One integration assertion still expected the old quiet suspense level; the other depended on editor focus when injecting Escape. After the volume assertion update, a complete run passed 259/260, with only synthetic input routing failing.
- Final focused Unity run: 23/23 passed after test-scoped input routing isolation, covering music phrase continuity, actual Crooked Smile playback, music reactions, online communication UI and TableController's real phone sockets. The test verifies an actual queued Escape edge and restores all input settings; gameplay input code is unchanged. Counts overlap with the full run and must not be added together. A single clean 260-case run was not obtained after this final test-only correction.
- One repeat run was interrupted by a Unity Test Framework NullReferenceException during an assembly reload. No game source hook was found causing it; this is recorded separately from test assertion failures.
- New loop: PCM16 stereo 48kHz, 60.722958 seconds, -21 LUFS, -8.074 dBTP, no nonfinite samples or silent 100ms blocks. All five original track SHA256 hashes match the pre-import snapshot. The offline transition audition peaks at -15.484 dBFS with zero clipped samples.
- Suno's listening model found no audible defect in the edited loop wrap or final eight-transition audition. This is model review of source/offline audio, not human listening or recorded Unity output.

Detailed local reports are under ignored `work/phone-fit/` and `work/music-refinement/`; source/edit provenance is under `ArtSource/Music/Suno/`.

## Remaining distinction

These checks do not establish physical iPhone/Safari behavior or a native Windows playthrough. Windows App Control blocked an earlier new executable; no bypass was attempted. The original family-playtest freeze has not been reproduced or confirmed fixed. Live-room and package results are recorded below when complete.

## Live Unity room and phone pages

Two isolated touch-enabled Edge contexts connected to the actual Unity LAN server and completed Deck, Poker and Shifty/First Out using the phone UI. All 21 mode×viewport combinations passed full primary-control containment and zero page-scroll checks. Selection, optional card-pack changes, host-only tutorial continuation, same-seat offline reconnect, authoritative Poker swap, legal match completion, scores and host rematch passed. First Out verified a five-card play/reveal and accepted final challenge, followed by a fresh deal without adding a match win or punishment. No browser JavaScript errors were recorded.

Two harness assumptions were corrected without changing runtime code: a state update could detach a card between separate browser queries, and the five-card player could be the guest rather than the host. Null element bounds now receive bounded locator re-resolution; genuine out-of-bounds geometry still fails immediately. Normal touch actionability and before/after no-scroll checks remain. Evidence is in `work/phone-fit/live-summary.json`, the original Deck/Poker report and `live-unity-firstout-confirmed/live-report.json`.

At the end of live play, Unity had one active AudioListener, music enabled and unmuted, and Cheap Suits playing at .30 on one of the two loop sources; the other source was stopped. Original punishment and music preferences were restored after the run. This verifies runtime state, not human audible quality on the exported Windows player.

## Windows delivery

Windows D3D11 build succeeded from 10:52:08 to 10:53:41 UTC with 0 errors and 185 warnings in the installed inference/Sentis compute shaders. Delivered `C:/Users/ghosh/Downloads/TheRacket-PhoneMusic/TheRacket.exe` and `C:/Users/ghosh/Downloads/TheRacket-PhoneMusic.zip`; older Downloads copies remain. The ZIP contains 410 entries, passed CRC validation, and every packaged phone file matches the current source. Source freshness was checked against build start.

Archive size: 365,145,073 bytes. SHA256: `74a083fc29aeb025600a3299d898f20443116708383d51d2e7487cea35346afb`. The new executable was not launched to work around the earlier App Control block; native and physical-phone verification remain outstanding.

## Follow-up: the user heard an abrupt stakes rise

The prior audition and functional tests did not establish subjective smoothness for every live interruption. The follow-up separates ordinary rising risk (3.2-second Held Breath entrance) from an urgent public scene (1.05 seconds), preserves a nonurgent existing overlap, removes the .16-second forced handoff and softens the spin duck attack. Urgency during the same slow tense entrance accelerates its remaining fade from the current weight and sample position, without replaying the opening. Recordings, public-state rules, finale timing, mix ceiling and final duck levels are unchanged.

All 48 focused music tests passed, including two new regressions for gradual risk during an existing overlap and repeated urgent snapshots during the same incoming phrase. These measure actual Unity AudioSource playback, mix weights, sample progression, volume bounds and completion. Local `work/music-transition-followup/before.wav` and `after.wav` use identical source positions with the respective envelope equations: stakes rise at 6 seconds and spin ducking at 14 seconds. They are offline auditions, not captured Unity output; both peak at -16.512 dBFS with no clipping. No additional Suno generation or download was used.

The follow-up Windows D3D11 build succeeded at 11:33:47 UTC with 0 errors and 0 warnings. The earlier native-player and physical-phone limits still apply.

Delivered `C:/Users/ghosh/Downloads/TheRacket-SmoothMusic/TheRacket.exe` and matching ZIP, preserving earlier builds. ZIP: 410 entries, 365,145,302 bytes, CRC passed and packaged phone files unchanged/matching. SHA256: `175acbea86d3450f4049f61dc2cfa0b70b2764dae70a91877e6c76592ef6394d`.
