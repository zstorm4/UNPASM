import sys,pickle,copy,collections; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; st=dict(b.state); V=int(sys.argv[1])
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
r,d,T=e.evaluate(st,[V],strict=False); f,ch,per=d[V]
S,C=pickle.load(open('tools/rseq_v%d.pkl'%V,'rb')); vt=[t for t in b.T if t['vol']==V]
lab=lambda t:(t['mat'],t['id'][0])
G=None
for c in C:
    l=set(lab(vt[i]) for i in c['g'])
    if lab(T[ch[f][0]]) in l: G=l
print('G',sorted(G,key=lambda x:(int(x[0]),x[1])))
ours=set(lab(T[i]) for i in ch[f]); print('extra',sorted(ours-G),'missing',sorted(G-ours))
for x in sorted(ours|G,key=lambda x:(int(x[0]),x[1])):
    pass
