# compare our chart sequence (sim) with retail's around the first off-place chart
import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *
def show(b,st,vol,ctx=3,n=20):
    T=b.build(st); r,d=evaluate(b,T,(vol,)); first,ch,per=d[vol]
    out=pickle.load(open('rchart_v%d.pkl'%vol,'rb'))
    lab=lambda i:'%s:%d%s'%(T[i]['mat'],T[i]['id'][0],'b' if T[i]['id'][1] else 'f')
    print('vol',vol,'at',r[vol],'first off',first)
    if first is None: return
    for k in range(max(0,first-ctx),min(len(ch),first+n)):
        o=' '.join(lab(i) for i in ch[k]); rr=' '.join('%s:%d%s'%l for l in out[k][1]) if k<len(out) else ''
        print(k,'ok' if per[k] else '--','OURS',o,'| RET',rr)
