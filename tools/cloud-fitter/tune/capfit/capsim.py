# cap-aware local sim from ownpert33c.ld: raw -> ApplyGamma cap (|c|>510 -> scale) -> clamp -> round -> grow -> blur -> floor
import sys,collections,pickle,numpy as np
sys.path.insert(0,'/home/user/work/we06/tune')
from pipe import grow,blur
from PIL import Image
LD='/home/user/work/we06/tune/ownpert33c.ld'; BK='/home/user/pasm/bakes/we06multi06/r33-c/'
MAPN=['0016','0026','0036','0046']; MAPI={n+'multi06':i for i,n in enumerate(MAPN)}; SIZES=[(256,256),(256,256),(256,512),(256,256)]
f=open(LD); names=f.readline().split()[2:]; NI={n:i for i,n in enumerate(names)}
raw=[np.zeros((h,w,3)) for h,w in SIZES]; has=[np.zeros((h,w),bool) for h,w in SIZES]; per=collections.defaultdict(list)
for L in f:
    a=L.split(); m=MAPI.get(a[0]); u=int(a[1]); v=int(a[2])
    if m is None or u<0: continue
    has[m][v,u]=True
    for t in a[6:]:
        n,val=t.split(':'); x=np.array([float(q) for q in val.split('/')])
        if n!='sky':
            nm=names[int(n)]
            if nm.startswith('q'): continue
            per[nm].append((m,v,u,x))
        raw[m][v,u]+=x
def bake(scales=None,maps=(0,1,2,3),cap=True):
    out={}
    for m in maps:
        r=raw[m].copy()
        if scales:
            for nm,s in scales.items():
                for mm,v,u,x in per[nm]:
                    if mm==m: r[v,u]+=x*(np.array(s)-1)
        r=r+2.55
        if cap:
            mag=np.sqrt((r**2).sum(2)); k=np.where(mag>510,510/np.maximum(mag,1e-9),1.0); r=r*k[:,:,None]
        r=np.clip(np.round(r),0,255).astype(np.int64); r[~has[m]]=0; r[has[m]&(r.sum(2)==0)]=[1,0,0]
        d=grow(r); d=blur(d); out[m]=np.maximum(d,20).astype(float)
    return out
if __name__=='__main__':
    TG=[np.array(Image.open(BK+'tga/%smulti06.tga'%n).convert('RGB')).astype(float) for n in MAPN]
    for cap in (False,True):
        o=bake(cap=cap)
        for m in range(4): print('cap',cap,'map',m,'sim vs TGA rms %.2f exact %.1f%%'%(np.sqrt(((o[m]-TG[m])**2).mean()),100*(o[m]==TG[m]).all(2).mean()))
    pickle.dump(None,open('/dev/null','wb'))
