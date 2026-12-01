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
