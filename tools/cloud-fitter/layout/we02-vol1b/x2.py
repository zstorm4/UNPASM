import sys,pickle,copy; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; st=dict(b.state)
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
V=1; M='14'; s0=st[(V,M)]; F=list(s0['F'])
r,d,T=e.evaluate(st,[V],strict=False); f,ch,per=d[V]
L_=lambda i:'%s:%d'%(T[i]['mat'],T[i]['id'][0])
sd=T[ch[f][0]]['id'][0]; p=F.index(sd); print('f',f,'seed',sd,'F around',F[p-3:p+25])
for t in map(int,sys.argv[1].split(',')):
    nF=[x for x in F if x!=t]; q=nF.index(sd); nF=nF[:q]+[t]+nF[q:]
    s=dict(s0,F=nF); st2=dict(st); st2[(V,M)]=s; r,d2,T2=e.evaluate(st2,[V],strict=False); f2,ch2,per2=d2[V]
    print(t,r,f2,[(k,per2[k],' '.join('%s:%d'%(T2[i]['mat'],T2[i]['id'][0]) for i in ch2[k])) for k in range(f,f+2)])
