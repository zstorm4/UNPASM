import sys,pickle; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; st=dict(b.state); V=int(sys.argv[1]); want=sys.argv[2].split(',')
for p in sys.argv[3:]: st.update(pickle.load(open(p,'rb')))
T=b.build(st); E=e.allE(T); L=lambda i:'%s:%d%s'%(T[i]['mat'],T[i]['id'][0],'b' if T[i]['id'][1] else '') if i>=0 else '-'
F=st[(V,'14')]['F']
for i,t in enumerate(T):
    if t['vol']==V and L(i) in want: print(L(i),'pos',F.index(t['id'][0]) if t['mat']=='14' else '', 'E',[L(j) for j in E[i]])
