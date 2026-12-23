import sys,pickle,copy,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from fsim2 import *
from init2 import retail_state
D=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..')
def retail_single(b,vol,mat,inner=None):
    out=pickle.load(open(os.path.join(D,'rchart_v%d.pkl'%vol),'rb'))
    s0=b.state[(vol,mat)]
    if s0['B']: return None
    seq=[]
    for n,lab,*_ in out:
        L=[l for l in lab if l[0]==mat]
        if inner: L=inner(L)
        seq+=L
    F=[t for _,t,s in seq]; form={t:1 for _,t,s in seq if s=='b'}
    if sorted(F)!=sorted(s0['F']): return None
    st=copy.deepcopy(s0); st['F']=F; st['form']=form
    return st
def rstate(b,vol,mat):
    return retail_state(b,vol,mat) or retail_single(b,vol,mat)
