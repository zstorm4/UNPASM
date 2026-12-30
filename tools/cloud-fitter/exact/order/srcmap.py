# srcmap.py <scene> <source .wld> <out>: per cut triangle: source material, place in it, whole(1)/piece(0), texture
import sys,os,struct,numpy as np,collections; D=os.path.dirname(os.path.abspath(__file__)); sys.path[:0]=[D,D+'/../../../lab/lc']; import scn,geocmp
h,nc,T=scn.load(sys.argv[1]); P=T['p'][:nc].reshape(-1,3,3).astype(float); N=T['n'][:nc].reshape(-1,3,3)[:,0].astype(float); O,G=geocmp.rd(sys.argv[2])
# materials in file order: a new material begins where the (texture, flags, bytes) object changes identity
mats=[];mi=[];ti=[];last=None
for t in G:
    k=(t[4],id(t[5])) if False else (t[4],t[0],t[1],t[2],t[5])
    if k!=last: mats.append(k); last=k; c=0
    mi.append(len(mats)-1); ti.append(c); c+=1
S=np.array([[struct.unpack_from('<3f',v,0) for v in t[3]] for t in G],float); NM=np.cross(S[:,1]-S[:,0],S[:,2]-S[:,0]); L=np.linalg.norm(NM,axis=1); NM/=np.maximum(L,1e-12)[:,None]; D=(NM*S[:,0]).sum(1)
K=collections.defaultdict(list)
for i in range(len(G)): K[tuple(sorted(map(tuple,np.round(S[i],2))))].append(i)
out=[];pc=miss=nb=0; used=collections.Counter(); FN=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); FN/=np.maximum(np.linalg.norm(FN,axis=1),1e-12)[:,None]; prev=-1
for i in range(nc):
    A=K.get(tuple(sorted(map(tuple,np.round(P[i],2)))),[]); c=[j for j in A if NM[j]@FN[i]>.5]; w=1; bk=0
    if not c: c=[j for j in A if NM[j]@FN[i]<-.5]; bk=bool(c)
    if not c:
        w=0; cen=P[i].mean(0); q=np.flatnonzero((np.abs(P[i]@NM.T-D).max(0)<.05)&(np.abs(NM@FN[i])>.9))
        for j in q:
            a=S[j]; s=[np.cross(a[(k+1)%3]-a[k],cen-a[k])@NM[j]/np.linalg.norm(a[(k+1)%3]-a[k]) for k in range(3)]
            if min(s)>-.02: c.append(j)
        f=[j for j in c if NM[j]@FN[i]>0]; bk=not f and bool(c); c=f or c
    if not c: miss+=1; out.append((-1,-1,0,'?')); continue
    c.sort(key=lambda j:used[j,bk] if w else 0); j=c[0]; used[j,bk]+=1; nb+=bk; out.append((mi[j],ti[j],w+2*bk,mats[mi[j]][1])); pc+=not w
open(sys.argv[3],'w').write(''.join('%d %d %d %s\n'%o for o in out)); print(len(mats),'materials',nc,'cut',pc,'pieces',miss,'not found',nb,'backs','dup whole',sum(1 for j,n in used.items() if n>1))
v=T['vol'][:nc]; bad=0
for i in range(1,nc):
    if v[i]==v[i-1] and out[i][0]==out[i-1][0]>=0 and out[i][2]>>1==out[i-1][2]>>1 and out[i][1]<out[i-1][1]: bad+=1
print('places where a volume\'s material goes back:',bad); runs=sum(1 for i in range(1,nc) if v[i]!=v[i-1] or out[i][0]!=out[i-1][0]); print('runs',runs)
