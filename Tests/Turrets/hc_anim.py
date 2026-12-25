# decodes HL2 .mdl/.ani bone animation (port of bone_setup.cpp CalcBoneQuaternion/CalcBonePosition)
import struct, math
from srctools.vpk import VPK
HL2=r"C:\Program Files (x86)\Steam\steamapps\common\Half-Life 2"
_vpk=None
def vpk():
    global _vpk
    if _vpk is None: _vpk=VPK(HL2+r"\hl2\hl2_misc_dir.vpk")
    return _vpk
def cstr(b,o): return b[o:b.index(b'\0',o)].decode('latin1')

def f16(h): return struct.unpack('<e',struct.pack('<H',h))[0]

def angle_quat(x,y,z):
    sr,cr=math.sin(x*.5),math.cos(x*.5); sp,cp=math.sin(y*.5),math.cos(y*.5); sy,cy=math.sin(z*.5),math.cos(z*.5)
    return (sr*cp*cy-cr*sp*sy, cr*sp*cy+sr*cp*sy, cr*cp*sy-sr*sp*cy, cr*cp*cy+sr*sp*sy)

def anim_value(d,o,frame,scale):
    k=frame
    while True:
        valid,total=d[o],d[o+1]
        if total<=k:
            k-=total; o+=(valid+1)*2
            if total==0: return 0.0
        else: break
    if valid>k: v=struct.unpack_from('<h',d,o+2*(k+1))[0]
    else: v=struct.unpack_from('<h',d,o+2*valid)[0]
    return v*scale

class Model:
    def __init__(self,path):
        self.d=d=vpk()[path].read()
        self.ver=struct.unpack_from('<i',d,4)[0]
        nb,ob=struct.unpack_from('<2i',d,156)
        self.bones=[]
        for i in range(nb):
            o=ob+i*216
            self.bones.append(dict(name=cstr(d,o+struct.unpack_from('<i',d,o)[0]),parent=struct.unpack_from('<i',d,o+4)[0],
                pos=struct.unpack_from('<3f',d,o+32),quat=struct.unpack_from('<4f',d,o+44),rot=struct.unpack_from('<3f',d,o+60),
                posscale=struct.unpack_from('<3f',d,o+72),rotscale=struct.unpack_from('<3f',d,o+84)))
        self.nanim,self.oanim,self.nseq,self.oseq=struct.unpack_from('<4i',d,180)
        aname,nblk,oblk=struct.unpack_from('<3i',d,348)
        self.blocks=[struct.unpack_from('<2i',d,oblk+i*8) for i in range(nblk)]
        self.ani=None
        if nblk>1:
            self.aniname=cstr(d,aname)
            self.ani=vpk()[self.aniname].read()
    def animdesc(self,i):
        o=self.oanim+i*100; d=self.d
        return dict(o=o,name=cstr(d,o+struct.unpack_from('<i',d,o+4)[0]),fps=struct.unpack_from('<f',d,o+8)[0],flags=struct.unpack_from('<i',d,o+12)[0],
            numframes=struct.unpack_from('<i',d,o+16)[0],animblock=struct.unpack_from('<i',d,o+52)[0],animindex=struct.unpack_from('<i',d,o+56)[0],
            sectionindex=struct.unpack_from('<i',d,o+80)[0],sectionframes=struct.unpack_from('<i',d,o+84)[0])
    def seq_anim(self,label):
        from srctools.mdl import Model as M
        for i in range(self.nseq):
            o=self.oseq+i*212
            if cstr(self.d,o+struct.unpack_from('<i',self.d,o+4)[0]).lower()==label.lower():
                ai=struct.unpack_from('<i',self.d,o+60)[0]
                return struct.unpack_from('<h',self.d,o+ai)[0]
        raise KeyError(label)
    def panim(self,a,frame):
        block,index=a['animblock'],a['animindex']
        if a['sectionframes']:
            sf=a['sectionframes']
            if a['numframes']>sf and frame==a['numframes']-1: frame=0; section=a['numframes']//sf+1
            else: section=frame//sf; frame-=section*sf
            so=a['o']+a['sectionindex']+section*8
            block,index=struct.unpack_from('<2i',self.d,so)
        if block==-1: return None,None,frame
        if block==0: return self.d,a['o']+index,frame
        return self.ani,self.blocks[block][0]+index,frame
    def frame_pose(self,ai,frame):
        a=self.animdesc(ai)
        d,o,f=self.panim(a,frame)
        pose=[(b['pos'],b['quat']) for b in self.bones]
        if d is None: return pose
        while True:
            bone,flags,nxt=d[o],d[o+1],struct.unpack_from('<h',d,o+2)[0]
            b=self.bones[bone]; p=o+4
            q=None
            if flags&0x20:
                v=struct.unpack_from('<Q',d,p)[0]; p+=8
                x=((v&0x1FFFFF)-1048576)/1048576.5; y=(((v>>21)&0x1FFFFF)-1048576)/1048576.5; z=(((v>>42)&0x1FFFFF)-1048576)/1048576.5
                w=math.sqrt(max(0,1-x*x-y*y-z*z)); q=(x,y,z,-w if v>>63 else w)
            elif flags&0x02:
                xs,ys,zw=struct.unpack_from('<3H',d,p); p+=6
                x=(xs-32768)/32768; y=(ys-32768)/32768; z=((zw&0x7FFF)-16384)/16384
                w=math.sqrt(max(0,1-x*x-y*y-z*z)); q=(x,y,z,-w if zw>>15 else w)
            pos=None
            if flags&0x01:
                pos=tuple(f16(h) for h in struct.unpack_from('<3H',d,p)); p+=6
            rotptr=None
            if flags&0x08: rotptr=p; p+=6
            if flags&0x04:
                pp=p
                offs=struct.unpack_from('<3h',d,pp)
                base=[0,0,0] if flags&0x10 else list(b['pos'])
                pos=tuple(base[k]+(anim_value(d,pp+offs[k],f,b['posscale'][k]) if offs[k] else 0) for k in range(3))
            if rotptr is not None:
                offs=struct.unpack_from('<3h',d,rotptr)
                base=[0,0,0] if flags&0x10 else list(b['rot'])
                e=[base[k]+(anim_value(d,rotptr+offs[k],f,b['rotscale'][k]) if offs[k] else 0) for k in range(3)]
                q=angle_quat(*e)
            bp,bq=pose[bone]
            pose[bone]=(pos if pos is not None else bp, q if q is not None else bq)
            if nxt==0: break
            o+=nxt
        return pose

if __name__=='__main__':
    import sys
    m=Model(sys.argv[1]); print('ver',m.ver,'blocks',len(m.blocks),getattr(m,'aniname',None))
    for i in range(m.nanim):
        a=m.animdesc(i); print(i,a['name'],a['numframes'],a['animblock'],a['sectionframes'])
    ai=m.seq_anim(sys.argv[2]); p=m.frame_pose(ai,0)
    for b,(pos,q) in zip(m.bones,p): print(b['name'],[round(x,2) for x in pos],[round(x,3) for x in q])
