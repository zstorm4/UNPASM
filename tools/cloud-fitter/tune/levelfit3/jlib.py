# jlib.py: shared pieces for lampJ - ld names, predicted pasm (r52-c .lmv + exact post(sim cand) - post(sim base)), the four measures' proxies
import sys,pickle,numpy as np,csv
sys.path.insert(0,'/home/user/work/we02/swarm/lampH/scripts'); from simlib import LD,SIZES
sys.path.insert(0,'/home/user/src/push/UNPASM-main/tools/cloud-fitter/tune'); from pipe import grow,blur
J='/home/user/work/we02/swarm/lampN/'
PADS=np.array([(-31.5,-7.6,78.2),(-226.8,-2.4,-17.3)])
def names(path):
    hdr=open(path).readline()[len('# lights: '):].rstrip('\n')
    return hdr.replace('Pit Light*lm','Pit_Light*lm').split(' ')
def post(raw,has,floor=16):
    r=np.clip(np.round(raw+2.55),0,255).astype(np.int64); r[~has]=0; r[has&(r.sum(2)==0)]=[1,0,0]
    return np.maximum(blur(grow(r)),floor).astype(float)
def sat(v):
    c=(v+2.55)/255.; m=np.sqrt((c**2).sum(1)); f=np.where(m>2,2/np.maximum(m,1e-9),1.); c=np.clip(c*f[:,None],0,1); return c*255
class Ctx:
    def __init__(s):
        s.S=pickle.load(open(J+'scorer_r52c.pkl','rb'))
        s.allr=np.array([p[2] for p in s.S.pts]); s.pas=np.array(s.S.base); s.mb=np.array([p[0] for p in s.S.pts])
        z=np.load(J+'texpts.npz'); s.tMB=z['MB']; s.tIDX=z['IDX']; s.tW=z['W']; s.tRET=z['RET'].astype(float)
        s.tours=s.texvals(s.S.B)
        z=np.load(J+'vrmap.npz'); s.vm=z['m']; s.va=z['a'].astype(float); s.vb=z['b'].astype(float)
        s.vret=np.load('/home/user/work/we02/swarm/lampH/vret.npy')
        s.vp=np.array([[float(x) for x in r[6:9]] for r in list(csv.reader(open(J+'vpasm52.csv')))[1:]])
    def texvals(s,maps,sel=None):
        out=np.zeros((len(s.tMB),3))
        for m in range(16):
            k=s.tMB==m
            if sel is not None: k&=sel
            if k.any(): out[k]=(maps[m].reshape(-1,3)[s.tIDX[k]]*s.tW[k][:,:,None]).sum(1)
        return out
def sc(a,b): return np.sqrt(((a-b)**2).reshape(-1,3).mean(0)).mean()
def vsum(L,n):
    jb=int(L.E[:,3].max()); v=np.zeros((n,3)); s=L.VE[L.VE[:,1]!=jb]; np.add.at(v,s[:,0].astype(int),s[:,2:5]); return v
def measures(C,B,N,verbose=True,tris=()):
    """predicted measures for sim N against sim B (LD objects) on top of pasm r52-c"""
    RB=B.raw(); RN=N.raw()
    maps=[m for m in range(16) if np.abs(RB[m]-RN[m]).max()>0.01]
    D={m:post(RN[m],B.HAS[m])-post(RB[m],B.HAS[m]) for m in maps}
    new=C.pas.copy()
    for i,(b,rb,rv) in enumerate(C.S.pts):
        if b in D: new[i]=np.clip(C.pas[i]+np.array([sum(wt*D[b][y,x] for y,x,wt in tp) for tp in rb]),0,255)
    R={'tri0':sc(C.pas,C.allr),'tri':sc(new,C.allr)}
    R['maps']={m:(sc(C.pas[C.mb==m],C.allr[C.mb==m]),sc(new[C.mb==m],C.allr[C.mb==m])) for m in maps}
    NB={m:np.clip(C.S.B[m]+D.get(m,0),0,255) for m in range(16)}
    tn=C.texvals(NB); R['tnew']=tn; R['tex0']=sc(C.tours,C.tRET); R['tex']=sc(tn,C.tRET)
    vd=sat(vsum(N,len(C.vret)))-sat(vsum(B,len(C.vret)))
    ok=C.vm>=0; nb=C.vb.copy(); nb[ok]=np.clip(np.round(C.vb[ok]+vd[C.vm[ok]]),0,255)
    R['vnew']=nb; R['vr0']=np.abs(C.va-C.vb).mean(); R['vr']=np.abs(C.va-nb).mean()
    t=np.abs(vd).max(1)>0.5; tr=ok.copy(); tr[ok]=t[C.vm[ok]]
    R['vr_touched']=(int(tr.sum()),np.abs(C.va-C.vb)[tr].mean() if tr.any() else 0,np.abs(C.va-nb)[tr].mean() if tr.any() else 0)
    vn=np.clip(C.vp+vd,0,255); R['vs0']=np.abs(C.vp-C.vret).mean(); R['vs']=np.abs(vn-C.vret).mean()
    if verbose:
        print('  by triangle %.4f -> %.4f'%(R['tri0'],R['tri']))
        for m in maps: print('    map %2d %.3f -> %.3f'%(m,*R['maps'][m]))
        print('  all texels (lmmap proxy) %.4f -> %.4f'%(R['tex0'],R['tex']))
        print('  vertex-lit (vrcolors proxy) %.4f -> %.4f; touched rows %d: %.3f -> %.3f'%(R['vr0'],R['vr'],*R['vr_touched']))
        print('  vertex samples vs retail %.4f -> %.4f'%(R['vs0'],R['vs']))
        for i in tris: print('   tri',i,'retail',C.allr[i].mean(0).round(),'pasm',C.pas[i].mean(0).round(),'pred',new[i].mean(0).round())
    # placed objects (the two gom_jpad00): the change on lightmapped triangles and vertex samples within 6 units of each pad
    BWm=np.array([(1/3,1/3,1/3),(2/3,1/6,1/6),(1/6,2/3,1/6),(1/6,1/6,2/3)])
    ptp=np.array([BWm@np.array(t[2][3:12]).reshape(3,3) for t in C.S.T])  # (tri,4,3) score points
    vpos=np.load('/home/user/work/we02/swarm/lampH/vpos.npy'); R['pads']=[]
    for p in PADS:
        k=np.linalg.norm(ptp-p,axis=2)<12; kv=np.linalg.norm(vpos-p,axis=1)<12; dd=np.abs(new-C.pas)
        R['pads'].append((int(k.sum()),float(dd[k].max()) if k.any() else 0.,int(kv.sum()),float(np.abs(vd[kv]).max()) if kv.any() else 0.))
    if verbose: print('  near the placed objects (score points within 12 units): '+'; '.join('pad %d: %d score points max change %.2f, %d vertex samples max %.2f'%(i,*t) for i,t in enumerate(R['pads'])))
    R['new']=new; return R
def shooter(L,n=3):
    J_=L.E[:,3].astype(int); jb=J_.max(); d=L.E[J_!=jb]
    key=(d[:,0].astype(np.int64)*4096+d[:,1].astype(np.int64))*4096+d[:,2].astype(np.int64)
    uk,inv=np.unique(key,return_inverse=True); tot=np.zeros((len(uk),3)); np.add.at(tot,inv,d[:,4:7]); o=np.argsort(-tot.sum(1))
    return [(int(uk[k]//4096//4096),int(uk[k]//4096%4096),int(uk[k]%4096),tot[k]) for k in o[:n]]
