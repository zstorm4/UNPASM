# fit.py <pert.ld> <lamps,..> <out prefix> [lam_reg] [vert_w] [maxstep] [params]
# Linearised least-squares on lamp params (channel scales kr,kg,kb; moves x,y,z; radius) against retail,
# objective: by-triangle squared error (pasm DXT + predicted change) + vert_w * vertex-sample squared error.
import sys,pickle,os; sys.path.insert(0,os.path.dirname(__file__)); from simlib import *
pld,lamps,outp=sys.argv[1],sys.argv[2].split(','),sys.argv[3]
REG=float(sys.argv[4]) if len(sys.argv)>4 else 50.0; VW=float(sys.argv[5]) if len(sys.argv)>5 else 1.0
MAXS=float(sys.argv[6]) if len(sys.argv)>6 else 1.5; PARAMS=sys.argv[7] if len(sys.argv)>7 else 'kkkxyzr'
D=os.path.dirname(os.path.abspath(__file__))+'/..'
S=pickle.load(open(D+'/scorer.pkl','rb')); P=LD(pld); B=LD(D+'/base1m.ld')
vret=np.load(D+'/vret.npy'); vpasm=np.load(D+'/vpasm.npy')
CUR=os.environ.get('CUR')  # ld of the current values of the fitted lamps (after an earlier step): state = pasm + predicted change
if CUR:
    C=LD(CUR); jb=[B.names.index(n) for n in lamps]; jc=[C.names.index(n) for n in lamps]
    eb=B.E[np.isin(B.E[:,3],jb)]; ec=C.E[np.isin(C.E[:,3],jc)]
    cmaps=sorted(set(int(m) for m in np.concatenate([eb[:,0],ec[:,0]])))
    RB=B.raw(maps=cmaps); NEWC={};OLDC={}
    for m in cmaps:
        r=RB[m].copy()
        for e,sg in ((eb,-1),(ec,1)):
            q=e[e[:,0]==m]; np.add.at(r,(q[:,1].astype(int),q[:,2].astype(int)),sg*q[:,4:7])
        OLDC[m]=post(RB[m],B.HAS[m]); NEWC[m]=post(r,B.HAS[m])
    for i,(b,rb,rv) in enumerate(S.pts):
        if b in NEWC: S.base[i]=np.clip(S.base[i]+np.array([sum(wt*(NEWC[b][y,x]-OLDC[b][y,x]) for y,x,wt in tp) for tp in rb]),0,255)
    vd=np.zeros_like(vpasm)
    for e,sg in ((B.VE[np.isin(B.VE[:,1],jb)],-1),(C.VE[np.isin(C.VE[:,1],jc)],1)): np.add.at(vd,e[:,0].astype(int),sg*e[:,2:5])
    vpasm=np.clip(vpasm+vd,0,255)
def ent(L,name):
    j=L.names.index(name); return L.E[L.E[:,3]==j], L.VE[L.VE[:,1]==j] if len(L.VE) else None
# columns: list of (label, texel entries (m,v,u,r,g,b) delta, vertex entries (vi,r,g,b) delta, scale)
cols=[]
for nm in lamps:
    e0,v0=ent(P,nm)
    for c in range(3):
        if PARAMS.count('k')==3:
            ee=e0[:,[0,1,2,4,5,6]].copy(); ee[:,3:]=0; ee[:,3+c]=e0[:,4+c]
            vv=v0[:,[0,2,3,4]].copy(); vv[:,1:]=0; vv[:,1+c]=v0[:,2+c]
            cols.append((nm,'k%d'%c,ee,vv))
    if PARAMS.count('k')==1:
        cols.append((nm,'k',e0[:,[0,1,2,4,5,6]],v0[:,[0,2,3,4]]))
    for p in 'xyzr':
        if p not in PARAMS: continue
        e1,v1=ent(P,'q%s_%s'%(nm,p))
        # difference e1 - e0 (sparse union)
        d={}
        for r in e0: d[(r[0],r[1],r[2])]=-r[4:7]
        for r in e1: k=(r[0],r[1],r[2]); d[k]=d.get(k,0)+r[4:7]
        ee=np.array([[k[0],k[1],k[2],*v] for k,v in d.items()]) if d else np.zeros((0,6))
        dv={}
        for r in v0: dv[r[0]]=-r[2:5]
        for r in v1: dv[r[0]]=dv.get(r[0],0)+r[2:5]
        vv=np.array([[k,*v] for k,v in dv.items()]) if dv else np.zeros((0,4))
        cols.append((nm,p,ee,vv))
maps=sorted(set(int(m) for c in cols for m in c[2][:,0]))
# grow source + blur masks from base raw
R0=B.raw(maps=maps); GS={};NZ={}
for m in maps:
    h,w=SIZES[m]; has=B.HAS[m]
    r=np.clip(np.round(R0[m]+2.55),0,255).astype(np.int64); r[~has]=0; r[has&(r.sum(2)==0)]=[1,0,0]
    src=np.where(has,np.arange(h*w).reshape(h,w),-1); cur=r.copy(); cs=src.copy()
    for it in range(9):
        old=cur.copy(); olds=cs.copy(); empty=(old.sum(2)==0); filled=~empty; got=np.zeros((h,w),bool)
        for dx,dy in ((-1,0),(1,0),(0,-1),(0,1)):
            nb=np.zeros_like(old); nbs=-np.ones((h,w),int); nbf=np.zeros((h,w),bool)
            ys=slice(max(0,dy),h+min(0,dy)); yd=slice(max(0,-dy),h+min(0,-dy)); xs=slice(max(0,dx),w+min(0,dx)); xd=slice(max(0,-dx),w+min(0,-dx))
            nb[yd,xd]=old[ys,xs]; nbs[yd,xd]=olds[ys,xs]; nbf[yd,xd]=filled[ys,xs]
            take=empty&~got&nbf; cur[take]=nb[take]; cs[take]=nbs[take]; got|=take
    GS[m]=cs; NZ[m]=cur.sum(2)>0
