# smap.py <seams.txt> <tris.txt> <data dir>: seam pairs as source triangle numbers and kind lines -> ord/pairs.json
import sys,re,json,struct,numpy as np; sys.path.insert(0,'ord'); import geocmp
T=geocmp.rd(sys.argv[3]+'/we14multi14.wld')[1]; S=np.array([[struct.unpack_from('<3f',v,0) for v in t[3]] for t in T]); C=np.array([[float(x) for x in l.split()[2:11]] for l in open(sys.argv[2])]).reshape(-1,3,3)
Nn=np.cross(S[:,1]-S[:,0],S[:,2]-S[:,0]); ln=np.linalg.norm(Nn,axis=1); ok=ln>1e-9; Nn[ok]/=ln[ok][:,None]; lo=S.min(1)-.05; hi=S.max(1)+.05
def src(i):
    p=C[i]; c=p.mean(0); m=np.cross(p[1]-p[0],p[2]-p[0]); m/=max(np.linalg.norm(m),1e-9); k=np.where(ok&(lo<=c).all(1)&(hi>=c).all(1)&(np.abs(((c-S[:,0])*Nn).sum(1))<.06)&((Nn@m)>.98))[0]; r=[]
    for j in k:
        a,b,d=S[j]; n=Nn[j]; s=[np.dot(np.cross(y-x,c-x),n) for x,y in ((a,b),(b,d),(d,a))]
        if min(s)>-1e-2*ln[j]: r.append(int(j))
    return r
L=[l.split()[3:] for l in open(sys.argv[3]+'/we14multi14.txt',encoding='latin1') if l.startswith('#! walk tris ')]
def n(t): m=re.match(r'(\d+\.\d+)\.(\d+)([a-z])\+(\d+)$',t); return int(m[4]) if m else 1
K=[]; [K.extend([i]*sum(map(n,l))) for i,l in enumerate(L)]; print('items',len(K),'source',len(T),'kinds',len(L)); out=[]
for l in open(sys.argv[1]):
    m=re.match(r'(?:seam|keep) (\d+) (\d+): (\d+) -> (\d+), (\d+)',l); a,b,u,v,t=map(int,m.groups()); x,y=src(a),src(b); g=(u-v,x,y,[K[i] for i in x+y],a,b); out.append(g); print(g,T[x[0]][0] if x else '')
json.dump(sorted(out,key=lambda g:-g[0]),open('ord/pairs.json','w'))
