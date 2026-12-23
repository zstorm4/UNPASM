# simlib.py: load an lmbake -ldump file, rebuild maps with per-light scale changes, run pasm's post-process (pipe.py),
# and predict pasm's bake as  pasm_actual(DXT, from .lmv) + (sim_new - sim_base)  sampled at score.py's 4 points per triangle.
import sys,math,numpy as np,collections,pickle,os
sys.path.insert(0,'/home/user/src/push/UNPASM-main/tools/cloud-fitter/tune')
from pipe import grow,blur
SIZES=[(128,128),(1024,1024),(512,1024),(256,512),(256,256),(128,256),(128,256),(128,128),(256,512),(512,512),(256,256),(256,256),(1024,1024),(256,256),(256,256),(128,256)]  # (h,w)
class LD:
    def __init__(s,path):
        cache=path+'.npz'
        if os.path.exists(cache) and os.path.getmtime(cache)>os.path.getmtime(path):
            z=np.load(cache,allow_pickle=True); s.names=list(z['names']); s.E=z['E']; s.V=z['V']; s.VE=z['VE']; s.HAS=list(z['HAS']); return
        f=open(path); s.names=f.readline().split()[2:]; idx={}
        E=[];V=[];VE=[];HAS=[np.zeros(hw,bool) for hw in SIZES]; vi=0
        for L in f:
            a=L.split()
            if a[0]=='(vertex)':
                # (vertex) fields: same layout; keep index
                for t in a[6:]:
                    n,val=t.split(':'); j=-1 if n=='sky' else int(n); r,g,b=val.split('/'); VE.append((vi,j,float(r),float(g),float(b)))
                V.append([float(x) for x in a[1:6]]); vi+=1; continue
            m=int(a[0][:3]); u=int(a[1]); v=int(a[2])
            if u<0: continue
            HAS[m][v,u]=True
            for t in a[6:]:
                n,val=t.split(':'); j=-1 if n=='sky' else int(n); r,g,b=val.split('/'); E.append((m,v,u,j,float(r),float(g),float(b)))
        s.E=np.array(E); s.V=np.array(V); s.VE=np.array(VE); s.HAS=HAS
        np.savez(cache,names=np.array(s.names),E=s.E,V=s.V,VE=s.VE,HAS=np.array(HAS,dtype=object))
    def raw(s,scale=None,maps=None):
        # scale: dict light index -> rgb multiplier (3,) or float
        w=np.ones((len(s.E),3))
        if scale:
            J=s.E[:,3].astype(int)
            for j,k in scale.items(): w[J==j]=k
        out={}
        for m in (maps if maps is not None else range(16)):
            sel=s.E[:,0]==m; e=s.E[sel]; h,ww=SIZES[m]; r=np.zeros((h,ww,3))
            np.add.at(r,(e[:,1].astype(int),e[:,2].astype(int)),e[:,4:7]*w[sel])
            out[m]=r
        return out
def post(raw,has,floor=20):
    r=np.clip(np.round(raw+2.55),0,255).astype(np.int64); r[~has]=0; r[has&(r.sum(2)==0)]=[1,0,0]
    d=grow(r); d=blur(d); return np.maximum(d,floor)
# --- triangle sampling (score.py's 4 points, bilinear) ---
BW=[(1/3,1/3,1/3),(2/3,1/6,1/6),(1/6,2/3,1/6),(1/6,1/6,2/3)]
def load_lmv(p):
    import gzip,struct
    d=gzip.open(p).read(); o=16
    mg,na,nb,nt=struct.unpack_from('<Iiii',d,0); tex=[]
    for i in range(na+nb):
        w,h=struct.unpack_from('<HH',d,o); o+=4; tex.append(np.frombuffer(d[o:o+w*h*3],np.uint8).reshape(h,w,3).astype(float)); o+=w*h*3
    tris=[]
    for i in range(nt):
        a,b=struct.unpack_from('<HH',d,o); o+=4
        f=struct.unpack_from('<24f',d,o); o+=96
        tris.append((a,b,np.array(f[:12]),np.array(f[12:18]),np.array(f[18:24])))
    return tex[:na],tex[na:],tris
def taps(img_hw,uv):
    h,w=img_hw; out=[]
    for wt in BW:
        u=sum(wt[k]*uv[2*k] for k in range(3)); v=sum(wt[k]*uv[2*k+1] for k in range(3))
        X=u*w-.5; Y=v*h-.5; x0=math.floor(X); y0=math.floor(Y); fx=X-x0; fy=Y-y0; tp=[]
        for dy in (0,1):
            for dx in (0,1):
                tp.append((min(max(y0+dy,0),h-1),min(max(x0+dx,0),w-1),(fx if dx else 1-fx)*(fy if dy else 1-fy)))
        out.append(tp)
    return out
class Scorer:
    """by-triangle score with our maps replaced: pts = per triangle 4 x (taps on our map b), retail values"""
    def __init__(s,lmv):
        A,B,T=load_lmv(lmv); s.A=A; s.B=B; s.T=T; s.pts=[]
        for i,(a,b,pos,ua,ub) in enumerate(T):
            ra=taps(A[a].shape[:2],ua); rb=taps(B[b].shape[:2],ub)
            rv=np.array([sum(wt*A[a][y,x] for y,x,wt in tp) for tp in ra])
            s.pts.append((b,rb,rv))
        s.base=s.values(B)
    def values(s,maps):
        return [np.array([sum(wt*maps[b][y,x] for y,x,wt in tp) for tp in rb]) for b,rb,rv in s.pts]
    def tri_vals(s,maps,idx):
        return {i:np.array([sum(wt*maps[s.pts[i][0]][y,x] for y,x,wt in tp) for tp in s.pts[i][1]]) for i in idx}
