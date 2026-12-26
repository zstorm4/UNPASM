# x4.py "a-b,c-d,..." statefiles: put the listed mat-14 blocks (in this order) at the current frontier seed position
import sys,pickle,copy,collections; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; st=dict(b.state)
M=sys.argv[2]
for p in sys.argv[3:]: st.update(pickle.load(open(p,'rb')))
V=1; F=list(st[(V,M)]['F'])
r,d,T=e.evaluate(st,[V],strict=False); f,ch,per=d[V]
blk=[]
for part in sys.argv[1].split(','):
    a,c=map(int,part.split('-')) if '-' in part else (int(part),int(part)); blk+=list(range(a,c+1))
seed=T[ch[f][0]]['id'][0]; p=F.index(seed)
rest=[x for x in F if x not in blk]; q=p-sum(1 for x in F[:p] if x in blk); nF=rest[:q]+blk+rest[q:]
s2=dict(st); s2[(V,M)]=dict(st[(V,M)],F=nF); r,d2,T2=e.evaluate(s2,[V],strict=False); f2,ch2,per2=d2[V]
print('was',f,'now',r,f2)
for k in range(f-1,min(f2+3,len(ch2))): print(k,per2[k],fsim.pack.wh[k] if False else '',sorted('%s:%d'%(T2[i]['mat'],T2[i]['id'][0]) for i in ch2[k])[:14])
pickle.dump({(V,M):dict(st[(V,M)],F=nF)},open('runs/x4.pkl','wb'))
