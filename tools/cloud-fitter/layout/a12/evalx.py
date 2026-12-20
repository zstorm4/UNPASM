# evaluate with an optional override of chart sets (by labels) for vol 3/2
from h import *
def evalx(st,override=None,vols=(2,3)):
    T=b.build(st); E=rep.neighbours(T); res={}; first={}
    L={i:(T[i]['vol'],)+lab(T[i]) for i in range(len(T))}
    for v in vols:
        ch=rep.charts(T,E,v)
        if override and v in override: ch=override[v](T,ch)
        pk=pack(T,ch,v)
        if pk is None: res[v]=-1; continue
        at=0; per=[]
        for n,(C,Mn,au,av,x,bb) in enumerate(pk):
            ok_all=True
            for i in C:
                t=T[i]; mu=b.retail[(t['vol'],t['mat'])+t['id']]; ok=True
                for c in range(3):
                    u=(t['P'][3*c+au]-Mn[au])/8.8+x+0.5; vv=(t['P'][3*c+av]-Mn[av])/8.8+bb+0.5
                    m2=mu.get(tuple(round(q,3) for q in t['P'][3*c:3*c+3]))
                    if m2 is None or abs(u-m2[0])>0.6 or abs(vv-m2[1])>0.6: ok=False
                at+=ok; ok_all&=ok
            per.append((len(C),sum(1 for i in C)))
        res[v]=at
    return res
def retail_block(mat,v=3):
    def f(T,ch):
        idx={lab(T[i]):i for i in range(len(T)) if T[i]['vol']==v}
        R=[c for c in RET[v] if any(l[0]==mat for l in c)]
        pos=[k for k,C in enumerate(ch) if any(T[i]['mat']==mat for i in C)]
        out=[C for C in ch if not any(T[i]['mat']==mat for i in C)]
        new=[[idx[l] for l in c] for c in R]
        # insert at first position of the material's block
        p=pos[0]; return ch[:p]+new+[C for C in ch[p:] if not any(T[i]['mat']==mat for i in C)]
    return f
if __name__=='__main__':
    st=base_state(); print('base',evalx(st))
    print('44 forced',evalx(st,{3:retail_block('44')}))
def block_from(charts_lab,mat='44',v=3):
    def f(T,ch):
        idx={lab(T[i]):i for i in range(len(T)) if T[i]['vol']==v}
        pos=[k for k,C in enumerate(ch) if any(T[i]['mat']==mat for i in C)]
        new=[[idx[l] for l in c] for c in charts_lab]
        p=pos[0]; return ch[:p]+new+[C for C in ch[p:] if not any(T[i]['mat']==mat for i in C)]
    return f
def parse(s): return [frozenset((x.split(':')[0],int(x.split(':')[1][:-1]),x[-1]) for x in c.split()) for c in s.split('|')]
