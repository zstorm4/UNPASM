# est.py <variant dir> : expected score if each triangle's error became the at-place/off-place mean of its size bin
import sys,csv,pickle,subprocess,numpy as np,os
sys.path.insert(0,'.')
from load import load
d=sys.argv[1]
subprocess.run('cd %s && UNPASM_LOCAL=- /home/user/build/lmtools-pk/bin/Release/net8.0/lmtools lmpack out/Worlds/we06multi06/we06multi06.wld -check /home/user/work/retailxbox.mst we06multi06 -out pkx.csv > /dev/null'%d,shell=True)
R=list(csv.DictReader(open(d+'/pkx.csv')))
def key(P): return tuple(sorted(tuple(round(P[3*k+q],1) for q in range(3)) for k in range(3)))
newat={}
for r in R:
    P=[float(r[c+str(k)]) for k in range(3) for c in 'xyz']
    at=all(abs(float(r['m'+q])-float(r[q]))<0.5 for q in ('u0','v0','u1','v1','u2','v2'))
    nrm=(round(float(r['nx']),2),round(float(r['ny']),2),round(float(r['nz']),2))
    newat[(key(P),nrm)]=at
A,Bt,T=load('/home/user/pasm/bakes/we06multi06/r27-b/we06multi06.lmv')
rows=pickle.load(open('rows.pkl','rb')); N=len(rows)*4
E=np.array([r['e'] for r in rows]); off=np.array([r['off']>0.01 for r in rows]); area=np.array([r['area'] for r in rows]); m=np.array([r['m'] for r in rows])
bins=[0,0.25,0.5,1,2,4,8,16,1e9]
def binmean(k,a,offflag):
    i=np.searchsorted(bins,a,side='right')-1; s=(m==k)&(area>=bins[i])&(area<bins[i+1])&(off==offflag)
    return E[s].mean(0) if s.sum()>3 else E[(m==k)&(off==offflag)].mean(0)
E2=E.copy(); nf=0; nl=0; miss=0
for ti,(a,b,pos,ua,ub) in enumerate(T):
    k=(key(pos[3:]),tuple(round(x,2)+0.0 for x in pos[:3]))
    if k not in newat:
        k2=[kk for kk in newat if kk[0]==k[0]]
        if len(k2)==1: k=k2[0]
        else: miss+=1; continue
    na=newat[k]
    if na and off[ti]: E2[ti]=binmean(m[ti],area[ti],False); nf+=1
    elif not na and not off[ti]: E2[ti]=np.maximum(E[ti],binmean(m[ti],area[ti],True)); nl+=1
print(d,'CONSERVATIVE (a lost triangle never improves) tris fixed',nf,'lost',nl,'unmatched',miss,'expected score %.3f (now %.3f)'%(np.sqrt(E2.sum(0)/N).mean(),np.sqrt(E.sum(0)/N).mean()))
