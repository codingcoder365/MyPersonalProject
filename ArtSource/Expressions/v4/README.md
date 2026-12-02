# Ruby v4

Editable refinement of the original adult cat lounge singer: localized rounded torso forms, smooth fitted sweetheart neckline, lighter brows and more open neutral lids. The saved facial rig and all camera framing are retained. Only Ruby changes; historical models remain untouched.

The body source is `ArtSource/Bodies/v4/Ruby.blend`. The posed source here uses frames 1 (neutral), 40 (blink), 10 (worried), 20 (smug) and 30 (shocked). The manifest records all 41 runtime/phone image hashes, original metadata, builder hashes and 55 preserved historical model hashes.

From the project root, use the installed Blender executable or launcher:

```text
blender --background --threads 2 --factory-startup --python tools/art/refine_ruby_v4.py -- --project <project> --out <project>/work/ruby-refinement/rebuild-proof --size 768 --angles 0 1 2 7
blender --background --threads 2 --factory-startup --python tools/art/render_ruby_v4.py -- --project <project> --source <project>/ArtSource/Expressions/v4/Ruby.blend --out <project>/work/ruby-refinement/rebuild-final
```

The builder reads the v3 scenes and writes staged sources; review them before replacing an asset. The renderer reads the existing posed scene directly. Do not re-run the v3 rig builder on this already-posed source. Keep all existing PNG `.meta` files when importing the 40 character renders and byte-identical neutral phone portrait.

Artwork review covered all eight directions and five expressions, including both profiles. Unity validation passed the five existing roster/loading tests; actual lineup and table captures are under `Captures/ruby-v4/`. This does not certify native Windows stability.
