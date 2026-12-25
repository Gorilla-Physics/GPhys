# models/gibs/hgibs*.mdl -> OBJ (Source units, imported at 0.019) + PNG for Models/HL2Props/Gibs
# OBJ axes: write (y, z, x) so Unity's OBJ import (x -> -x) lands on HL2->Unity (-y, z, x)
import struct, os, io, re, uuid
from srctools.vpk import VPK
from srctools.vtf import VTF
HL2 = r"C:\Program Files (x86)\Steam\steamapps\common\Half-Life 2"
OUT = os.path.abspath("out/gibs")
misc = VPK(HL2 + r"\hl2\hl2_misc_dir.vpk"); tex = VPK(HL2 + r"\hl2\hl2_textures_dir.vpk")
def cstr(b, o): return b[o:b.index(b'\0', o)].decode('latin1')

def geometry(name):
    d = misc['models/gibs/'+name+'.mdl'].read(); vvd = misc['models/gibs/'+name+'.vvd'].read(); vtx = misc['models/gibs/'+name+'.dx90.vtx'].read()
    nlodv = struct.unpack_from('<8i', vvd, 16); nfix, ofix, overt, _ = struct.unpack_from('<4i', vvd, 48)
    raw = [struct.unpack_from('<3f3f2f', vvd, overt+i*48+16) for i in range(nlodv[0])]
    if nfix:
        vs = []
        for f in range(nfix):
            lod, src, cnt = struct.unpack_from('<3i', vvd, ofix+f*12)
            if lod >= 0: vs.extend(raw[src:src+cnt])
        raw = vs
    nt, ot = struct.unpack_from('<2i', d, 204)
    texn = [cstr(d, ot+i*64+struct.unpack_from('<i', d, ot+i*64)[0]) for i in range(nt)]
    ncd, ocd = struct.unpack_from('<2i', d, 212)
    cds = [cstr(d, struct.unpack_from('<i', d, ocd+i*4)[0]).replace('\\', '/').strip('/') for i in range(ncd)]
    nbp, obp = struct.unpack_from('<2i', d, 232); _, obpv = struct.unpack_from('<2i', vtx, 28)
    verts = []; vmap = {}; subs = {}
    for bp in range(nbp):
        bpo = obp+bp*16; nmod, modi = struct.unpack_from('<i', d, bpo+4)[0], struct.unpack_from('<i', d, bpo+12)[0]
        vbp = obpv+bp*8; _, vmo = struct.unpack_from('<2i', vtx, vbp)
        for mi in range(nmod):
            mo = bpo+modi+mi*148; nmesh, meshi, _, verti = struct.unpack_from('<4i', d, mo+72)
            vmod = vbp+vmo+mi*8; _, lodo = struct.unpack_from('<2i', vtx, vmod); vlod = vmod+lodo; _, mesho = struct.unpack_from('<2i', vtx, vlod)
            for me in range(nmesh):
                mso = mo+meshi+me*116; mat, _, _, mvo = struct.unpack_from('<4i', d, mso)
                vme = vlod+mesho+me*9; nsg, sgo = struct.unpack_from('<2i', vtx, vme)
                for sg in range(nsg):
                    so = vme+sgo+sg*25; nv, vo, ni, io_, _, _ = struct.unpack_from('<6i', vtx, so)
                    loc = []
                    for k in range(nv):
                        gi = verti//48+mvo+struct.unpack_from('<H', vtx, so+vo+k*9+4)[0]
                        if gi not in vmap: vmap[gi] = len(verts); verts.append(raw[gi])
                        loc.append(vmap[gi])
                    idx = [loc[struct.unpack_from('<H', vtx, so+io_+k*2)[0]] for k in range(ni)]
                    subs.setdefault(texn[mat], []).extend(idx)
    return verts, subs, cds

def main():
    os.makedirs(OUT, exist_ok=True)
    textures = set()
    for name in ['hgibs', 'hgibs_scapula', 'hgibs_rib', 'hgibs_spine']:
        verts, subs, cds = geometry(name)
        o = [f"# models/gibs/{name}.mdl (Half-Life 2), Source units; import at globalScale 0.019", f"mtllib {name}.mtl"]
        for p in verts: o.append(f"v {p[1]:.5f} {p[2]:.5f} {p[0]:.5f}")
        for p in verts: o.append(f"vt {p[6]:.5f} {1-p[7]:.5f}")
        for p in verts: o.append(f"vn {p[4]:.5f} {p[5]:.5f} {p[3]:.5f}")
        mtl = []
        for m, idx in subs.items():
            o.append(f"usemtl {m}"); mtl.append(f"newmtl {m}\nKd 1 1 1\n")
            for k in range(0, len(idx), 3):
                a, b, c = (i+1 for i in idx[k:k+3])
                o.append(f"f {a}/{a}/{a} {c}/{c}/{c} {b}/{b}/{b}")
            textures.add((m, cds[0]))
        open(os.path.join(OUT, name+'.obj'), 'w', newline='\n').write('\n'.join(o)+'\n')
        open(os.path.join(OUT, name+'.mtl'), 'w', newline='\n').write('\n'.join(mtl))
        print(name, len(verts), {k: len(v)//3 for k, v in subs.items()})
    for m, cd in textures:
        vmt = misc[('materials/'+cd+'/'+m+'.vmt').lower()].read().decode('latin1')
        print(m, vmt.replace('\n', ' ')[:300])
        for key in ('basetexture', 'bumpmap'):
            r = re.search(r'"\$'+key+r'"\s+"([^"]+)"', vmt, re.I)
            if not r: continue
            path = 'materials/'+r.group(1).replace('\\', '/').lower()+'.vtf'
            src = tex if path in tex else misc
            v = VTF.read(io.BytesIO(src[path].read())); v.load()
            v.get().to_PIL().save(os.path.join(OUT, path.split('/')[-1][:-4]+'.png'))

main()
