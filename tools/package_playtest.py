"""Package an already-built Windows playtest, with readable licenses and launch notes."""
import argparse
from pathlib import Path
import shutil
import zipfile

ROOT = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument("output", type=Path)
parser.add_argument("--build", type=Path, default=ROOT / "Builds/WindowsPlaytest", help="Already-built player folder")
args = parser.parse_args()
build = args.build.resolve()
if not (build / "TheRacket.exe").is_file():
    raise SystemExit("Build The Racket/Build Windows Playtest in Unity first.")

notices = build / "Licenses"
notices.mkdir(exist_ok=True)
sources = {
    "Facepunch-Steamworks-MIT.txt": "Assets/Plugins/Facepunch.Steamworks/LICENSE-MIT.txt",
    "Steamworks-notices.txt": "Assets/Plugins/Facepunch.Steamworks/THIRD-PARTY-NOTICES.txt",
    "BarlowSemiCondensed-OFL.txt": "Assets/LiarsDen/Resources/Fonts/BarlowSemiCondensed-OFL.txt",
    "AlfaSlabOne-OFL.txt": "Assets/LiarsDen/Resources/Fonts/AlfaSlabOne-OFL.txt",
    "Classic-Cards.txt": "Assets/LiarsDen/Resources/Cards/Classic/LICENSE.txt",
    "Moonshine-Cards.txt": "Assets/LiarsDen/Resources/Cards/Moonshine/LICENSE.txt",
    "Gilded-Cards.txt": "Assets/LiarsDen/Resources/Cards/Gilded/LICENSE.txt",
}
for name, relative in sources.items():
    shutil.copyfile(ROOT / relative, notices / name)

