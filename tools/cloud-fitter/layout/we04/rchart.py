# retail chart sequence for a volume from rseq_v<vol>.pkl, members labelled by (mat, front id, side) in base ids
import sys,os,pickle; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from fsim2 import *
from rorder import load
vol=int(sys.argv[1])
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt')
R=load('committed/pkx.csv',vol)
S,C=pickle.load(open('tools/rseq_v%d.pkl'%vol,'rb'))
vt=[t for t in b.T if t['vol']==vol]
assert len(vt)==len(R)
out=[]
for n,c in enumerate(S):
    g=list(c['g'])
    if 'seed' in c:
        sv=[k for k in g if k==[x for x in range(len(vt))][0]-0] if False else None
    lab=[(vt[i]['mat'],vt[i]['id'][0],'b' if vt[i]['id'][1] else 'f') for i in g]
    if 'seed' in c:
        sl=(c['seedid'][0],c['seedid'][1],'f') if 'seedid' in c else (b.T[c['seed']]['mat'],b.T[c['seed']]['id'][0],'f'); lab.remove(sl); lab.insert(0,sl)
    out.append((n,lab,c['U'],c['V'],c['w'],c['h']))
pickle.dump(out,open('rchart_v%d.pkl'%vol,'wb'))
print(len(out))
