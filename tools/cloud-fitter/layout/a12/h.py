import sys,os,pickle,copy,time; sys.path.insert(0,os.path.join(os.path.dirname(os.path.abspath(__file__)),'tools'))
os.chdir(os.path.dirname(os.path.abspath(__file__)))
from fsim2 import *; import fastnb,rep,warnings; warnings.filterwarnings('ignore')
b=Base2('committed/pkp.csv','committed/store/we06multi06.txt'); nb=fastnb.install(b)
RET={v:[frozenset(lab) for n,lab,*_ in pickle.load(open('rchart_v%d.pkl'%v,'rb'))] for v in (2,3)}
def lab(t): return (t['mat'],t['id'][0],'b' if t['id'][1] else 'f')
def base_state():
    st=dict(b.state); st.update(pickle.load(open('base_state.pkl','rb'))); return st
def charts(st,vols=(2,3)):
    T=b.build(st); E=rep.neighbours(T); out={}
    for v in vols: out[v]=[frozenset(lab(T[i]) for i in C) for C in rep.charts(T,E,v)]
    return out
def pref(st,vols=(3,2)):
    ch=charts(st,vols); out=[]
    for v in vols:
        k=0
        while k<len(ch[v]) and k<len(RET[v]) and ch[v][k]==RET[v][k]: k+=1
        out.append(k)
    return tuple(out),ch
def counts(st):
    r,d=evaluate(b,b.build(st),(2,3,4)); return r
def fmt(c): return ' '.join('%s:%d%s'%l for l in sorted(c))
