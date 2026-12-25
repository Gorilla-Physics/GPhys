"""Copies the Advisor's baked files and the shared body shader into the fixture."""
import re
import shutil
import sys
from pathlib import Path

G = Path('Assets/BundledAssets/GPhys')
unity, fixture = Path(sys.argv[1]), Path(sys.argv[2])
files = [p for p in (unity / G / 'NPCs/Advisor').rglob('*') if p.is_file()] + list((unity / G / 'Audio/Advisor').glob('*'))
files += [unity / G / 'Models/hunter' / (n + e) for n in ('ministrider_shader.mat', 'ministrider_shader.shadergraph', 'MinistriderRealtimeLighting.hlsl') for e in ('', '.meta')]
# the particle player borrows whatever the last fixture brought, the shader graph brings its own textures.
wanted = set(re.findall(r'guid[\\": ]+([0-9a-f]{32})', ''.join(p.read_text('utf8', 'ignore') for p in files if p.suffix in ('.mat', '.shadergraph'))))
for name in ('gunship_pain', 'gunship_explode2', 'gunship_crashing1', 'ping_search', 'ping_patrol', 'see_enemy'):
    files += list((unity / G / 'Audio/Gunship').glob(name + '.wav*'))
for meta in (unity / 'Assets').rglob('*.meta') if wanted else ():
    with open(meta, encoding='utf8', errors='ignore') as f: guid = re.search('guid: ([0-9a-f]{32})', f.read(300))
    if guid and guid[1] in wanted: files += [meta, meta.with_suffix('')]
for path in files:
    if not path.is_file(): continue
    out = fixture / path.relative_to(unity)
    out.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(path, out)
print(len(files), 'assets copied')
