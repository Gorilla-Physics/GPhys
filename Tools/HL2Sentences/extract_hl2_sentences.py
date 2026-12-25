# Extracts the HL2 metropolice / combine soldier radio sentences and the 357 fire sounds
# from the HL2 VPKs into the GPhysUnity bundle folder, and writes a merged sentences.txt.
# usage: python -I extract_hl2_sentences.py <hl2 dir> <server sentences.txt> <unity audio out dir> <sentences out>
import os, re, struct, sys

def read_vpk(dir_path):
    entries = {}
    with open(dir_path, 'rb') as f:
        sig, ver, tree = struct.unpack('<III', f.read(12))
        if sig != 0x55AA1234: raise SystemExit('not a vpk: ' + dir_path)
        header = 12 if ver == 1 else 28
        if ver == 2: f.read(16)
        def cstr():
            b = bytearray()
            while True:
                c = f.read(1)
                if c in (b'\0', b''): return b.decode('latin-1')
                b += c
        while True:
            ext = cstr()
            if not ext: break
            while True:
                path = cstr()
                if not path: break
                while True:
                    name = cstr()
                    if not name: break
                    crc, pre, arc, off, ln, term = struct.unpack('<IHHIIH', f.read(18))
                    preload = f.read(pre)
                    full = (name if path == ' ' else path + '/' + name) + '.' + ext
                    entries[full.lower()] = (arc, off, ln, preload)
    base = dir_path[:-len('_dir.vpk')]
    def get(p):
        e = entries.get(p.lower())
        if not e: return None
        arc, off, ln, preload = e
        if ln == 0: return preload
        src = dir_path if arc == 0x7FFF else '%s_%03d.vpk' % (base, arc)
        if arc == 0x7FFF: off += header + tree
        with open(src, 'rb') as a:
            a.seek(off)
            return preload + a.read(ln)
    return get

def strip(line):
    line = re.sub(r'\{[^}]*\}', '', line)
    return line.split('//')[0].rstrip()

hl2, server, out_dir, out_txt = sys.argv[1:5]
vpks = [read_vpk(os.path.join(hl2, n)) for n in ('hl2_sound_vo_english_dir.vpk', 'hl2_sound_misc_dir.vpk')]
def fetch(p):
    for v in vpks:
        d = v(p)
        if d: return d
    return None

lines = []
for raw in open(os.path.join(hl2, 'scripts', 'sentences.txt'), encoding='latin-1'):
    line = strip(raw.strip())
    name = line.split(' ', 1)[0] if line else ''
    if re.match(r'^(COMBINE_|METROPOLICE_|V_)', name): lines.append(line)

clips = set()
voices = ('npc/metropolice/vo/', 'npc/combine_soldier/vo/')
for line in lines:
    folders = [''] if not line.startswith('V_') else list(voices)
    for tok in re.sub(r'\([^)]*\)', ' ', line).split()[1:]:
        tok = tok.strip(',.]')
        if not tok or tok.startswith('V_'): continue
        if tok.endswith('/'): folders = [tok]; continue
        if '/' in tok: clips.add(tok); continue
        for folder in folders:
            if folder and (folders == [folder] or fetch('sound/' + folder + tok + '.wav')): clips.add(folder + tok)

os.makedirs(out_dir, exist_ok=True)
missing = []
for clip in sorted(clips):
    data = fetch('sound/' + clip + '.wav')
    if not data: missing.append(clip); continue
    with open(os.path.join(out_dir, clip.replace('/', '_') + '.wav'), 'wb') as w: w.write(data)
for n in ('357_fire2', '357_fire3'):
    data = fetch('sound/weapons/357/%s.wav' % n)
    if not data: missing.append(n); continue
    with open(os.path.join(out_dir, n + '.wav'), 'wb') as w: w.write(data)

kept = [l.rstrip('\r\n') for l in open(server, encoding='latin-1')
        if not re.match(r'^(COMBINE_|METROPOLICE_|V_)', l)]
with open(out_txt, 'w', encoding='latin-1', newline='\n') as w:
    w.write('\n'.join(kept).rstrip() + '\n\n// Half-Life 2 Combine radio (npc/metropolice, npc/combine_soldier, npc/overwatch)\n')
    w.write('\n'.join(lines) + '\n')
print('sentences', len(lines), 'clips', len(clips), 'missing', len(missing))
for m in missing: print('  missing', m)
