import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'StoryNPCs'))
import bake_story as b

OUT = Path('C:/Users/Admin/GPhysUnity/Assets/BundledAssets/GPhys/NPCs/Odessa')
b.OUT = OUT
b.TEX = OUT / 'Textures'
b.PREFIX = 'odessa_'

def main():
    b.use_ep2_packs()
    src = (Path(__file__).resolve().parents[2] / 'GPhys/Types/Choreo/SourceTables.cs').read_text(encoding='utf-8-sig')
    block = re.search(r'public static readonly string\[\] Descs\s*=\s*\{(.*?)\};', src, re.S).group(1)
    b.CANON = re.findall(r'"([^"]+)"', re.sub(r'//.*', '', block))
    OUT.mkdir(parents=True, exist_ok=True)
    b.TEX.mkdir(parents=True, exist_ok=True)
    includes = [
        'models/odessa.mdl',
        'models/humans/male_shared.mdl',
        'models/humans/male_ss.mdl',
        'models/humans/male_gestures.mdl',
        'models/humans/male_postures.mdl',
    ]
    b.bake_anims('Odessa', 'models/odessa.mdl', includes, 'OdessaAnims')
    b.bake_face('models/odessa.mdl', 'odessa', 'OdessaFace', 0)
    print('textures:', len(b.tex_done), sorted(b.tex_done.values()))

if __name__ == '__main__':
    main()