(build / "START-HERE.txt").write_text("""THE RACKET - WINDOWS PLAYTEST

Extract the entire folder, then run TheRacket.exe. Keep its Data and DLL files beside it.

Display: native-resolution fullscreen by default. Press F11 or use the top-right
display control to switch; your deliberate choice is remembered.
The window can be resized, and the table/UI preserve their proportions.

Play solo: one player and three clearly identified bots.
Host a table: the waiting room immediately shows a QR. Scan on the same Wi-Fi;
the first phone becomes the room host and chooses mode, punishment and bot fill.
Fill empty seats with bots, or turn it off for 2-4 friends with no AI opponents.
The PC is the shared table. Everyone, including the host, joins on a phone.
Private hands stay on phones. Two players sit opposite.
The animated standings rank players by placement points, then wins. Earn one point
for each opponent outlasted; exits in the same round tie. End-of-match awards
celebrate bluffing, calls, survival and all-ins without revealing live private cards.
Scores survive rematches until you leave the room; winners have a cast-specific line.
Start from the host phone. Quick rules are on for the first game: one page appears
on the TV while phones say Look at the TV. The host taps Continue when ready.
The host can skip the intro by unchecking Quick rules, or turn it back on next game.
Deck preset: Standard has 6 Kings, 6 Queens, 6 Aces and 2 wild Jokers (20 cards).
Optional Shifty Deck randomly assigns 4/6/8 copies to those ranks each round, plus
2 Jokers. The displayed mix describes the full deck, not which cards were dealt.
Optional First Out allows up to all 5 cards. When your hand is empty, the next
player must challenge your last play or accept your round win and a fresh deal.
This wins a round; the match still ends with the last survivor. Classic keeps
its usual 1-3-card rule. Poker is unchanged. Choose rules before starting.
Play again is on the host phone too. The in-game Invite control reopens the TV QR.
The phone host keeps control through the reconnect grace; after it expires,
another connected player inherits room controls automatically.
Phones have 10 seconds to reconnect. After that, bot-fill rooms replace the missing
player with a bot; friends-only rooms count the departure as a forfeit.
Keep phones awake. Wi-Fi return and restored pages reconnect automatically.
Phone play keeps the private hand and main actions visible on compact screens.
Options holds card packs, sound, Invite and Leave; Emotes stays beside it.
Use the same home network, not a guest network with device isolation. If Windows
asks, allow this executable on Private networks; a new folder may prompt again.
Try one real phone join before everyone sits down; physical phones/router behavior
cannot be guaranteed by the automated browser checks.
Play online: sign in to the Steam desktop client, then host or join a table.
Find me a table searches compatible open rooms first. If none is available,
it opens a public table, waits briefly for players, then fills empty seats with
clearly identified House bots. Cancel search returns to the menu.
This development build uses Steam App 480 with a Racket-only lobby filter.
Online players need separate Steam accounts and the same build.

Chat: open Chat, type and press Enter or Send. Close it to keep the table clear.
Voice: off when joining. Click Voice on, then hold V to speak; release to stop.
Voice Settings shows speaking players, individual mute buttons and received volume.
Spectators can open settings; voice becomes available when they take a player seat.
Typing, focus loss, sound mute, leaving and shutdown stop microphone capture.
Emotes: six original drawn cast stickers, with distinct gestures, a cooldown and local mute.
Reactions settle, then drift gently upward as they fade.
Characters have small turn-time habits: cap dips, glances and nods. These are cosmetic,
use no private cards or future outcomes, and never change the rules or odds.
The Lineup includes Ruby and Dorian alongside the original six playable characters.
The cast has distinct builds and outfits, with species-specific modeled expressions.
Played cards fan and flip on the felt before a compact Truth / Lied verdict.
Hover or tap player names to inspect their public risk. Important stakes remain visible.
House rules: Moonshine is the default; Revolver uses the same game rules and odds.
The Devil spikes one shared serving tray, then shuffles and passes it to the drinker.
The green ripple fades before the shuffle. Remaining shots still belong to each player.
The tray shuffles before each serve; the sip happens when the glass reaches the mouth.
The glasses are hollow Blender models with thick rims, amber liquid and lamp highlights.
The Devil reaches in from the bottom-right; his soft horned shadow follows the same gesture.
The optional revolver spins, locks and holds for tension before a public shot or click.
Cards: cycle Classic, House, Moonshine and Gilded from the menu.
The larger hand and table cards include clear rank/suit indices.
Waiting cards stay readable; only your turn enables picking them.
Music: separate menu, table and tension arrangements; accusations, reveals,
punishment and late-game risk change the score. The jukebox toggles music alone.
Crooked Smile joins the original table music in two-hand blocks. Returning from
suspense resumes the table/finale phrase instead of replaying its opening.
General rising stakes fade into suspense over 3.2 seconds. Reveals respond faster,
and an urgent cue accelerates the existing phrase without restarting the track.
Last Call adds a finale groove after half the starting table is eliminated, or
when a player survives three shots in a two-player Deck game.
House Wins celebrates the completed match. Suspense keeps an audible music bed;
interrupted loops recover automatically while respecting pause and sound settings.
Hover the bell, dice or jukebox for a small interaction hint. Optional toy sounds
stay quieter than game cues, and room toys pause during reveals and punishments.

Validation includes rules/network/UI tests and local phone-browser match checks.
Earlier checkpoints also checked Steam host/search/start/leave and QR decoding.
The latest Windows package has not completed a native playthrough: Windows App
Control rejected the previous new build before launch. No policy override was used.
The family-playtest freeze has not been reproduced or confirmed fixed. Automatic
shots require no tap; a stalled PC can make phones report that the host disconnected.
Two-account Internet play, physical iPhone/Safari and real voice listening still
require a human playtest.
Host migration is not implemented; if the host leaves, return to online play.
This is a development build. A production Steam App ID is required for release.

Credits and licenses are in Licenses and the source repository's docs/CONTENT_SOURCES.md.
Music: six Suno instrumental loop edits, with source provenance in the repository.
""", encoding="utf-8")

args.output.parent.mkdir(parents=True, exist_ok=True)
with zipfile.ZipFile(args.output, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
    for file in sorted(build.rglob("*")):
        if not file.is_file() or "BackUpThisFolder" in str(file) or file.suffix.lower() == ".pdb":
            continue
        archive.write(file, Path("TheRacket-Windows-Playtest") / file.relative_to(build))
print(f"Packaged {args.output.stat().st_size:,} bytes: {args.output}")
