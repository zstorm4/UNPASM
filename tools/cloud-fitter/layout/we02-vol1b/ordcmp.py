# ordcmp.py dir vol: compare a build's triangle order (dir/pkx.csv) with the simulated state (dir/state.pkl), by geometry
import sys,pickle,csv; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; st=dict(b.state); st.update(pickle.load(open(sys.argv[1]+'/state.pkl','rb'))); V=int(sys.argv[2])
T=b.build(st)
R=sorted([r for r in csv.DictReader(open(sys.argv[1]+'/pkx.csv')) if r['vol']==str(V)],key=lambda r:int(r['i']))
key=lambda P:tuple(sorted(tuple(round(x,2) for x in P[3*c:3*c+3]) for c in range(3)))
VT=[t for t in T if t['vol']==V]
ours=[key(t['P']) for t in VT]; built=[key([float(r[c+str(k)]) for k in range(3) for c in 'xyz']) for r in R]
diff=[k for k in range(len(ours)) if ours[k]!=built[k]]
print('vol',V,'differ',len(diff),'first',[(k,VT[k]['mat'],VT[k]['id'],[j for j,x in enumerate(built) if x==ours[k]][:3]) for k in diff[:6]])
