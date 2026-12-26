# retail chart sequence for a volume from rseq_v<vol>.pkl, members labelled by (mat, front id, side) in base ids
import sys,os,pickle; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from fsim2 import *
from rorder import load
vol=int(sys.argv[1])
b=Base2('committed/pkp.csv','committed/store/we05multi05.txt')
R=load('committed/pkp.csv',vol)
S,C=pickle.load(open('tools/rseq_v%d.pkl'%vol,'rb'))
vt=[t for t in b.T if t['vol']==vol]
assert len(vt)==len(R)
out=[]
for n,c in enumerate(S):
    lab=[(vt[i]['mat'],vt[i]['id'][0],'b' if vt[i]['id'][1] else 'f') for i in c['g']]
    out.append((n,lab,c['U'],c['V'],c['w'],c['h']))
pickle.dump(out,open('rchart_v%d.pkl'%vol,'wb'))
print(len(out))
