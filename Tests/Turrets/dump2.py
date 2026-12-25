import sys; sys.path.insert(0, '.')
from srcmdl import Mdl, get
for p in sys.argv[1:]:
    m = Mdl(p); print('=====', p, 'v', m.version, 'eye', m.eye_position, 'hull', m.hull, 'includes', m.includes)
    for i, b in enumerate(m.bones): print(' bone', i, b['name'], b['parent'], [round(x, 2) for x in b['pos']], 'rot', [round(x, 3) for x in b['rot']], 'flags', hex(b['flags']))
    for a in m.attachments: l = a['local']; print(' att', a['name'], 'bone', a['bone'], 'pos', [round(l[3], 2), round(l[7], 2), round(l[11], 2)])
    for pp in m.pose_params: print(' pose', pp)
    for h in m.hitboxes: print(' hb', h)
    for a in m.anims: print(' anim', a['name'], a['fps'], a['numframes'], 'flags', hex(a['flags']), 'mv', a['movements'])
    for s in m.seqs:
        print(' seq', s['name'], s['activity'], 'flags', hex(s['flags']), 'grp', s['groupsize'], 'param', s['paramindex'], s['paramstart'], s['paramend'], 'anims', s['anims'], 'auto', s['autolayers'], 'ev', s['events'], 'fade', s['fadein'], s['fadeout'], 'w', [round(x,2) for x in s['weights']])
