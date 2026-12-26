# fsim with front forms: state[(v,m)] = dict(F=[t..], B=[(t,r)..], exp=..., form={t:code})
# form codes: 0 as base; 1 turn (1,0,2); 2 flip (0,2,1); 3 turn+flip (1,2,0); 4 flip+turn (2,0,1)
import sys,os
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from fsim import *
PERM={0:(0,1,2),1:(1,0,2),2:(0,2,1),3:(1,2,0),4:(2,0,1),5:(2,1,0)}
REV={0:False,1:True,2:True,3:False,4:False,5:True}
class Base2(Base):
    def build(s,state):
        T=list(s.T)
        for (v,m),st in state.items():
            if st is s.state[(v,m)]: continue
            sl=s.mats[(v,m)]; F=st['F']; B=st['B']; fm=st.get('form',{})
            assert len(F)+len(B)==len(sl)
            fr={}
            for p,t in enumerate(F):
                f=s.front[(v,m,t)]; c=fm.get(t,0)
                if c==0: g=f
                else:
                    P=f['P']; pm=PERM[c]; rv=REV[c]
                    g=dict(vol=v,mat=m,back=False,P=[x for k in range(3) for x in P[3*pm[k]:3*pm[k]+3]],N=[-x for x in f['N']] if rv else f['N'],id=(t,rv))
                fr[t]=g; T[sl[p]]=g
            for p,(t,r) in enumerate(B):
                f=fr[t]; P=f['P']; V=[P[3:6],P[0:3],P[6:9]]
                Q=[x for k in range(3) for x in V[(k+r)%3]]
                T[sl[len(F)+p]]=dict(vol=v,mat=m,back=True,P=Q,N=[-x for x in f['N']],id=(t,not f['id'][1]))
        return T
