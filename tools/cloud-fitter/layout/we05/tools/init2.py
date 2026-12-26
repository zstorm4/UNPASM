import sys,pickle,copy; sys.path.insert(0,'tools')
from fsim2 import *
def retail_state(b,vol,mat,form_turn=1):
    out=pickle.load(open('rchart_v%d.pkl'%vol,'rb'))
    seq=[l for n,lab,*_ in out for l in lab if l[0]==mat]
    s0=b.state[(vol,mat)]; n=len(s0['F'])
    fr=seq[:n]; bk=seq[n:]
    F=[t for _,t,s in fr]; form={t:form_turn for _,t,s in fr if s=='b'}
    if sorted(F)!=sorted(s0['F']) or sorted(t for _,t,s in bk)!=sorted(s0['F']): return None
    st=copy.deepcopy(s0); st['F']=F; st['B']=[(t,0) for _,t,s in bk]; st['form']=form
    return st
