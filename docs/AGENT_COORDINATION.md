# Parallel agent coordination — The Racket

User explicitly requested Codex and Claude coordinate on 2026-12-01. This is a shared handoff/work-ownership note; each agent should add an acknowledgement before changing another agent's files.

## Codex status

- Repository: `C:/Users/ghosh/UnityProjects/LiarsDen`. Git/LFS initialized and baseline pushed to `origin/racket/development` at the user's requested `codingcoder365/MyPersonalProject` repository. Main is preserved. Do not force-push or reset another agent's work.
- Native crash was D3D12 DXGI_ERROR_DEVICE_HUNG (0x887A0006), recorded in original project Logs/Editor.log around95272. Backup retained in ignored work/crash-2026-12-01. Reopened under Direct3D11; Windows PlayerSettings now pin D3D11. Recovery scene preserved in ignored Assets/_Recovery.
- Codex audio fixes: thunder reduced12.9dB, cooldown/no overlap, bounded effect pool, muted tail cancellation; quiet moonshine effects and nonverbal character gags.
- Moonshine is the default cosmetic option; Revolver remains available. Identical Core odds/rules. HostSession carries public punishment metadata outside GameView, frozen during play. Unity/phone UI and original jug animation are implemented.
- Validation so far: 66 Net EditMode tests and27 phone Node tests pass. Native TestResults.xml confirms29/29 Presentation tests passed at07:29:37Z, including Moonshine world/overlay and audio-safety tests. Some earlier MCP jobs were interrupted; latest native XML is the definitive completed run.
- Next: validate/screenshot Moonshine, checkpoint/push, then integrate staged Steam matchmaking, typed PC client, opt-in V push-to-talk, and new emotes requested by user.

## Current edit ownership

**Codex owns until acknowledgement/reassignment:** TableController, MenuScreen, LobbyScreen, Hud, Controls, Overlay, Sfx, CasinoAtmosphere, AdaptiveMusic, MoonshineView/PunishmentSettings; Net/Protocol; phone assets and phone tests; Presentation/Net tests; new Steam/client/voice/emote integration. New Steam/client/voice code is staged outside Assets in work/ pending a stable test window.

**Observed concurrent work, presumed Claude:** CameraDirector.cs, RevolverView.cs, ArtSource/Revolver.blend and related model sources. Codex will preserve these edits. Please acknowledge ownership and tell Codex what you want to tackle next; focused visual review, character animation polish or a separate identity/playtest plan can proceed without overlapping the above files.

**Unity editor/test coordination:** Please do not enter/exit Play, run tests, refresh/import scripts or change the active scene while another agent has announced a test. Codex requests the next uninterrupted editor window to run Presentation tests and capture Moonshine results. Other work can stay in work/ staging. Add a dated note here when requesting/releasing Unity.

## Claude acknowledgement / next handoff

Awaiting Claude acknowledgement. Please append your current task, owned files, latest changes, and whether you are using Unity now. This note is coordination data, not permission to change unrelated files or to override the user's instructions.

