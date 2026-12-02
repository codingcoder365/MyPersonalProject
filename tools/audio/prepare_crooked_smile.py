"""Prepare the authorized extra Suno table loop without changing the existing score.

Requires numpy, scipy, soundfile and pyloudnorm, as the existing music tools do.
Defaults write to work/ for review; import the resulting WAV only after validation.
"""
from pathlib import Path
import argparse, hashlib, json, sys
import numpy as np
import soundfile as sf
import pyloudnorm as pyln

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/audio'))
from prepare_suno_loops import measures

def sha(path):
    with Path(path).open('rb') as f: return hashlib.file_digest(f, 'sha256').hexdigest()

def build(source, out):
    out.mkdir(parents=True, exist_ok=True)
    x, rate = sf.read(source, always_2d=True)
    assert rate == 48000 and x.shape[1] == 2
    start, end, blend = 15.67271, 76.39567, .18
    a, b, count = [round(t*rate) for t in (start, end, blend)]
    # A tiny shared shift picks a low-slope wrap without changing phrase duration.
    candidates = range(-96, 97)
    shift = min(candidates, key=lambda n: float(np.max(np.abs(x[a+n]-x[a+n-1]))))
    a += shift; b += shift
    y = x[a:b].copy()
    weight = .5-.5*np.cos(np.linspace(0, np.pi, count))
    y[-count:] = y[-count:]*(1-weight[:, None])+x[a-count:a]*weight[:, None]
    gain_db = -21-pyln.Meter(rate).integrated_loudness(y)
    y *= 10**(gain_db/20)
    target = out/'Racket_CrookedSmile.wav'
    sf.write(target, y, rate, subtype='PCM_16')
    check, _ = sf.read(target, always_2d=True)
    stats = measures(check, rate)
    assert stats['nonfinite_samples'] == 0 and stats['true_peak_dbtp'] < -3
    assert stats['boundary_jump'] < .01 and -21.2 <= stats['integrated_lufs'] <= -20.8
    blocks = check[:len(check)//4800*4800].reshape(-1, 4800, 2)
    rms = np.sqrt(np.mean(blocks*blocks, axis=(1,2)))
    stats['silent_100ms_blocks_below_minus70_dbfs'] = int(np.sum(rms < 10**(-70/20)))
    assert stats['silent_100ms_blocks_below_minus70_dbfs'] == 0
    manifest = dict(project='The Racket', provider='Suno', generated_and_downloaded_utc='2026-12-02',
        plan='Pro Plan', authorization='User explicitly authorized music downloads and additional tracks; one new pair and one selected WAV.',
        generated_take_ids=['ed7e0f2a-d7b6-411c-8768-c1bd58691858','eb23eef9-1aaf-4691-9698-8ffa3a7fa28a'],
        generation_credits_used=10, generation_credits_remaining_after=2470,
        download_credits_used=1, download_credits_remaining_after=14,
        selection='Take 2: model review found steadier dynamics and fewer disruptive breaks; a complementary normal-table variation. All five original runtime tracks are unchanged.',
        review_method='Suno audio-listen/beat-analysis models plus local PCM measurements; not a human listening claim.',
        source_file='ArtSource/Music/Suno/CrookedSmile.source.wav', source_sha256=sha(source),
        output_file='Assets/LiarsDen/Resources/Audio/Music/Suno/Racket_CrookedSmile.wav', output_sha256=sha(target),
        clip_id='eb23eef9-1aaf-4691-9698-8ffa3a7fa28a', song_url='https://suno.com/song/eb23eef9-1aaf-4691-9698-8ffa3a7fa28a',
        title='The Racket — Crooked Smile', role='alternate normal-table background',
        start=a/rate, end=b/rate, blend=blend, gain_db=gain_db,
        editing='32 model-tracked bars; 180ms raised-cosine lead-in wrap; PCM16 stereo at48kHz and -21LUFS. No pitch/speed change.',
        rights_references=['https://suno.com/terms','https://help.suno.com/en/articles/13614785'], measurements=stats)
    (out/'crooked-smile.manifest.json').write_text(json.dumps(manifest, indent=2), encoding='utf-8')
    sf.write(out/'loop-wrap-review.wav', np.concatenate([check[-8*rate:], check[:8*rate]]), rate, subtype='PCM_16')
    print(json.dumps(stats, indent=2))

if __name__ == '__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--source', type=Path, default=ROOT/'ArtSource/Music/Suno/CrookedSmile.source.wav')
    p.add_argument('--out', type=Path, default=ROOT/'work/music-refinement/prepared')
    a=p.parse_args();build(a.source, a.out)
