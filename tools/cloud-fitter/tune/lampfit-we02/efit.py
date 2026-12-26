# efit.py <ld> <out prefix> <lamps,..> [ridge] [vw] : linear strength/colour refit of the named lamps against retail, with pasm's
# single shot (bounce) scaled by the shooter's radiance (linear in the lamps that light the shooter texel).
# Prediction = pasm r42-b (DXT, from .lmv) + (sim new - sim old), sim = fixed lmbake (masks from local TGAs, pasm edge links, bounce).
import sys,pickle,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampH/scripts'); from simlib import LD,SIZES
sys.path.insert(0,'/home/user/src/push/UNPASM-main/tools/cloud-fitter/tune'); from pipe import grow,blur
from scipy.optimize import lsq_linear
ld=LD(sys.argv[1]); OUT=sys.argv[2]; lamps=sys.argv[3].split(','); RIDGE=float(sys.argv[4]) if len(sys.argv)>4 else 2000.; VW=float(sys.argv[5]) if len(sys.argv)>5 else 3.
S=pickle.load(open('/home/user/work/we02/swarm/eastI/scorer_r42b.pkl','rb'))
names=open(sys.argv[1]).readline().split()[2:]
# light index by name: names list is split on spaces; ld indices count lights; rebuild a mapping from the header carefully
hdr=open(sys.argv[1]).readline()[len('# lights: '):].rstrip('\n')
# the only name with a space is "Pit Light*lm" (last light), then "bounce"
lnames=hdr.replace('Pit Light*lm','Pit_Light*lm').split(' ')
J=ld.E[:,3].astype(int); jb=len(lnames)-1; assert lnames[jb]=='bounce' and J.max()==jb
jl=[lnames.index(n) for n in lamps]
allr=np.array([p[2] for p in S.pts]); pas=np.array(S.base); mb=np.array([p[0] for p in S.pts])
# shooter texel: the texel (map,v,u) with the largest total direct
E=ld.E; dirE=E[J!=jb]
key=(dirE[:,0].astype(np.int64)*4096+dirE[:,1].astype(np.int64))*4096+dirE[:,2].astype(np.int64)
uk,inv=np.unique(key,return_inverse=True); tot=np.zeros((len(uk),3)); np.add.at(tot,inv,dirE[:,4:7])
order=np.argsort(-tot.sum(1)); ks=uk[order[0]]
print('shooter texel map %d v %d u %d radiance sum %.1f (next %.1f)'%(ks//4096//4096,ks//4096%4096,ks%4096,tot[order[0]].sum(),tot[order[1]].sum()))
sel=key==ks; Rsh=tot[order[0]]; dsh={j:np.zeros(3) for j in jl}
for e in dirE[sel]:
    if int(e[3]) in dsh: dsh[int(e[3])]+=e[4:7]
# per-map linear grow/blur operator from the HAS mask (ids grown with pasm's rule)
OPS={}
def op(m):
    if m in OPS: return OPS[m]
    h,w=SIZES[m]; has=ld.HAS[m]; ids=np.zeros((h,w,3),np.int64); ids[has,0]=np.arange(1,has.sum()+1); ids[has,1]=1
    G=grow(ids)[:,:,0]; nz=G>0
    OPS[m]=(G,nz,np.flatnonzero(has.reshape(-1))); return OPS[m]
def lin_post(m,img):
    G,nz,hidx=op(m); h,w=G.shape; flat=img.reshape(-1,3)[hidx]; g=np.zeros((h,w,3)); g[nz]=flat[G[nz]-1]
    acc=np.zeros((h,w,3)); cnt=np.zeros((h,w))
    for dx in (-1,0,1):
        for dy in (-1,0,1):
            yy=np.clip(np.arange(h)+dy,0,h-1); xx=np.clip(np.arange(w)+dx,0,w-1)
            acc+=g[yy][:,xx]*nz[yy][:,xx][:,:,None]; cnt+=nz[yy][:,xx]
    out=np.zeros_like(g); out[nz]=acc[nz]/cnt[nz][:,None]; return out
def tri_vals(maps):
    out=np.zeros_like(pas)
    for i,(b,rb,rv) in enumerate(S.pts):
        if b in maps: out[i]=np.array([sum(wt*maps[b][y,x] for y,x,wt in tp) for tp in rb])
    return out
# basis: lamp l channel c -> texel image (direct of l in c + bounce c x d_lc(shooter)/R_c)
bE=E[J==jb]
cols=[];labels=[]
touched=set()
for j in jl:
    for c in range(3):
        imgs={}
        for e,wgt in ((E[J==j],None),(bE,dsh[j][c]/Rsh[c])):
            for m in np.unique(e[:,0]).astype(int):
                s=e[e[:,0]==m]; h,w=SIZES[m]; im=imgs.setdefault(m,np.zeros((h,w,3)))
                v=np.zeros((len(s),3)); v[:,c]=s[:,4+c]*(1 if wgt is None else wgt)
                np.add.at(im,(s[:,1].astype(int),s[:,2].astype(int)),v)
        maps={m:lin_post(m,im) for m,im in imgs.items() if np.abs(im).max()>0.05}
        touched|=set(maps); cols.append((maps)); labels.append((lamps[jl.index(j)],c))
tsel=np.isin(mb,sorted(touched)); idx=np.where(tsel)[0]
A=np.stack([tri_vals(mp)[idx].reshape(-1) for mp in cols],1); r=(allr[idx]-pas[idx]).reshape(-1)
# vertex samples (direct only): vpasm42 base, retail vret
vret=np.load('/home/user/work/we02/swarm/lampH/vret.npy')
import csv
vp=np.array([[float(x) for x in row[6:9]] for row in list(csv.reader(open('/home/user/work/we02/swarm/eastI/vpasm42.csv')))[1:]])
VE=ld.VE; Av=[]
for j in jl:
    for c in range(3):
        v=np.zeros((len(vret),3)); s=VE[VE[:,1]==j]; np.add.at(v[:,c],s[:,0].astype(int),s[:,2+c]); Av.append(v.reshape(-1))
Av=np.stack(Av,1); vact=np.abs(Av).max(1)>0.05; rv=(vret-vp).reshape(-1)
AA=np.vstack([A,np.sqrt(VW)*Av[vact],np.sqrt(RIDGE)*np.eye(A.shape[1])]); rr=np.concatenate([r,np.sqrt(VW)*rv[vact],np.zeros(A.shape[1])])
res=lsq_linear(AA,rr,bounds=(-0.9,1.5))
d=res.x
pt=pas.copy(); pt[idx]=np.clip(pas[idx]+(A@d).reshape(-1,4,3),0,255)
def sc(a,b): return np.sqrt(((a-b)**2).reshape(-1,3).mean(0)).mean()
print('linear: by tri %.3f -> %.3f; map 15 %.3f -> %.3f'%(sc(pas,allr),sc(pt,allr),sc(pas[mb==15],allr[mb==15]),sc(pt[mb==15],allr[mb==15])))
vn=np.clip(vp+(Av@d).reshape(-1,3),0,255); va=vact.reshape(-1,3).any(1)
print('vertex mean|d| all %.4f -> %.4f; touched (%d) %.3f -> %.3f'%(np.abs(vp-vret).mean(),np.abs(vn-vret).mean(),va.sum(),np.abs(vp-vret)[va].mean(),np.abs(vn-vret)[va].mean()))
sol={l:np.ones(3) for l in lamps}
for k,(l,c) in enumerate(labels): sol[l][c]=1+d[k]
for l in lamps: print('  %-9s scale %.3f/%.3f/%.3f'%(l,*sol[l]))
# shooter check: new radiance of the shooter vs the second hottest texel
newtot=tot.copy()
for j in jl:
    s=dirE[:,3]==j; add=np.zeros((len(uk),3)); np.add.at(add,inv[s],dirE[s,4:7]*(sol[lamps[jl.index(j)]]-1)); newtot+=add
o2=np.argsort(-newtot.sum(1)); print('shooter after: hottest is %s (%.1f), next %.1f'%('the same texel' if uk[o2[0]]==ks else 'ANOTHER texel',newtot[o2[0]].sum(),newtot[o2[1]].sum()))
pickle.dump(sol,open(OUT+'.sol','wb'))
