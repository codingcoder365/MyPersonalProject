"""Render The Racket's original adaptive score, without third-party packages.

Original composition and sound design made for this project, 2026-12-01.
No recordings, samples, external melodies or models are used. All notes, noise
excitations, string resonators and brush envelopes are generated below.

Run: python tools/audio/build_racket_music.py
Check existing deliverables only: python tools/audio/build_racket_music.py --check

16 bars, 80 BPM, D minor. Circular tails make each synchronized stem loop at
exactly the same sample. A short mix is exported outside Assets for listening.
"""

from array import array
from pathlib import Path
import hashlib
import json
import math
import random
import sys
import uuid
import wave

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/LiarsDen/Resources/Audio/Music"
SOURCE = ROOT / "ArtSource/Music"
RATE, BPM, BARS = 32000, 80, 16
BEAT = 60.0 / BPM
SECONDS = BARS * 4 * BEAT
FRAMES = round(SECONDS * RATE)
RNG = random.Random(70319)
TAU = 2 * math.pi


def stereo(frames=FRAMES):
    return array("f", [0]) * frames, array("f", [0]) * frames


def hz(midi):
    return 440.0 * 2 ** ((midi - 69) / 12)


def string_note(midi, seconds, bass=False, muted=False):
    """Noise-excited, damped string plus quiet wooden-body resonances.

    Fractional delay and averaging compensate the resonator's half-sample
    delay, keeping the jazz voicings in tune. Smooth attacks avoid ticks.
    """
    frequency = hz(midi)
    delay = RATE / frequency - .5
    length = int(delay)
    fraction = delay - length
    ring = [RNG.uniform(-1, 1) for _ in range(length + 2)]
    for _ in range(9 if bass else 5):
        ring = [(ring[i] + ring[(i + 1) % len(ring)]) * .5 for i in range(len(ring))]
    mean = sum(ring) / len(ring)
    peak = max(abs(v - mean) for v in ring)
    ring = [(v - mean) / peak for v in ring]
    position, low, previous = 0, 0.0, 0.0
    # Longer notes ring softly; no infinite feedback or shared random game state.
    decay = .9993 if bass else (.9967 if muted else .9985)
    cutoff = 1600 if bass else (2200 if muted else 3100)
    alpha = 1 - math.exp(-TAU * cutoff / RATE)
    count = round(seconds * RATE)
    data = array("f")
    for i in range(count):
        read_a = (position - length) % len(ring)
        read_b = (read_a - 1) % len(ring)
        value = ring[read_a] * (1 - fraction) + ring[read_b] * fraction
        ring[position] = (value + previous) * .5 * decay
        previous = value
        position = (position + 1) % len(ring)
        low += alpha * (value - low)
        t = i / RATE
        attack = min(1, t / (.009 if bass else .004))
        release = min(1, (seconds - t) / .09)
        envelope = attack * release * math.exp(-t / (1.0 if bass else (.48 if muted else .85)))
        body = math.sin(TAU * frequency * t) * math.exp(-t * (3 if bass else 6))
        body += .20 * math.sin(TAU * frequency * 2 * t + .25) * math.exp(-t * 9)
        data.append((low * .76 + body * (.42 if bass else .12)) * envelope)
    return data


def brush(seconds=.17, strength=1):
    count = round(seconds * RATE)
    data = array("f")
    low, dark = 0.0, 0.0
    for i in range(count):
        t = i / RATE
        low += .26 * (RNG.uniform(-1, 1) - low)
        dark += .042 * (low - dark)
        envelope = min(1, t / .014) * math.exp(-t * 24) * min(1, (seconds - t) / .035)
        data.append((low - dark) * envelope * strength)
    return data


def wood(seconds=.19):
    data = array("f")
    for i in range(round(seconds * RATE)):
        t = i / RATE
        body = math.sin(TAU * 284 * t) * math.exp(-t * 40)
        body += .35 * math.sin(TAU * 738 * t) * math.exp(-t * 68)
        envelope = min(1, t / .003) * min(1, (seconds - t) / .03)
        data.append(body * envelope)
    return data


