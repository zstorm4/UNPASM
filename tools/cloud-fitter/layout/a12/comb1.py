from h import *
from evalx import evalx
st=base_state(); s=copy.deepcopy(st[(3,'44')])
s['F']=[0,1,2,11,3,8,6,7,9,12,13,5,10,15,16,17,18,14,4]
s['B']=[(t,0) for t in [1,2,3,8,11,6,7,9,12,13,17,15,14,0,16,10,5,18,4]]
s['form']={}; st[(3,'44')]=s
p,ch=pref(st); print('pref',p); print(counts(st))
for i in range(320,350): print(i,fmt(ch[3][i]),'|',fmt(RET[3][i]))
pickle.dump({(3,'44'):s},open('runs/comb1.pkl','wb'))
