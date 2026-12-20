# retail chart sequence for a volume, members labelled by (mat, front id, side) in base ids
import sys,pickle,collections; sys.path.insert(0,'tools')
from fsim2 import *
from rseq import retail_seq
from rorder import load
vol=int(sys.argv[1]); W,H=PAGE[vol]; mats=sys.argv[2].split(',')
b=Base2('committed/pkp.csv','committed/store/we06multi06.txt')
R=load('committed/pkp.csv',vol)
ok,S,C=retail_seq(R,W,H)
# map row -> base T id: base.T sorted by i; R sorted by i within vol
vt=[t for t in b.T if t['vol']==vol]
assert len(vt)==len(R)
out=[]
for n,c in enumerate(S):
    lab=[(vt[i]['mat'],vt[i]['id'][0],'b' if vt[i]['id'][1] else 'f') for i in c['g']]
    out.append((n,lab,c['U'],c['V'],c['w'],c['h']))
pickle.dump(out,open('rchart_v%d.pkl'%vol,'wb'))
for n,lab,U,V,w,h in out:
    if any(l[0] in mats for l in lab): print(n,U,V,w,h,' '.join('%s:%d%s'%l for l in lab))
