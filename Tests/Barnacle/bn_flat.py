import json, os
j=json.load(open('out/barnacle.json'))
m=j['mesh']; bi=[]; bw=[]
for ws in m['bw']:
    ws=sorted(ws,key=lambda x:-x[1])[:4]; s=sum(w for _,w in ws) or 1
    ws=ws+[(0,0.0)]*(4-len(ws))
    for b,w in ws: bi.append(b); bw.append(w/s)
def fl(a): return [x for v in a for x in v]
mats=[]
for k,v in j['materials'].items():
    fr=[float(x) for x in v['fresnel'].strip('[]').split()]
    mats.append(dict(name=k,base=v['base'],bump=v['bump'],phongboost=v['phongboost'],phongexponent=v['phongexponent'],fresnel=fr,halflambert=v['halflambert'],translucent=v['translucent']))
out=dict(name='barnacle',
 bones=[dict(name=b['name'],parent=b['parent'],pos=b['pos'],rot=b['rot'],bindPos=b['bindWorldPos'],bindRot=b['bindWorldRot']) for b in j['bones']],
 attachments=j['attachments'], hitboxes=j['hitboxes'],
 pos=fl(m['pos']), nrm=fl(m['nrm']), uv=fl(m['uv']), bwIdx=bi, bwW=bw,
 subs=[dict(material=s['material'],tris=s['tris']) for s in m['sub']],
 materials=mats,
 sequences=[dict(label=s['label'],act=s['act'],weight=s['weight'],loop=s['loop']) for s in j['sequences']])
json.dump(out,open('out/barnacle_unity.json','w'))
print(len(out['pos'])//3, [s['label'] for s in out['sequences']])