def Lmap(m,ee):
    h,w=SIZES[m]; d=np.zeros((h,w,3)); sel=ee[:,0]==m
    np.add.at(d,(ee[sel,1].astype(int),ee[sel,2].astype(int)),ee[sel,3:6])
    cs=GS[m]; flat=d.reshape(-1,3); gd=np.where((cs>=0)[:,:,None],flat[np.maximum(cs,0)],0); nz=NZ[m]
    acc=np.zeros((h,w,3)); cnt=np.zeros((h,w))
    for dx in (-1,0,1):
        for dy in (-1,0,1):
            yy=np.clip(np.arange(h)+dy,0,h-1); xx=np.clip(np.arange(w)+dx,0,w-1)
            acc+=gd[yy][:,xx]*nz[yy][:,xx][:,:,None]; cnt+=nz[yy][:,xx]
    return np.where(nz[:,:,None],acc/np.maximum(cnt,1)[:,:,None],0)
# triangles on touched maps
tri_idx=[i for i,(b,rb,rv) in enumerate(S.pts) if b in maps]
J=[]  # per column: (tri values array over tri_idx (n,4,3)), vertex delta (3336,3)
for nm,p,ee,vv in cols:
    M={m:Lmap(m,ee) for m in set(int(x) for x in ee[:,0])}
    tv=np.zeros((len(tri_idx),4,3))
    for k,i in enumerate(tri_idx):
        b,rb,rv=S.pts[i]
        if b in M: tv[k]=np.array([sum(wt*M[b][y,x] for y,x,wt in tp) for tp in rb])
    vd=np.zeros((len(vret),3))
    if len(vv): np.add.at(vd,vv[:,0].astype(int),vv[:,1:4])
    J.append((tv,vd))
base_t=np.array([S.base[i] for i in tri_idx]); ret_t=np.array([S.pts[i][2] for i in tri_idx])
act=np.array([any(np.abs(j[0][k]).max()>0.05 for j in J) for k in range(len(tri_idx))])
print('maps',maps,'triangles touched',act.sum(),'columns',len(cols))
A_t=np.stack([j[0][act].reshape(-1) for j in J],1); r_t=(ret_t[act]-base_t[act]).reshape(-1)
vact=np.array([any(np.abs(j[1][q]).max()>0.05 for j in J) for q in range(len(vret))])
A_v=np.stack([j[1][vact].reshape(-1) for j in J],1); r_v=(vret[vact]-vpasm[vact]).reshape(-1)
print('vertex samples touched',vact.sum())
A=np.concatenate([A_t,np.sqrt(VW)*A_v,np.sqrt(REG)*np.eye(len(cols))]); r=np.concatenate([r_t,np.sqrt(VW)*r_v,np.zeros(len(cols))])
from scipy.optimize import lsq_linear
lo=np.array([-0.9 if p.startswith('k') else (-2 if p=='r' else -MAXS) for _,p,_,_ in cols]); hi=np.array([1.5 if p.startswith('k') else (2 if p=='r' else MAXS) for _,p,_,_ in cols])
x=lsq_linear(A,r,bounds=(lo,hi)).x
pt=base_t[act]+(A_t@x).reshape(-1,4,3); pv=vpasm[vact]+(A_v@x).reshape(-1,3)
def sc(a,b): return np.sqrt(((a-b)**2).reshape(-1,3).mean(0)).mean()
print('touched tris: before %.3f after %.3f (linear)'%(sc(base_t[act],ret_t[act]),sc(np.clip(pt,0,255),ret_t[act])))
allb=np.array(S.base); allr=np.array([p[2] for p in S.pts]); new=allb.copy(); ti=np.array(tri_idx)[act]; new[ti]=np.clip(pt,0,255)
mb=np.array([p[0] for p in S.pts])
for mm in (12,15): print('map %d: %.3f -> %.3f'%(mm,sc(allb[mb==mm],allr[mb==mm]),sc(new[mb==mm],allr[mb==mm])))
print('overall: %.3f -> %.3f'%(sc(allb,allr),sc(new,allr)))
print('touched vertex mean|d|: before %.3f after %.3f'%(np.abs(vpasm[vact]-vret[vact]).mean(),np.abs(np.clip(pv,0,255)-vret[vact]).mean()))
sol={}
for (nm,p,_,_),v in zip(cols,x): sol.setdefault(nm,{})[p]=v; 
for nm in lamps: print(nm,{k:round(v,3) for k,v in sol[nm].items()})
pickle.dump((lamps,sol,PARAMS),open(outp+'.sol','wb'))
