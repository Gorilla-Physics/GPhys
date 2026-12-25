import hashlib
import io
import os
import re
import shutil
from pathlib import Path

from srctools.vpk import VPK
from srctools.vtf import VTF

HL2 = Path('C:/Program Files (x86)/Steam/steamapps/common/Half-Life 2')
UNITY = Path('C:/Users/Admin/GPhysUnity')
GPHYS = UNITY / 'Assets/BundledAssets/GPhys'
FX = GPHYS / 'HL2FX'
VORT = GPHYS / 'NPCs/Vortigaunt'
TEMPLATE_TEX_META = GPHYS / 'Models/gunship/Effects/Textures/light_glow02.png.meta'
TEMPLATE_MAT = GPHYS / 'Models/gunship/Effects/Materials/yellowflare_noz.mat'
TEMPLATE_MAT_META = GPHYS / 'Models/gunship/Effects/Materials/yellowflare_noz.mat.meta'
TEMPLATE_WAV_META = GPHYS / 'NPCs/AlyxVance/Audio/alyx_al_excuse01.wav.meta'
HAS_WAV_META = TEMPLATE_WAV_META.exists()
TEMPLATE_BYTES_META = GPHYS / 'NPCs/Odessa/OdessaAnims.bytes.meta'
PREFAB = GPHYS / 'Prefabs/HL2FX.prefab'


def guid_for(name):
    return hashlib.md5(('gphys_vortigaunt_' + name).encode()).hexdigest()


def write_meta(path, template, name):
    if not template.exists():
        return
    text = template.read_text(encoding='utf-8')
    text = re.sub(r'guid: [0-9a-f]{32}', 'guid: ' + guid_for(name), text, count=1)
    text = re.sub(r'assetBundleName:.*', 'assetBundleName: gphys', text, count=1)
    Path(str(path) + '.meta').write_text(text, encoding='utf-8')


def write_bytes_meta(path, name):
    g = guid_for(name)
    Path(str(path) + '.meta').write_text(
        'fileFormatVersion: 2\nguid: ' + g +
        '\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: gphys\n  assetBundleVariant: \n',
        encoding='utf-8')


def vpk_find(packs, match):
    for pack in packs:
        if not pack.exists():
            continue
        with VPK(str(pack)) as v:
            for f in v:
                full = (f.dir + '/' + f.filename + '.' + f.ext).lower()
                if match(full, f):
                    return f.read()
    raise FileNotFoundError(match)


def extract_vtf(packs, name, out_png):
    data = vpk_find(packs, lambda full, f: (full.endswith('/' + name + '.vtf') or full.endswith('/' + name + '.vtf.vtf')))
    img = VTF.read(io.BytesIO(data)).get().to_PIL()
    out_png.parent.mkdir(parents=True, exist_ok=True)
    img.save(out_png)


def extract_wav(packs, base, out_wav):
    def match(full, f):
        return full.endswith('/' + base) or full.endswith('/' + base + '.wav')
    data = vpk_find(packs, match)
    out_wav.parent.mkdir(parents=True, exist_ok=True)
    out_wav.write_bytes(data)


def make_material(name, tex_guid, color=None):
    text = TEMPLATE_MAT.read_text(encoding='utf-8')
    text = re.sub(r'm_Name: .*', 'm_Name: ' + name, text, count=2)
    text = re.sub(r'm_Texture: \{fileID: 2800000, guid: [0-9a-f]{32}, type: 3\}',
                  'm_Texture: {fileID: 2800000, guid: ' + tex_guid + ', type: 3}', text, count=1)
    if color is not None:
        r, g, b, a = color
        text = re.sub(r'- _Tint: \{r: [0-9.]+, g: [0-9.]+, b: [0-9.]+, a: [0-9.]+\}',
                      f'- _Tint: {{r: {r}, g: {g}, b: {b}, a: {a}}}', text, count=1)
    out = FX / 'Materials' / (name + '.mat')
    out.write_text(text, encoding='utf-8')
    write_meta(out, TEMPLATE_MAT_META, 'mat_' + name)
    return guid_for('mat_' + name)


