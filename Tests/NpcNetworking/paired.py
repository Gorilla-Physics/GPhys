"""Drive two isolated TestArena clients on localhost. No Photon lobby is required."""
import base64
import csv
import json
import math
from pathlib import Path
import socket
import sys
import time
import uuid

ROSTER = """Citizen_P CitizenRebel_P CitizenMedic_P CitizenRefugee_P
MetrocopPistol_P MetrocopSmg1_P MetrocopStunstick_P
CombineSoldier_P CombineSoldierRifleman_P CombineSoldierShotgunner_P CombineSoldierPrisonGuard_P
CombineSoldierPrisonRifleman_P CombineSoldierPrisonShotgunner_P CombineSoldierElite_P
Zombie_P ZombieTorso_P FastZombie_P FastZombieTorso_P PoisonZombie_P
Headcrab_P SlowHeadcrab_P PoisonHeadcrab_P BabyHeadcrab_P Barnacle_P
BarneyCalhounNpc_P AlyxVance_P EliVance_P IsaacKleiner_P JudithMossman_P WallaceBreen_P GMan_P
ArneMagnusson_P OdessaCubbage_P Monk_P Vortigaunt""".split()


NO_BODY = set("""Barnacle_P ArneMagnusson_P EliVance_P GMan_P IsaacKleiner_P
JudithMossman_P WallaceBreen_P""".split())


class Client:
    def __init__(self, port):
        self.socket = socket.create_connection(('127.0.0.1', port), 90)
        self.reader = self.socket.makefile('rb')

    def call(self, command):
        self.socket.sendall((command + '\n').encode())
        result = json.loads(self.reader.readline())
        if not result.get('ok'):
            raise RuntimeError((command[:35], result))
        return result

    def pair(self, command):
        return self.call('pair ' + command)


def compare(a, b):
    def diff(k):
        x, y = a.get(k, {}), b.get(k, {})
        return max((abs(x.get(i,0)-y.get(i,0)) for i in set(x)|set(y)), default=0)
    angles, distances = [], []
    for name, v in a.get('bones',{}).items():
        u = b.get('bones',{}).get(name)
        if u:
            dot = sum(x*y for x,y in zip(v[:4],u[:4]))
            angles.append(math.degrees(2*math.acos(min(1,abs(dot)))))
            distances.append(math.dist(v[4:],u[4:]))
    return dict(skins=sorted(a.get('skins',[]))==sorted(b.get('skins',[])),flex=round(diff('flex'),2),
                bones=len(angles),angle=round(max(angles,default=0),2),cm=round(max(distances,default=0)*100,2))


def run(key, owner, receiver, folder):
    def both(cmd):
        return [c.pair(cmd) for c in (owner,receiver)]

    def relay():
        data = owner.pair('send')['packet']
        receiver.pair('receive ' + base64.b64encode(data.encode()).decode())

    both('clear')
    time.sleep(.1)
    spawn_id = 'created_obj_'+uuid.uuid4().hex
    owner.pair('spawn '+key+' local '+spawn_id)
    receiver.pair('spawn '+key+' remote '+spawn_id)
    time.sleep(3.5 if key == 'CitizenRebel_P' else .2)
    for _ in range(4):
        relay()
        time.sleep(.05)
    receiver.pair('record')
    result = dict(name=key)
    result.update(owner.pair('attack'))
    samples, captured = [], []
    for i in range(5):
        if i == 2:
            owner.call('timescale 0')
            relay()
            time.sleep(.04)
            receiver.call('timescale 0')
        relay()
        time.sleep(.045)
        captured.append(receiver.pair('tick'))
        samples.append(both('look'))
        if i == 2:
            for c in (owner,receiver):
                c.call('timescale 1')
    a,b = samples[2]
    result['face'] = a.get('face') == b.get('face')
    result['seq'] = a.get('sequence') == b.get('sequence')
    result['expression'] = len(a['live'].get('flex',{}))
    result['live'] = compare(a['live'],b['live'])
    relay()
    both('kill')
    result['body_packets'] = 0
    for i in range(4):
        time.sleep(.08)
        owner.call('timescale 0')
        body = owner.pair('body').get('body')
        if body:
            receiver.pair('follow '+body)
            result['body_packets'] += 1
        captured.append(receiver.pair('tick'))
        samples.append(both('look'))
        owner.call('timescale 1')
    result['held_corpses'] = True
    a,b = samples[-1]
    result['death'] = [a['dead'],b['dead']]
    result['dolls'] = [bool(a['doll']),bool(b['doll'])]
    result['corpse'] = compare(a['doll'],b['doll'])
    film = receiver.pair('save')
    result['tracks'] = [(t['kind'],t['start'],t['end'],t['changes']) for t in film['tracks']]
    for at,kind in [(3,'live'),(9,'doll')]:
        ref = captured[at-1][kind]
        if ref:
            for t in film['tracks']:
                if 'f'+str(at) in t and t['kind'] == ('Npc' if kind=='live' else 'Ragdoll'):
                    result['film_'+kind] = compare(ref,t['f'+str(at)])
                    break
    (folder/(key+'.json')).write_text(json.dumps(dict(samples=samples,captured=captured,film=film,result=result)))
    return result


