# verify.py <new lamps ld> <names,..> : predicted pasm scores when the named lamps are replaced by those in the ld
import sys,pickle,os; sys.path.insert(0,os.path.dirname(__file__)); from simlib import *
D=os.path.dirname(os.path.abspath(__file__))+'/..'
S=pickle.load(open(D+'/scorer.pkl','rb')); B=LD(D+'/base1m.ld'); N=LD(sys.argv[1]); names=sys.argv[2].split(',')
vret=np.load(D+'/vret.npy'); vpasm=np.load(D+'/vpasm.npy')
jb=[B.names.index(n) for n in names]; jn=[N.names.index(n) for n in names if n in N.names]
eb=B.E[np.isin(B.E[:,3],jb)]; en=N.E[np.isin(N.E[:,3],jn)]
maps=sorted(set(int(m) for m in np.concatenate([eb[:,0],en[:,0]])))
R0=B.raw(maps=maps); NEW={};OLD={}
for m in maps:
    r=R0[m].copy()
    for e,sg in ((eb,-1),(en,1)):
        s=e[e[:,0]==m]; np.add.at(r,(s[:,1].astype(int),s[:,2].astype(int)),sg*s[:,4:7])
    OLD[m]=post(R0[m],B.HAS[m]); NEW[m]=post(r,B.HAS[m])
allb=np.array(S.base); allr=np.array([p[2] for p in S.pts]); mb=np.array([p[0] for p in S.pts]); new=allb.copy()
for i,(b,rb,rv) in enumerate(S.pts):
    if b in NEW: new[i]=np.clip(allb[i]+np.array([sum(wt*(NEW[b][y,x]-OLD[b][y,x]) for y,x,wt in tp) for tp in rb]),0,255)
def sc(a,b): return np.sqrt(((a-b)**2).reshape(-1,3).mean(0)).mean()
out=[]
for mm in maps: out.append('map %d: %.3f -> %.3f'%(mm,sc(allb[mb==mm],allr[mb==mm]),sc(new[mb==mm],allr[mb==mm])))
out.append('overall by triangle: %.3f -> %.3f'%(sc(allb,allr),sc(new,allr)))
# all texels on our maps vs retail texels (only maps at retail's place have a direct texel match): use the at-place maps
vd=np.zeros_like(vpasm)
for e,sg in ((B.VE[np.isin(B.VE[:,1],jb)],-1),(N.VE[np.isin(N.VE[:,1],jn)],1)):
    np.add.at(vd,e[:,0].astype(int),sg*e[:,2:5])
vn=np.clip(vpasm+vd,0,255); t=np.abs(vd).max(1)>0.05
out.append('vertex samples mean|d| all: %.4f -> %.4f ; touched (%d): %.3f -> %.3f'%(np.abs(vpasm-vret).mean(),np.abs(vn-vret).mean(),t.sum(),np.abs(vpasm-vret)[t].mean(),np.abs(vn-vret)[t].mean()))
# texel-level on maps at retail's place (all but 1,8,9,10)
for m in maps:
    if m in (1,8,9,10): continue
    has=B.HAS[m]; A=S.A[m]
    d0=OLD[m]-OLD[m]  # placeholder
    o=S.B[m]; n=np.clip(o+NEW[m]-OLD[m],0,255)
    out.append('  texels map %d (at place, %d): rms %.3f -> %.3f'%(m,has.sum(),np.sqrt(((o-A)[has]**2).mean(0)).mean(),np.sqrt(((n-A)[has]**2).mean(0)).mean()))
print('\n'.join(out))
