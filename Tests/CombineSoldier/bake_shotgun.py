"""Bake rigid visual props into the citizen GSMD v1 format. Requires srctools, numpy, Pillow."""
from srctools.vpk import VPK
from srctools.vtf import VTF
import struct,io
from pathlib import Path
import sys
out=Path(r'C:/Users/Admin/GPhysUnity/Assets/BundledAssets/GPhys/NPCs/Citizen/Props')
out.mkdir(parents=True,exist_ok=True)
root=Path(r'C:\Program Files (x86)\Steam\steamapps\common\Half-Life 2\hl2')
packs=[VPK(root/('hl2_'+s+'_dir.vpk')) for s in ('pak','misc','textures')]
def get(path):
 for p in packs:
  if path in p:return p[path].read()
 raise KeyError(path)

import numpy as np,re
basis=np.array([[0.,-1,0],[0,0,1],[1,0,0]])
def transform(m):
    return basis@m[:,:3]@basis.T, basis@m[:,3]*.019

def matrix(offset):
    return np.array(u(mdl,offset,'12f')).reshape(3,4)

def string(value):
    raw=value.encode()
    write('i',len(raw))
    file.write(raw)

def write(fmt,*args):
    file.write(struct.pack('<'+fmt,*args))

for item,key in (('w_shotgun','cit_prop_w_shotgun'),('w_grenade','cit_prop_w_grenade')):
 name='models/weapons/'+item
 mdl,vvd,vtx=[get(name+ext) for ext in ('.mdl','.vvd','.dx90.vtx')]
 def u(data,off,fmt='i'):return struct.unpack_from('<'+fmt,data,off)
 def i(off,data=mdl):return u(data,off)[0]
 def s(off):return mdl[off:mdl.index(0,off)].decode().replace('\\','/').lower()
 def rel(off):return s(off+i(off))
 tex=[rel(i(208)+k*64) for k in range(i(204))]
 dirs=[s(i(i(216)+k*4)) for k in range(i(212))]
 bp=i(236);model=bp+i(bp+12)
 assert i(4) in (44,45) and i(8)==i(8,vvd)==i(16,vtx)
 assert i(232)==1 and i(bp+4)==1 and i(0,vtx)==7
 vertices=np.frombuffer(vvd,dtype='<f4',count=i(16,vvd)*12,offset=i(56,vvd)).reshape(-1,12)
 parts=[]
 for k in range(i(48,vvd)):
    _,start,count=u(vvd,i(52,vvd)+12*k,'3i')
    parts.append(vertices[start:start+count])
 if parts: vertices=np.concatenate(parts)
 body=i(32,vtx)
 vm=body+i(body+4,vtx)
 lod=vm+i(vm+4,vtx)
 assert i(lod,vtx)==i(model+72)
 with (out/(key+'.bytes')).open('wb') as file:
    write('4si',b'GSMD',1)
    string(key)
    write('ii',0,i(156))
    for j in range(i(156)):
        p=i(160)+216*j
        string(rel(p))
        write('i',i(p+4))
        pos=basis@u(mdl,p+32,'3f')*.019
        q=u(mdl,p+44,'4f')
        write('7f',*pos,*(-basis@q[:3]),q[3])
        rot,trans=transform(matrix(p+96))
        write('12fi',*rot.T.flat,*trans,0)
    write('i',i(240))
    for j in range(i(240)):
        p=i(244)+92*j
        string(rel(p))
        rot,trans=transform(matrix(p+12))
        write('i12f',i(p+8),*trans,*rot.T.flat)
    write('iii',0,0,i(model+72))
    for j in range(i(model+72)):
        p=model+i(model+76)+116*j
        mat,_,count,base=u(mdl,p,'4i')
        t=tex[u(mdl,i(228)+2*mat,'H')[0]]
        vmt=get('materials/'+dirs[0]+t+'.vmt').decode()
        path=re.search(r'"\$basetexture"\s*"([^"]+)"',vmt,re.I)[1].lower()
        image=VTF.read(io.BytesIO(get('materials/'+path+'.vtf'))).get().to_PIL()
        texture=key+'_'+t
        image.save(out/(texture+'.png'))
        string(t)
        string(texture)
        write('ii',0,count)
        rows=vertices[base:base+count]
        for row in rows:
            bones=row[3:4].view('uint8')
            weights=np.rint(255*row[:3]).astype(int)
            weights[0]+=255-weights.sum()
            write('3f3h2f6B',*(basis@row[4:7]*.019),*np.rint(basis@row[7:10]*32767).clip(-32767,32767).astype(int),
                  row[10],1-row[11],*bones[:3],*weights)
        mesh=lod+i(lod+4,vtx)+9*j
        indices=[]
        for k in range(i(mesh,vtx)):
            group=mesh+i(mesh+4,vtx)+25*k
            n,vo,ni,ioff,ns,so=u(vtx,group,'6i')
            mapping=[u(vtx,group+vo+9*x+4,'H')[0] for x in range(n)]
            for h in range(ns):
                size,start,_,_,_,flag=u(vtx,group+so+h*27,'4ihB')
                assert flag==1 and size%3==0
                indices.extend(mapping[x] for x in u(vtx,group+ioff+start*2,str(size)+'H'))
        ids=np.array(indices).reshape(-1,3)
        xyz=rows[ids,4:7]
        alignment=np.cross(xyz[:,1]-xyz[:,0],xyz[:,2]-xyz[:,0])*rows[ids,7:10].mean(axis=1)
        if np.median(alignment.sum(axis=1))>0: ids=ids[:,::-1]
        write('i',ids.size)
        file.write(ids.astype('<i4').tobytes())
        write('i',0)
        print(texture,count,ids.size//3)

