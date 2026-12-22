# bord.py: state whose fronts follow retail's BACK chart order (backs default = front order)
import sys,os,pickle,copy; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from fsim2 import *
D=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..')
def bstate(b,vol,mat):
    out=pickle.load(open(os.path.join(D,'rchart_v%d.pkl'%vol),'rb'))
    seq=[l for n,lab,*_ in out for l in lab if l[0]==mat]
    s0=b.state[(vol,mat)]; n=len(s0['F'])
    bk=[t for _,t,s in seq[n:]]
    assert sorted(bk)==sorted(s0['F']) and all(s=='b' for _,t,s in seq[n:])
    st=copy.deepcopy(s0); st['F']=bk; st['B']=[(t,0) for t in bk]; st['exp']=False; st['form']={}
    return st
