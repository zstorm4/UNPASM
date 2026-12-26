import sys; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; st=dict(b.state)
F=list(st[(1,'4')]['F']); print(F[110:160])
def ev(newF,label):
    s2=dict(st); s2[(1,'4')]=dict(st[(1,'4')],F=newF)
    r,d,T=e.evaluate(s2,[1],strict=False); first,ch,per=d[1]
    print(label,r,'first off',first)
    return r[1],d,T
ev(F,'base')
i=F.index(124)
mid=[130,125,131,132,133,134,141,142,143,144,145,128,129,124,126,127]
rest=[x for x in F[i:] if x not in mid]
for m in [mid,[130,125,131,132,133,134,141,142,143,144,145,124,126,127,128,129],[141,142,143,144,145,130,125,131,132,133,134,128,129,124,126,127]]:
    ev(F[:i]+m+rest,str(m))
m=[130,125,131,132,133,134,141,142,143,144,145,124,126,127,128,129]
r,d,T=ev(F[:i]+m+rest,'x')
first,ch,per=d[1]
lab=lambda t:'%s:%d%s'%(t['mat'],t['id'][0],'b' if t['id'][1] else '')
import pickle
S,C=pickle.load(open('tools/rseq_v1.pkl','rb')); vt=[t for t in b.T if t['vol']==1]
R=[sorted(lab(vt[k]) for k in c['g']) for c in S]
for k in range(44,72): print(k,per[k],' '.join(lab(T[j]) for j in ch[k][:12]),'| R',' '.join(R[k][:12]) if k<len(R) else '')
