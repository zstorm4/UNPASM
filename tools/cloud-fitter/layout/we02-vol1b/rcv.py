# rcv.py vol rseqc.pkl out.pkl keep.pkl...: one-sided materials of vol (not kept) in the flood-checked retail order (seed first)
import sys,pickle,copy,subprocess; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
V=int(sys.argv[1])
b=Base2('committed/pkx.csv','committed/store/we02multi02.txt'); fastnb.install(b)
S,C=pickle.load(open(sys.argv[2],'rb')); vt=[t for t in b.T if t['vol']==V]
keep={}
for p in sys.argv[4:]: keep.update(pickle.load(open(p,'rb')))
seqs={}
for c in S:
    lab=[(vt[i]['mat'],vt[i]['id'][0],vt[i]['id'][1]) for i in c['g']]
    if 'seedid' in c:
        sl=(c['seedid'][0],c['seedid'][1],False)
        if sl in lab: lab.remove(sl); lab.insert(0,sl)
    for m,t,bk in lab:
        if not bk: seqs.setdefault(m,[]).append(t)
new={}
for (v,m),s0 in b.state.items():
    if v!=V or (v,m) in keep or s0['B']: continue
    seq=seqs[m]; assert sorted(seq)==sorted(s0['F']),m
    if seq!=s0['F']: s=copy.deepcopy(s0); s['F']=seq; new[(v,m)]=s
st=dict(b.state); st.update(keep); r0,d0=evaluate(b,b.build(st),(V,)); st.update(new); r,d=evaluate(b,b.build(st),(V,))
print('kept only',r0,'with order',r,'first off',d[V][0],'changed',len(new))
pickle.dump(new,open(sys.argv[3],'wb'))