def add_prefab_children(children):
    text = PREFAB.read_text(encoding='utf-8')
    root_id = '7468413103493342276'
    docs = re.findall(r'^--- !u!(\d+) &(-?\d+)\n(.*?)(?=^--- |\Z)', text, re.M | re.S)
    by_id = {int(i): (int(t), body) for t, i, body in docs}
    root_body = by_id[int(root_id)][1]
    existing_names = set(re.findall(r'^  m_Name: (.+)$', text, re.M))
    additions = []
    new_child_ids = []
    seed = 9100000000000000000
    for name, mat_guid in children:
        name = name
        if name in existing_names:
            continue
        seed += 100
        go_id, tr_id, mf_id, mr_id = seed + 1, seed + 2, seed + 3, seed + 4
        new_child_ids.append(tr_id)
        go = f'''--- !u!1 &{go_id}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {tr_id}}}
  - component: {{fileID: {mf_id}}}
  - component: {{fileID: {mr_id}}}
  m_Layer: 0
  m_Name: {name}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
'''
        tr = f'''--- !u!4 &{tr_id}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {{fileID: {root_id}}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
'''
        mf = f'''--- !u!33 &{mf_id}
MeshFilter:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Mesh: {{fileID: 0}}
'''
        mr = f'''--- !u!23 &{mr_id}
MeshRenderer:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {go_id}}}
  m_Enabled: 0
  m_CastShadows: 0
  m_ReceiveShadows: 0
  m_DynamicOccludee: 1
  m_StaticShadowCaster: 0
  m_MotionVectors: 1
  m_LightProbeUsage: 1
  m_ReflectionProbeUsage: 1
  m_RayTracingMode: 2
  m_RayTraceProcedural: 0
  m_RayTracingAccelStructBuildFlagsOverride: 0
  m_RayTracingAccelStructBuildFlags: 1
  m_SmallMeshCulling: 1
  m_RenderingLayerMask: 1
  m_RendererPriority: 0
  m_Materials:
  - {{fileID: 2100000, guid: {mat_guid}, type: 2}}
  m_StaticBatchInfo:
    firstSubMesh: 0
    subMeshCount: 0
  m_StaticBatchRoot: {{fileID: 0}}
  m_ProbeAnchor: {{fileID: 0}}
  m_LightProbeVolumeOverride: {{fileID: 0}}
  m_ScaleInLightmap: 1
  m_ReceiveGI: 1
  m_PreserveUVs: 0
  m_IgnoreNormalsForChartDetection: 0
  m_ImportantGI: 0
  m_StitchLightmapSeams: 1
  m_SelectedEditorRenderState: 3
  m_MinimumChartSize: 4
  m_AutoUVMaxDistance: 0.5
  m_AutoUVMaxAngle: 89
  m_LightmapParameters: {{fileID: 0}}
  m_SortingLayerID: 0
  m_SortingLayer: 0
  m_SortingOrder: 0
  m_AdditionalVertexStreams: 
'''
        additions.append(go + tr + mf + mr)
        existing_names.add(name)
    if not new_child_ids:
        return
    child_lines = ''.join(f'  - {{fileID: {i}}}\n' for i in new_child_ids)
    new_root = root_body.replace('  m_Children:\n', '  m_Children:\n' + child_lines, 1)
    old = f'--- !u!4 &{root_id}\n' + root_body
    text = text.replace(old, f'--- !u!4 &{root_id}\n' + new_root, 1)
    if not text.endswith('\n'):
        text += '\n'
    text += ''.join(additions)
    PREFAB.write_text(text, encoding='utf-8')


def main():
    packs = [HL2 / 'ep2/ep2_pak_dir.vpk', HL2 / 'hl2/hl2_textures_dir.vpk',
             HL2 / 'hl2/hl2_misc_dir.vpk', HL2 / 'hl2/hl2_sound_misc_dir.vpk']
    tex_names = {
        'bendibeam': 'vortigaunt_bendibeam',
        'vortring1-': 'vortigaunt_vortring1',
        'particle_glow_08': 'vortigaunt_glow_08',
        'particle_glow_06': 'vortigaunt_glow_06',
        'particle_glow_05': 'vortigaunt_glow_05',
        'particle_swirl_03': 'vortigaunt_swirl_03',
        'particle_swirl_04': 'vortigaunt_swirl_04',
        'particle_electrical_arc': 'vortigaunt_electrical_arc',
    }
    mat_children = []
    (FX / 'Textures').mkdir(parents=True, exist_ok=True)
    (FX / 'Materials').mkdir(parents=True, exist_ok=True)
    (FX / 'Audio').mkdir(parents=True, exist_ok=True)
    for src, mat in tex_names.items():
        png = FX / 'Textures' / (mat + '.png')
        extract_vtf(packs, src, png)
        tex_guid = guid_for('tex_' + mat)
        write_meta(png, TEMPLATE_TEX_META, 'tex_' + mat)
        mat_guid = make_material(mat, tex_guid)
        mat_children.append((mat, mat_guid))
    add_prefab_children(mat_children)

    audio = {
        'vortfx_attack_charge': 'attack_charge.wav',
        'vortfx_attack_shoot': 'attack_shoot.wav',
        'vortfx_shoot1': 'vort_attack_shoot1.wav',
        'vortfx_shoot2': 'vort_attack_shoot2.wav',
        'vortfx_shoot3': 'vort_attack_shoot3.wav',
        'vortfx_shoot4': 'vort_attack_shoot4.wav',
        'vortfx_swing1': 'claw_swing1.wav',
        'vortfx_swing2': 'claw_swing2.wav',
        'vortfx_claw_hit': 'foot_hit.wav',
        'vortfx_foot1': 'vort_foot1.wav',
        'vortfx_foot2': 'vort_foot2.wav',
        'vortfx_foot3': 'vort_foot3.wav',
        'vortfx_foot4': 'vort_foot4.wav',
        'vortfx_explode1': 'vort_explode1.wav',
        'vortfx_explode2': 'vort_explode2.wav',
        'vortfx_heal_loop': 'health_charge.wav',
        'vortfx_suit_charge': 'suitcharge1.wav',
        'vortfx_suit_on': 'suitchargeok1.wav',
    }
    for out_name, src in audio.items():
        wav = FX / 'Audio' / (out_name + '.wav')
        extract_wav(packs, src, wav)
        if HAS_WAV_META:
            write_meta(wav, TEMPLATE_WAV_META, 'wav_' + out_name)
        else:
            write_bytes_meta(wav, 'wav_' + out_name)
    for p in VORT.rglob('*'):
        if p.is_file() and p.suffix == '.bytes':
            write_bytes_meta(p, 'bytes_' + p.stem)
        elif p.is_file() and p.suffix == '.png':
            write_meta(p, TEMPLATE_TEX_META, 'png_' + p.stem)
    print('HL2FX port:', len(tex_names), 'materials/textures,', len(audio), 'sounds')


if __name__ == '__main__':
    main()
