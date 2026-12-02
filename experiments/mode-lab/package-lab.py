"""Copy the self-contained browser experiment to a fresh folder and ZIP it.

Usage: python package-lab.py C:/Users/you/Downloads/TheRacket-ModeLab
Never changes the Unity export or overwrites an existing delivery.
"""
from pathlib import Path
import argparse
import hashlib
import json
import shutil
import zipfile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('destination', type=Path)
args = parser.parse_args()
source = Path(__file__).resolve().parent
destination = args.destination.resolve()
archive = destination.with_suffix('.zip')
if destination.exists() or archive.exists():
    raise SystemExit('Choose a fresh destination; existing builds are preserved.')
files = ['index.html', 'style.css', 'app.js', 'engine.js', 'README.md', 'reliability-check.md', 'baseline.json', 'SPEC.md', 'engine.test.cjs', 'simulate.cjs', 'simulation-results.json', 'server.cjs', 'browser-check.cjs', 'browser-results.json', 'VALIDATION.md']
for name in files:
    if not (source / name).is_file():
        raise SystemExit(f'Missing deliverable: {name}')
destination.mkdir(parents=True)
for name in files:
    shutil.copy2(source / name, destination / name)
shutil.copytree(source / 'assets', destination / 'assets')
manifest = {str(p.relative_to(destination)).replace('\\','/'): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in sorted(destination.rglob('*')) if p.is_file()}
(destination / 'file-hashes.json').write_text(json.dumps(manifest, indent=2)+'\n', encoding='utf-8')
with zipfile.ZipFile(archive, 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    for p in sorted(destination.rglob('*')):
        if p.is_file():
            z.write(p, destination.name / p.relative_to(destination))
with zipfile.ZipFile(archive) as z:
    bad = z.testzip()
    if bad:
        raise RuntimeError(f'Archive CRC failed: {bad}')
print(json.dumps({'folder':str(destination), 'archive':str(archive), 'bytes':archive.stat().st_size,
                  'sha256':hashlib.sha256(archive.read_bytes()).hexdigest(), 'files':len(manifest)}, indent=2))