def soft_kick():
    data, phase = array("f"), 0.0
    seconds = .28
    for i in range(round(seconds * RATE)):
        t = i / RATE
        phase += TAU * (57 + 18 * math.exp(-t * 42)) / RATE
        data.append(math.sin(phase) * math.exp(-t * 20) * min(1, t / .009) * min(1, (seconds - t) / .05))
    return data


def add(stem, sample, beat, gain=1, pan=0, humanize=0):
    offset = round((beat * BEAT + humanize) * RATE)
    left = math.sqrt((1 - pan) * .5) * gain
    right = math.sqrt((1 + pan) * .5) * gain
    n = len(stem[0])
    for i, value in enumerate(sample):
        at = (offset + i) % n
        stem[0][at] += value * left
        stem[1][at] += value * right


def room(stem):
    """A small, dark room, not a large washy reverb. Circular delays preserve tails."""
    left, right = stem
    dry_l, dry_r = array("f", left), array("f", right)
    n = len(left)
    for seconds, gain in ((.047, .075), (.083, .05), (.139, .028)):
        delay = round(seconds * RATE)
        for i in range(n):
            previous = (i - delay) % n
            left[i] += dry_r[previous] * gain
            right[i] += dry_l[previous] * gain


def remove_dc(stem):
    for channel in stem:
        mean = sum(channel) / len(channel)
        for i in range(len(channel)):
            channel[i] -= mean


def set_peak(stem, target):
    gain = target / max(max(abs(v) for v in c) for c in stem)
    for channel in stem:
        for i in range(len(channel)):
            channel[i] *= gain


def write_audio(name, stem, normalize_peak=None, loops=True):
    remove_dc(stem)
    peak = max(max(abs(v) for v in c) for c in stem)
    gain = (normalize_peak / peak) if normalize_peak else 1.0
    assert peak * gain < .98, (name, "would clip", peak)
    samples = array("h")
    for i in range(len(stem[0])):
        for channel in stem:
            samples.append(round(channel[i] * gain * 32767))
    path = OUT / (name + ".wav")
    with wave.open(str(path), "wb") as wav:
        wav.setparams((2, 2, RATE, len(stem[0]), "NONE", "not compressed"))
        wav.writeframes(samples.tobytes())
    # Keep imported audio small. These are imported assets, never runtime synthesis.
    meta = Path(str(path) + ".meta")
    if not meta.exists():
        meta.write_text("fileFormatVersion: 2\nguid: " + uuid.uuid4().hex + "\nAudioImporter:\n"
                        "  externalObjects: {}\n  serializedVersion: 7\n  defaultSettings:\n"
                        "    serializedVersion: 2\n    loadType: 0\n    sampleRateSetting: 0\n"
                        "    sampleRateOverride: 32000\n    compressionFormat: 1\n    quality: 0.72\n"
                        "    conversionMode: 0\n  platformSettingOverrides: {}\n  forceToMono: 0\n"
                        "  normalize: 0\n  preloadAudioData: 1\n  loadInBackground: 1\n"
                        "  ambisonic: 0\n  3D: 0\n  userData: Original score; tools/audio/build_racket_music.py\n"
                        "  assetBundleName: \n  assetBundleVariant: \n", encoding="utf-8")
    return inspect(path, loops)


def inspect(path, loops=True):
    with wave.open(str(path), "rb") as wav:
        assert wav.getparams()[:3] == (2, 2, RATE), (path.name, wav.getparams())
        frames = wav.getnframes()
        samples = array("h", wav.readframes(frames))
    peak = max(abs(s) for s in samples) / 32768
    rms = math.sqrt(sum(s * s for s in samples) / len(samples)) / 32768
    jump = max(abs(samples[-2 + c] - samples[c]) for c in (0, 1)) / 32768
    if loops:
        assert frames == FRAMES, (path.name, "loop length mismatch", frames)
        assert jump < .035, (path.name, "audible seam", jump)
    assert peak < .98 and rms > .001, (path.name, "level", peak, rms)
    return {"file": path.name, "seconds": frames / RATE, "frames": frames,
            "peak_dbfs": round(20 * math.log10(peak), 2), "rms_dbfs": round(20 * math.log10(rms), 2),
            "loop_boundary_jump": round(jump, 6), "sha256": hashlib.sha256(path.read_bytes()).hexdigest()}