def summarize(folder, keys):
    """Compare each recorded sample with the receiver at the instant it called Tick."""
    failed = []
    with (folder/'comparison.csv').open('w', newline='') as stream:
        table = csv.writer(stream)
        table.writerow(['NPC','attack clip','same model','same renderers','same sequence','max face delta',
                        'max live angle (deg)','death on both','corpse packets','max corpse angle (deg)',
                        'max corpse face delta','film samples','max playback angle (deg)','max playback face delta','issues'])
        for key in keys:
            file = folder/(key+'.json')
            if not file.exists():
                table.writerow([key]+['']*13+['no results'])
                failed.append(key)
                continue
            data = json.loads(file.read_text())
            r = data['result']
            issues = []
            live = r['live']
            if not r['face'] or not r['seq'] or not live['skins'] or not live['bones']:
                issues.append('live model or sequence')
            if live['angle'] > 3:
                issues.append('live pose')
            if key.startswith(('Metrocop', 'CombineSoldier', 'CitizenMedic_', 'CitizenRebel_')):
                for side in data['samples'][2]:
                    if not any('cit_prop_w_' in skin for skin in side['live']['skins']):
                        issues.append('weapon missing')
                        break
            if live['flex'] > .25:
                issues.append('expression')
            if not all(r['death']):
                issues.append('death')
            body = r['corpse']
            if key not in NO_BODY or any(r['dolls']):
                if not all(r['dolls']) or r['body_packets'] != 4 or not body['skins'] or not body['bones']:
                    issues.append('corpse missing')
                if body['angle'] > 1 or body['flex'] > .25:
                    issues.append('corpse pose')
            if len(data['captured']) != 9:
                issues.append('sample count')
            if r.get('held_corpses') and any(r['dolls']):
                for frame in range(5, 9):
                    sent = data['samples'][frame][0]['doll']
                    received = data['captured'][frame]['doll']
                    match = compare(sent, received)
                    if not match['skins'] or not match['bones'] or match['angle'] > 1 or match['flex'] > .25:
                        issues.append(f'corpse packet {frame-4}')
                    body['angle'] = max(body['angle'], match['angle'])
                    body['flex'] = max(body['flex'], match['flex'])
            replay = []
            for frame, captured in enumerate(data['captured'],1):
                kind = 'Ragdoll' if captured['doll'] else 'Npc'
                reference = captured['doll'] or captured['live']
                active = [t for t in data['film']['tracks'] if 'f'+str(frame) in t]
                if captured['doll'] and any(t['kind']=='Npc' and t['f'+str(frame)]['skins'] for t in active):
                    issues.append(f'frame {frame} living model still visible')
                playing = [t['f'+str(frame)] for t in active if t['kind']==kind]
                if len(playing)!=1 or not reference:
                    issues.append(f'frame {frame} missing or duplicated')
                    continue
                check = compare(reference,playing[0])
                replay.append(check)
                if not check['skins'] or set(reference['bones'])!=set(playing[0]['bones']):
                    issues.append(f'frame {frame} model')
            angle = max((x['angle'] for x in replay),default=0)
            flex = max((x['flex'] for x in replay),default=0)
            if angle > .2 or flex > .06:
                issues.append('playback pose')
            if issues:
                failed.append(key)
            table.writerow([key,r.get('attack',''),r['face'],live['skins'],r['seq'],live['flex'],
                            live['angle'],all(r['death']),r['body_packets'],body['angle'],body['flex'],
                            len(replay),angle,flex,', '.join(issues)])
    return failed


if __name__ == '__main__':
    out=Path(sys.argv[1])
    out.mkdir(exist_ok=True, parents=True)
    keys = sys.argv[2:] or ROSTER
    if keys[0] == '--report':
        sys.exit(bool(summarize(out, keys[1:] or ROSTER)))
    clients = Client(27951), Client(27952)
    errors = False
    for key in keys:
        try:
            print(json.dumps(run(key,*clients,out)),flush=True)
        except Exception as ex:
            errors = True
            print(json.dumps(dict(name=key,error=str(ex))),flush=True)
    for client in clients:
        client.pair('clear')
    sys.exit(bool(summarize(out, keys)) or errors)
