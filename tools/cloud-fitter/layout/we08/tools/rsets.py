# rsets.py vol L : retail chart sets (unordered, sorted by our first index) labelled in base ids -> rset_v<vol>.pkl
import sys,os,pickle; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from fsim2 import *
from rorder import load,retail_groups
vol=int(sys.argv[1])
b=Base2('committed/pkp.csv','committed/store/we08multi08.txt')
R=load('committed/pkp.csv',vol); vt=[t for t in b.T if t['vol']==vol]
G=sorted(sorted(g) for g in retail_groups(R))
out=[frozenset((vt[i]['mat'],vt[i]['id'][0],'b' if vt[i]['id'][1] else 'f') for i in g) for g in G]
pickle.dump(out,open('rset_v%d.pkl'%vol,'wb')); print(len(out))