def build():
    OUT.mkdir(parents=True, exist_ok=True)
    SOURCE.mkdir(parents=True, exist_ok=True)
    bed, pulse, edge = stereo(), stereo(), stereo()
    # Quiet minor-sixth lounge changes; the A7 turnaround has a raised leading tone.
    # Each entry: bass root, guitar voicing, upper melody color.
    harmony = [
        (38, (50, 57, 59, 65)), (38, (50, 57, 59, 65)),
        (43, (53, 57, 62, 65)), (45, (55, 61, 64, 67)),
        (38, (50, 57, 59, 65)), (46, (53, 57, 62, 65)),
        (40, (55, 58, 62, 65)), (45, (55, 61, 64, 67)),
        (38, (50, 57, 59, 65)), (41, (53, 57, 60, 64)),
        (43, (53, 57, 62, 65)), (45, (55, 61, 64, 67)),
        (46, (53, 57, 62, 65)), (43, (53, 57, 62, 65)),
        (38, (50, 57, 59, 65)), (45, (55, 61, 64, 67)),
    ]
    kick, knock = soft_kick(), wood()
    for bar, (root, chord) in enumerate(harmony):
        base = bar * 4
        next_root = harmony[(bar + 1) % BARS][0]
        # Two-feel upright bass: an occasional quiet approach note keeps it human.
        for beat, note, gain in ((0, root, .29), (2, root + 7 if bar % 4 != 3 else root - 5, .21)):
            add(bed, string_note(note, 1.85, bass=True), base + beat, gain, -.09, RNG.uniform(-.008, .008))
        if bar % 2:
            add(bed, string_note(next_root - 1, .5, bass=True), base + 3.6, .12, -.09)
        # Staggered, muted string chords with space between phrases.
        for beat, velocity in ((.6, .13), (2.6, .10)):
            if bar in (7, 15) and beat > 2:  # a breath before the turnaround
                continue
            for j, note in enumerate(chord):
                add(bed, string_note(note, 1.05, muted=True), base + beat,
                    velocity * (1 - j * .07), -.31, j * .008 + RNG.uniform(-.006, .006))
        for beat in (0, 2):
            add(pulse, kick, base + beat, .26 if beat == 0 else .19, 0)
        for beat in range(4):
            add(pulse, brush(.21), base + beat + .6, .28 if beat in (1, 3) else .17, .24)
            if beat in (1, 3):
                add(pulse, brush(.31), base + beat, .27, -.22, .012)
        if bar % 4 == 3:
            add(pulse, knock, base + 3.65, .065, -.36)
        # Same harmony, one octave up: tension changes texture, never tempo or rules.
        arpeggio = [chord[0] + 12, chord[2] + 12, chord[1] + 12, chord[3] + 12]
        for index, beat in enumerate((.0, 1.6, 2.0, 3.6)):
            add(edge, string_note(arpeggio[index], .75, muted=True), base + beat,
                .13 if index % 2 == 0 else .09, .34)
            add(edge, knock, base + beat, .047, -.32)

    # Original call-and-response figure: sparse enough to stay behind conversation.
    phrases = {
        0: ((1.5, 69, .17), (2.6, 65, .15), (3.2, 64, .12)),
        1: ((.6, 62, .18), (2.0, 69, .11)),
        3: ((.6, 67, .14), (1.6, 64, .14), (3.0, 61, .12)),
        4: ((.6, 62, .17), (2.6, 65, .13), (3.2, 69, .10)),
        5: ((1.6, 69, .15), (2.6, 65, .13)),
        7: ((.6, 67, .12), (1.6, 64, .11)),
        8: ((1.6, 69, .16), (2.6, 72, .12), (3.2, 71, .10)),
        9: ((.6, 69, .16), (2.6, 64, .11)),
        11: ((.6, 67, .15), (1.6, 64, .12), (3.2, 61, .11)),
        12: ((.6, 62, .17), (1.6, 65, .13), (2.6, 69, .11)),
        13: ((1.6, 67, .15), (3.0, 65, .12)),
        15: ((.6, 64, .12), (1.6, 61, .11)),
    }
    for bar, notes in phrases.items():
        for beat, note, velocity in notes:
            add(bed, string_note(note, 1.45), bar * 4 + beat, velocity, .30, RNG.uniform(-.009, .012))

    for stem in (bed, pulse, edge):
        room(stem)
    # Conservative game-source gains are applied in AdaptiveMusic; author stems
    # with useful headroom instead of burying them under another 20 dB here.
    for stem, peak in ((bed, .65), (pulse, .58), (edge, .60)):
        set_peak(stem, peak)
    reports = [write_audio("Racket_Room", bed), write_audio("Racket_Pulse", pulse), write_audio("Racket_Edge", edge)]
    # Tiny post-result answers. They are delayed in Unity, leaving click/bang alone.
    for name, notes in (("Racket_Relief", (62, 65, 69, 71)), ("Racket_Bust", (57, 53, 50))):
        sting = stereo(round(2.1 * RATE))
        for j, note in enumerate(notes):
            # Stinger tails are faded; these one-shots intentionally do not loop.
            add(sting, string_note(note, 1.3, muted=name.endswith("Bust")), .12 + j * .15,
                .19 if name.endswith("Relief") else .15, (j - 1) * .16)
        for channel in sting:
            for i in range(len(channel)):
                channel[i] *= min(1, i / (RATE * .012), (len(channel) - 1 - i) / (RATE * .15))
        set_peak(sting, .50)
        reports.append(write_audio(name, sting, loops=False))

    # A representative 16-second mix for review, with gentle fades for a standalone preview.
    preview = stereo(16 * RATE)
    for c in (0, 1):
        for i in range(len(preview[c])):
            fade = min(1, i / (RATE * .25), (len(preview[c]) - 1 - i) / (RATE * .65))
            preview[c][i] = (bed[c][i] * .90 + pulse[c][i] * .63 + edge[c][i] * .16) * fade
    preview_path = SOURCE / "TheRacket-score-preview.wav"
    samples = array("h")
    assert max(max(abs(v) for v in c) for c in preview) < .98, "preview would clip"
    for i in range(len(preview[0])):
        for c in (0, 1):
            samples.append(round(preview[c][i] * 32767))
    with wave.open(str(preview_path), "wb") as wav:
        wav.setparams((2, 2, RATE, len(preview[0]), "NONE", "not compressed"))
        wav.writeframes(samples.tobytes())
    manifest = {"title": "Bad Company, Good Cards", "project": "The Racket", "bpm": BPM,
                "meter": "4/4", "bars": BARS, "tonality": "D minor with minor-sixth/jazz turnaround colors",
                "authoring": "Original AI-assisted composition and physical-model synthesis for this project; no external samples, recordings, melodies or generative models.",
                "source": "tools/audio/build_racket_music.py", "sample_rate": RATE, "channels": 2,
                "loop_method": "Circular note/reverb tails; all three stems share exact sample length.",
                "files": reports}
    (SOURCE / "score.manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(manifest, indent=2), flush=True)


if __name__ == "__main__":
    if "--check" in sys.argv:
        results = [inspect(OUT / (name + ".wav"), loops) for name, loops in
                   (("Racket_Room", True), ("Racket_Pulse", True), ("Racket_Edge", True),
                    ("Racket_Relief", False), ("Racket_Bust", False))]
        print(json.dumps(results, indent=2))
    else:
        build()
