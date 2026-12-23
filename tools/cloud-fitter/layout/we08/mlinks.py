# mlinks.py vol: our links whose two triangles retail keeps in different charts though their normals would join
import sys,pickle,collections; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkp.csv','committed/store/we08multi08.txt'); nb=fastnb.install(b)
V=int(sys.argv[1]); T=b.build(b.state); E=rep.neighbours(T)
RS=pickle.load(open('rset_v%d.pkl'%V,'rb')); where={}
for k,c in enumerate(RS):
    for x in c: where[(x[0],x[1])]=k
lab=lambda t:(t['mat'],t['id'][0])
cnt=collections.Counter(); L=[]
for i,t in enumerate(T):
    if t['vol']!=V: continue
    for j in E[i]:
        if j<=i or T[j]['vol']!=V: continue
        d=sum(a*c for a,c in zip(t['N'],T[j]['N']))
        if d>0.9 and rep.axis(t['N'])==rep.axis(T[j]['N']) and where[lab(t)]!=where[lab(T[j])]:
            cnt[(t['mat'],T[j]['mat'])]+=1; L.append((lab(t),lab(T[j]),round(d,3)))
print(cnt); print(L[:40])
