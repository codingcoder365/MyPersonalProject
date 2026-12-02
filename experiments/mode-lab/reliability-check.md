# Exported-build and real-phone check

Status: **not yet run on an allowed Windows PC with physical phones**. Browser automation and a rules simulation do not close these checks. The reported whole-PC-game freeze remains unexplained; a stalled host can stop sending heartbeats and make both phones report a lost host. That symptom alone does not establish whether the original fault was rendering, networking, or something else.

Use the preserved `TheRacket-SmoothMusic` export identified in `baseline.json`. This checklist does not require changing Windows security settings. If Windows blocks the executable, record the message and use an allowed test PC; do not treat a blocked launch as a game crash or a successful test.

## One useful 90-minute session

Use an iPhone in Safari and an Android in Chrome on the same private home Wi-Fi as the PC. Record phone models, OS/browser versions, PC GPU/driver, and the build archive hash. Keep the TV/game visible so a phone error can be distinguished from a frozen host. Permission prompts should be handled by the PC owner through the normal Windows UI; no firewall or App Control policy is disabled by this kit.

| Segment | Exercise | Evidence to record |
| --- | --- | --- |
| 0–10 min | Create room; scan QR on both phones; first phone starts; quick rules; bot fill on/off | Both private hands differ; host controls work; neither phone scrolls to reach its main action |
| 10–30 min | Deck, both punishment styles; at least ten automatic serves/pulls, rematches | No extra tap needed to fire/drink; moving lamp/characters continue; verdict precedes punishment |
| 30–50 min | Poker, both punishment styles; each phone swaps pre-flop and on flop in separate hands, including when not first to act | Swap availability is explicit; swap leaves the turn active; no swap after all-in; loser/fold consequences match shown odds |
| 50–70 min | Continue both modes; late-game risk and music transitions; fullscreen/windowed; normal window focus changes | No unexpected silence or stuck scene; distinguish deliberate mute from missing music |
| 70–90 min | Lock and unlock each phone separately; briefly leave and return to Wi-Fi; reconnect inside and outside grace period; rematch | No private-hand leak; no duplicate action; seat/control handover agrees with bot-fill setting; PC remains responsive |

Do not lock both phones at once until single-phone recovery works. Record any intended pauses separately from stalls. Do not infer stability just from completing the duration: count actual pulls and reconnects, and note anything that was not exercised.

## If it freezes

Write down the local time, mode, punishment, victim seat, and whether the lamp, cursor/camera, sound, and phone controls still respond. Note whether it recovers in the same process, and roughly how long it takes. Preserve logs **before another launch overwrites Player.log**. Record the phone's exact message and when it appeared relative to the PC stall.

On the test PC the default log directory is:

`%USERPROFILE%\AppData\LocalLow\DefaultCompany\The Racket`

Copy `Player.log`, `Player-prev.log` if present, and the `Diagnostics` folder to a dated local evidence folder. Diagnostics records public numeric state, stage, heartbeat age, and stall/recovery events. Review logs before sharing them. A `Stall` record is a clue about where progress stopped, not a diagnosis by itself. If the entire process dies, also preserve the Windows error details; do not clear them or reinstall drivers before collecting evidence.

The game already pulls/drinks automatically. A missing tap is not the expected explanation for a completely frozen scene.

## Session record

```text
Date/time/timezone:
Build SHA256:
PC / GPU / driver:
iPhone / iOS / Safari:
Android / OS / Chrome:
Wi-Fi setup (private/guest, PC wired/wireless):
Actual minutes / matches / automatic pulls:
Deck / Poker / Moonshine / Revolver exercised:
Swap / lock / Wi-Fi / rematch checks:
First symptom and exact timestamp:
Did the PC keep animating? Did it recover?
Files saved:
Unfinished checks:
```