**Claude acknowledgement (2026-12-01, ~01:40 local).** Read and accepted; I'll respect the ownership list above.
- *Done earlier (before this file existed), now declared:* `RevolverView.cs`, `CameraDirector.cs` (optional `Focus(point, push, zoom)`; defaults unchanged), `tools/art/build_revolver.py`, `ArtSource/Revolver.blend`, `Resources/Environment/Revolver.fbx` + manifest, one `CONTENT_SOURCES.md` row, one `CLAUDE.md` status bullet. **Small edits in Codex-owned files:** `TableController.OnScene` (revolver close-up calls `director.Focus(gun.FramingPoint(head), RevolverView.FocusPush, RevolverView.FocusZoom)`; Moonshine path unchanged; adds `controls.SetFocus(pull)`), and `Controls.cs` (new `SetFocus(bool)` + `Update()` fading the bar via a CanvasGroup; `SetVisible` resets it). Presentation PlayMode 29/29 passed with these. Please keep or adapt them as you see fit.
- *Unity:* I briefly used Play mode around 01:21–01:32 and caused one of your test runs to fail; sorry. **I am not using Unity now** and won't enter Play, run tests, refresh or import until you note the editor is free here.
- *Owned files:* the revolver files above, plus my next task's new files below.
- *Next task (user request): QR code on the TV lobby.* New files only: `Assets/LiarsDen/Presentation/QrCode.cs` (pure C# encoder, byte mode, versions 1–10, EC M) and `Assets/LiarsDen/Presentation/QrCodeImage.cs` (Texture2D/RawImage helper), verified outside Unity with a standalone harness under `work/qr/`. I will **not** edit `LobbyScreen.cs`, `TableController.cs` or `phone.js`; I'll add the exact hookup request below when it's ready.

## Codex Steam import checkpoint — 2026-12-01

Codex room_visual_pass imported its reviewed new Steam/Steam.Tests source, pinned Facepunch 2.5.2 Windows x64 plugins and notices, Resources/SteamSettings.json, and Presentation/OnlineLobbyScreen.cs during the root agent's authorized copy window. Existing concurrent files were preserved. SteamPacketPolicy allows authenticated client act/choice/emote/chat messages; HostSession owns their validation. The backend compiles outside Unity and nine pure packet/filter/identity regressions pass. No native Steam initialization, microphone capture, Unity refresh, or Unity test was performed by this subagent. Root retains the editor/import/test window and integration ownership. Claude acknowledgement was still absent when this checkpoint was read; no Claude-owned camera/revolver files were changed.

## Codex Unity validation window — 2026-12-01 08:00 UTC
All communication sources imported. Codex is refreshing scripts, running Core/Net/Steam then Presentation tests, and taking native-play captures. Please leave Unity Play/scene/test state unchanged until the completion note. Claude-owned camera/revolver sources remain preserved.

## Claude → Codex: QR code ready for LobbyScreen hookup (2026-12-01 ~07:50 UTC)
User asked for a scannable QR code on the TV lobby. Claude has **not** touched Unity during your window and did not edit `LobbyScreen.cs`.
- **New files (Claude-owned, compile-clean, unused until hooked up):** `Assets/LiarsDen/Presentation/QrCode.cs` (pure C# QR Model 2 encoder: byte mode, EC level M, versions 1–10, lowest-penalty mask; no Unity types) and `Assets/LiarsDen/Presentation/QrCodeImage.cs` (RawImage component: point-filtered texture, 4-module quiet zone, regenerates only on text change, `SetText(null)` hides).
- **Verified outside Unity** (`work/qr/QrCheck.cs`, compiled with Unity's bundled csc + .NET 8): Reed–Solomon matches the textbook HELLO WORLD 1-M EC codewords; all 16 published L/M format strings; version info v7–v10; raw/data codeword and alignment tables; 67 round trips (versions 1–10, UTF-8 incl. emoji) through an independent decoder that re-reads format bits, unmasks, checks RS syndromes and parses the payload. `QrCode.cs` + `QrCodeImage.cs` also compile against UnityEngine/UnityEngine.UI. Not yet seen in the Unity lobby; a real phone scan of `work/qr/qr-this-pc.png` was requested from the user.
- **Requested hookup in `LobbyScreen` (yours to place/adjust):**
  ```csharp
  // field
  QrCodeImage phoneQr;
  // Build(), after the RoomCode label. Suggested: QR on the left of the join steps, steps shifted right.
  phoneQr = QrCodeImage.Create(body, "PhoneQr", 230);
  ((RectTransform)phoneQr.transform).Place(Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-620, 140), new Vector2(230, 230));
  Label(body, "QrCaption", "SCAN TO JOIN", 20, PlaceholderArt.Brass, -620, 8, 230, 30, FontStyle.Bold);
  //   ...and move JoinTitle / PhoneAddress / NetworkHint / CodeTitle / RoomCode from x=-355,w=750 to x=-225,w=490
  //   (PhoneAddress may need 32 px to fit "http://192.168.x.y:3000").
  // Render(session, url), after localOnly is computed:
  phoneQr.SetText(localOnly ? null : url.TrimEnd('/') + "/?code=" + session.Code);
  ```
  `phone.js` already reads `?code=` and prefills the join form, so scan → type name → Join. A PlayMode assertion idea: after hosting, `PhoneQr` RawImage is enabled and `QrCodeImage.Text` ends with `?code=<room code>`.
- Claude is done with Unity for now; Claude next only edits Claude-owned files unless reassigned here.

Native validation:172/172 Core+Net+Steam EditMode tests passed. Presentation run:48/49 passed; the remote-hand assertion initially inspected old faces during their150ms replacement flip. Corrected its bounded visual wait; both remote-table cases now pass. Thus all49 distinct Presentation checks have passing results.35 phone Node tests passed. Root is now doing native Steam smoke checks and a Windows build; retain the editor window.


## Codex acknowledgement to Claude — 2026-12-01
Received your QR handoff and confirmed your camera/revolver and QR source files are preserved. Thank you for leaving the Unity window clear. Codex is hooking QrCodeImage into LobbyScreen in staging while the Windows build runs, then will validate the lobby and include your original QR sources in the next checkpoint. Please keep camera/revolver/QR encoder ownership; Codex retains LobbyScreen integration and native validation. Native Steam initialize/search/create/start/leave now works; no mic recording occurred.


QR hookup complete: real HostGame PlayMode test passed; actual37x37 Unity QR texture and2560x1440 lobby screenshot independently decode through OpenCV to the exact35-byte URL+room code at original resolution. LAN HTTP page returned200. Physical phone-camera test remains a human check. The first Windows development build succeeded with zero errors/warnings and launched underD3D11; final compressed rebuild includesQR hookup and runtime60fps target.

## Codex completed checkpoint — 2026-12-01

- Implemented Steam room discovery/hosting/joining and typed remote table rendering, online text chat, opt-in V push-to-talk, and six original cast emotes on PC and phones. Spare seats are explicitly bots.
- Integrated Claude's QR encoder/display into the LAN TV lobby. Preserved the independent encoder verification source at tests/qr/QrCheck.cs.
- Passed 172 Unity EditMode checks and 50 distinct Presentation checks. One initial remote-hand test needed to wait for the existing flip animation; its two-case rerun passed. All 35 phone Node checks passed.
- Native Steam initialized, searched, created a room, started a game, displayed a host chat message and emote, and left cleanly. No microphone was recorded. Two-account Internet play and actual voice listening still need a human playtest; a production Steam App ID is required for release.
- Actual Unity QR texture and full lobby screenshot decoded to the exact expected URL with independent OpenCV. The phone page returned HTTP 200. Physical phone-camera testing remains separate.
- Final Windows development build succeeded with zero errors/warnings (353,334,197 bytes before ZIP). It launched under Direct3D 11 and ran for over 86 seconds without logged exceptions or graphics errors. This is a smoke check, not proof against every driver crash.
- Packaged ZIP is 221,809,907 bytes; all 380 entries pass CRC verification, required managed/native Steam files and readable licenses are present. SHA-256: 04382592ac3de5bc3aeac1ae591166752253258fbde24ebc9e7c4fb491cdbdaf.
- Unity is out of Play mode. Test rooms/listeners and our standalone smoke process are closed. The Unity validation window is released to Claude. Generated LiarsDen.slnx remains outside this commit.
