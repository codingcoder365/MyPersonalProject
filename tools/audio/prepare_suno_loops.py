"""Build reproducible game loops from authorized Suno WAV downloads.

Requires numpy, scipy, soundfile, pyloudnorm. Masters and provenance stay in
ArtSource/Music/Suno; Unity receives only trimmed, level-matched PCM loops.
Run with --check to verify existing outputs without rewriting them.
"""
from pathlib import Path
import argparse
import hashlib
import json
import math
import uuid
import numpy as np
import soundfile as sf
import pyloudnorm as pyln
from scipy.signal import resample_poly

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / 'ArtSource/Music/Suno'
OUT = ROOT / 'Assets/LiarsDen/Resources/Audio/Music/Suno'
SPECS = [
    dict(name='AfterHours', clip_id='455551e7-5340-4338-8940-8020c218c78d',
         title='Rain Checks After Midnight', take=1, role='normal gameplay',
         start=12.46475, end=62.70648, blend=.24),
    dict(name='CheapSuits', clip_id='62f054c9-9cc6-4ba2-ad0c-0fb53ec44f74',
         title='Cheap Suits, Good Cards', take=2, role='menu, lobby and game over',
         start=19.39212, end=66.81033, blend=.20),
    dict(name='HeldBreath', clip_id='3b55ecbf-3f0f-408c-83f8-ab3e1960c4be',
         title='Everyone Is Watching', take=1, role='sustained high public stakes',
         start=9.20625, end=33.29857, blend=.20),
]

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def measures(x, rate):
    peak = np.max(np.abs(x))
    true_peak = np.max(np.abs(resample_poly(x, 4, 1, axis=0)))
    return dict(sample_rate=rate, frames=len(x), channels=x.shape[1],
        duration_seconds=round(len(x)/rate, 6),
        integrated_lufs=round(pyln.Meter(rate).integrated_loudness(x), 3),
        peak_dbfs=round(float(20*np.log10(max(peak,1e-12))), 3),
        true_peak_dbtp=round(float(20*np.log10(max(true_peak,1e-12))), 3),
        boundary_jump=round(float(np.max(np.abs(x[0]-x[-1]))), 8),
        nonfinite_samples=int(np.sum(~np.isfinite(x))))

def verify(path):
    x, rate = sf.read(path, always_2d=True)
    stats = measures(x, rate)
    assert stats['nonfinite_samples'] == 0, path
    assert stats['true_peak_dbtp'] <= -2.95, stats
    assert stats['boundary_jump'] < .01, stats
    assert -21.2 <= stats['integrated_lufs'] <= -20.8, stats
    assert len(x) > rate * 20 and x.shape[1] == 2, stats
    return stats

def build(spec):
    src = SOURCE / (spec['name'] + '.source.wav')
    x, rate = sf.read(src, always_2d=True)
    a, b, count = (round(spec[k]*rate) for k in ('start','end','blend'))
    assert a >= count and b < len(x)
    y = x[a:b].copy()
    # Blend into the actual lead-in before the selected starting downbeat.
    # The final sample then adjoins the first sample in the source waveform;
    # unlike an end fade this preserves continuous energy across repetition.
    weight = .5 - .5*np.cos(np.linspace(0, np.pi, count))
    y[-count:] = y[-count:]*(1-weight[:,None]) + x[a-count:a]*weight[:,None]
    loudness = pyln.Meter(rate).integrated_loudness(y)
    gain = 10**((-21-loudness)/20)
    y *= gain
    peak = np.max(np.abs(resample_poly(y, 4, 1, axis=0)))
    assert peak <= 10**(-3/20), 'Review crest factor before changing loudness target'
    target = OUT / ('Racket_' + spec['name'] + '.wav')
    sf.write(target, y, rate, subtype='PCM_16')
    meta = Path(str(target)+'.meta')
    if not meta.exists():
        meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'''\nAudioImporter:
  externalObjects: {}
  serializedVersion: 7
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 48000
    compressionFormat: 0
    quality: 1
    conversionMode: 0
  platformSettingOverrides: {}
  forceToMono: 0
  normalize: 0
  preloadAudioData: 1
  loadInBackground: 1
  ambisonic: 0
  3D: 0
  userData: Authorized Suno Pro download; ArtSource/Music/Suno/loops.manifest.json
  assetBundleName:
  assetBundleVariant:
''', encoding='utf-8')
    return dict(**spec, source_file=str(src.relative_to(ROOT)).replace('\\','/'),
        source_sha256=digest(src), source_format=sf.info(src).subtype,
        output_file=str(target.relative_to(ROOT)).replace('\\','/'),
        output_sha256=digest(target), gain_db=round(20*math.log10(gain), 4),
        song_url='https://suno.com/song/'+spec['clip_id'], **verify(target))

def main():
    parser=argparse.ArgumentParser(); parser.add_argument('--check', action='store_true')
    args=parser.parse_args()
    if args.check:
        manifest=json.loads((SOURCE/'loops.manifest.json').read_text(encoding='utf-8'))
        for clip in manifest['loops']:
            target=ROOT/clip['output_file']; assert digest(target)==clip['output_sha256']
            print(clip['name'], json.dumps(verify(target)))
        return
    OUT.mkdir(parents=True, exist_ok=True)
    loops=[build(spec) for spec in SPECS]
    manifest=dict(project='The Racket', provider='Suno', downloaded_utc='2026-12-01',
        official_download_plan='Pro Plan (monthly)', authorized_by='User subscribed and requested using the music',
        download_credits_used=3, download_credits_remaining_after=17,
        rights_sources=['https://suno.com/terms','https://help.suno.com/en/articles/13614785'],
        editing='Phrase excerpts with raised-cosine lead-in crossblend; -21 LUFS; PCM16 stereo; no speed change or stem layering.',
        listening_review='Suno audio-listen model; final human listening remains useful.',
        note='HeldBreath runtime filename refers to a voice-free excerpt of Everyone Is Watching take 1, not the separate Held Breath drafts.',
        loops=loops)
    (SOURCE/'loops.manifest.json').write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
    for clip in loops: print(clip['name'],clip['duration_seconds'],clip['integrated_lufs'],clip['boundary_jump'])

if __name__=='__main__': main()
