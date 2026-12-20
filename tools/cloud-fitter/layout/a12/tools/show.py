import sys,pickle,copy; sys.path.insert(0,'tools')
from fsim import *
def show(b,st,v,mats,lo=0,hi=60):
    T=b.build(st); r,d=evaluate(b,T,(2,3,4)); first,ch,per=d[v]
    print(r,'first off',first)
    out=[]
    for n,C in enumerate(ch):
        if T[C[0]]['mat'] in mats:
            out.append(('' if per[n] else '!')+' '.join(T[i]['mat']+':'+str(T[i]['id'][0])+('b' if T[i]['id'][1] else '') for i in C))
    print(' | '.join(out[lo:hi]))
