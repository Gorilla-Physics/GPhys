import glob, json, os, collections
from srctools.bsp import BSP
root=r"C:\Program Files (x86)\Steam\steamapps\common\Half-Life 2\hl2\maps"
examples={}; counts=collections.Counter()
keep={'classname','model','origin','angles','spawnflags','skin','rendercolor','renderamt','rendermode','additionalequipment','scenefile','m_iszplay','m_iszidle','m_iszentry','m_iszpostidle','vehiclescript','npctype','soundscape','message','texture','material','sequence','defaultanim'}
for m in sorted(glob.glob(root+r"\*.bsp")):
    try: b=BSP(m)
    except Exception as e: print('skip',m,e); continue
    ents=list(b.ents.entities)
    names={e['targetname'].lower() for e in ents if e['targetname']}
    for e in ents:
        cls=e['classname']; counts[cls]+=1
        if cls in examples: continue
        kv={}
        dropped=[]
        for k,v in e.items():
            lk=k.lower()
            if lk in ('targetname','parentname','target','filtername','damagefilter','hammerid'): dropped.append(k); continue
            if lk not in keep and v and v.lower().rstrip('*') in names: dropped.append(k); continue
            kv[k]=v
        examples[cls]={'map':os.path.basename(m),'keys':kv,'brush':e['model'].startswith('*'),'outputs':len(list(e.outputs)),'dropped':dropped}
json.dump({'examples':examples,'counts':counts},open('examples.json','w'),indent=1)
print(len(examples),'classes')
