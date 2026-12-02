"""Prepare the authorized House Wins result-screen loop; use --check to verify it.

Uses the same dependencies, loudness target and continuous wrap as prepare_suno_loops.py.
The timing model reports double-time: 32 tracked bars are 16 perceived swing bars.
"""
import argparse
import json
from pathlib import Path
import numpy as np
import soundfile as sf
from prepare_suno_loops import SOURCE, ROOT, build, digest, verify


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    manifest_path = SOURCE / 'house-wins.manifest.json'
    if args.check:
        manifest = json.loads(manifest_path.read_text(encoding='utf-8'))
        loop = manifest['loop']
        target = ROOT / loop['output_file']
        assert digest(target) == loop['output_sha256']
        print(json.dumps(verify(target), indent=2))
        return
    source, rate = sf.read(SOURCE / 'HouseWins.source.wav', always_2d=True)
    start, end = 27.21599, 63.62975
    sample = round(start * rate)
    # A tiny common offset preserves bar duration while making the wrapped PCM join quiet.
    candidates = np.arange(sample - round(rate*.002), sample + round(rate*.002) + 1)
    boundary = np.max(np.abs(source[candidates] - source[candidates-1]), axis=1)
    offset = (int(candidates[np.argmin(boundary)]) - sample) / rate
    loop = build(dict(name='HouseWins', clip_id='93d559df-14e7-4a24-8888-cea743c59f37',
        title='The Racket — House Wins', take=1, role='public completed-match celebration',
        start=start+offset, end=end+offset, blend=.18))
    meta = ROOT / (loop['output_file'] + '.meta')
    meta.write_text(meta.read_text(encoding='utf-8').replace('Suno/loops.manifest.json', 'Suno/house-wins.manifest.json'), encoding='utf-8')
    manifest = dict(project='The Racket', provider='Suno', generated_and_downloaded_utc='2026-12-01',
        generation_plan='Pro Plan (monthly)', download_plan='Pro Plan (monthly)', model='v6',
        authorization='User requested dynamic music and explicitly approved one WAV download credit for take 1.',
        generation_calls=1, generated_take_ids=[loop['clip_id'], '761676e3-3384-4660-97e8-6b675f9e55eb'],
        download_credits_used=1, download_credits_remaining_after=15,
        provenance='Official Suno audio-download WAV; complete source master retained with SHA256. No reference recording, artist or voice.',
        selection='Take 1: piano-led ragtime/cabaret arrangement gives a light celebratory release after Last Call.',
        review_method='Suno audio-listen and beat-analysis models; local PCM loudness and continuity measurements. Not a human listening claim.',
        listening_review='house-wins-listening-review.json',
        editing='16 perceived bars (32 double-time tracked bars), 180ms raised-cosine wrap, -21 LUFS, PCM16 stereo; no pitch or tempo change.',
        boundary_alignment_offset_seconds=offset, loop=loop)
    manifest_path.write_text(json.dumps(manifest, indent=2)+'\n', encoding='utf-8')
    print(json.dumps(loop, indent=2))


if __name__ == '__main__':
    main()
