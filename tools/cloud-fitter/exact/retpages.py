# retpages.py <folder of `lmtools raw <mst> <folder> tga`> <world, e.g. we05multi05> <scene.bin> <out folder>
# Retail's stored pages laid out 1024 x 1024 for the solver: <out>/<page>.raw, header 'PAGE' width height, then DXT3 blocks.
import sys,struct,glob,os
d,w,scene,out=sys.argv[1:5]; os.makedirs(out,exist_ok=True)
f=open(scene,'rb'); nt,nc,nch=struct.unpack('<3i',f.read(12)); P={}
for k in range(nch):
    b=f.read(60); p,pw,ph=struct.unpack('<3i',b[:12]); P[p]=(pw,ph)
import os.path as _o
if _o.exists(scene+'.obj'):
    b=open(scene+'.obj','rb').read(); o=4
    for k in range(struct.unpack_from('<i',b,0)[0]):
        p,pw,ph,l,nc,nt=struct.unpack_from('<3if2i',b,o); o+=24+48+nc*44+nt*76; P[p]=(pw,ph)
tag=w[3:]          # we05multi05 -> pages 000..NNN + 5multi05
F=sorted(glob.glob(os.path.join(d,'**','[0-9][0-9][0-9]'+tag+'.tga'),recursive=True)); F=[x for x in F if int(os.path.basename(x)[:3]) in P]; assert len(F)==len(P),(F,P)
for p,fn in zip(sorted(P),F):
    pw=P[p][0]; b=open(fn,'rb').read()[128:]; ph=len(b)//pw; assert pw*ph==len(b) and ph in(pw,pw//2,pw*2,P[p][1]),(fn,pw,len(b))
    o=bytearray(1024*1024)
    for y in range(ph//4): o[y*4096:y*4096+pw*4]=b[y*pw*4:(y+1)*pw*4]
    open(os.path.join(out,'%d.raw'%p),'wb').write(struct.pack('<4s2i',b'PAGE',pw,ph).ljust(128,b'\0')+o); print('page',p,os.path.basename(fn),pw,'x',ph)
