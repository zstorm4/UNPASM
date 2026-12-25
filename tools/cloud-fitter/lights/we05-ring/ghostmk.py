import sys,numpy as np
d,t,out=sys.argv[1:4]; g=set()
for p,(nm,w,h) in {1:('0005',256,128),3:('0025',1024,512),4:('0035',1024,1024),5:('0045',1024,1024)}.items():
    b=np.fromfile(f'{d}/{p}.bgra',np.uint8).reshape(-1,1024,4)[:h,:w,:3].astype(int)
    raw=open(f'{t}/{nm}multi05.tga','rb').read(); up=raw[17]&32
    q=np.frombuffer(raw[18:18+w*h*4],np.uint8).reshape(h,w,4)[:,:,:3].astype(int)
    if not up: q=q[::-1]
    for y,x in zip(*np.nonzero(np.abs(b-q).max(2))): g.add('p%d %d,%d'%(p,x//4,y//4))
open(out,'w').write(''.join(s+'\n' for s in sorted(g))); print(len(g),'ghost blocks')
