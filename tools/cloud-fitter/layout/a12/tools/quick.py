import sys,pickle,copy; sys.path.insert(0,'tools')
from fsim2 import *; from init2 import retail_state
import rep, fastnb
from cmp import show
b=Base2('committed/pkp.csv','committed/store/we06multi06.txt'); fastnb.install(b)
def rs():
    st=dict(b.state)
    for vm in [(2,'25'),(3,'43'),(3,'44')]: st[vm]=retail_state(b,*vm)
    return st
def mv(st,vm,t,before,which='F'):
    s=copy.deepcopy(st[vm]); L=s[which]
    if which=='F':
        L.remove(t); L.insert(L.index(before),t)
    st[vm]=s
