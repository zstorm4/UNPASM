# initial state from retail chart sequences: fronts in retail order with retail's side, backs in retail order
import sys,pickle,copy; sys.path.insert(0,'tools')
from fsim2 import *
def retail_state(b,vol,mat,form_turn=1):
    out=pickle.load(open('rchart_v%d.pkl'%vol,'rb'))
    seq=[l for n,lab,*_ in out for l in lab if l[0]==mat]
    n=len(b.state[(vol,mat)]['F'])
    # front list = first n geometries in retail order
    fr=seq[:n]; bk=seq[n:]
    F=[t for _,t,s in fr]; form={t:form_turn for _,t,s in fr if s=='b'}
    assert sorted(F)==list(range(n)),(vol,mat,F)
    B=[(t,0) for _,t,s in bk]; assert sorted(t for t,_ in B)==list(range(n))
    st=copy.deepcopy(b.state[(vol,mat)]); st['F']=F; st['B']=B; st['form']=form; st['exp']=True
    return st
if __name__=='__main__':
    b=Base2('committed/pkp.csv','committed/store/we06multi06.txt')
    for ft in (1,2):
        st=dict(b.state); st[(3,'43')]=retail_state(b,3,'43',ft)
        r,d=evaluate(b,b.build(st),(2,3,4)); print('43 only form',ft,r,'first off',{v:d[v][0] for v in d})
        st[(2,'25')]=retail_state(b,2,'25',ft)
        r,d=evaluate(b,b.build(st),(2,3,4)); print('43+25 form',ft,r,'first off',{v:d[v][0] for v in d})
    st=dict(b.state); st[(2,'25')]=retail_state(b,2,'25',1)
    r,d=evaluate(b,b.build(st),(2,3,4)); print('25 only',r,{v:d[v][0] for v in d})
    r,d=evaluate(b,b.build(b.state),(2,3,4)); print('base',r,{v:d[v][0] for v in d})
