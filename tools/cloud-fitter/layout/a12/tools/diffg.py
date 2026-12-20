import sys,pickle; sys.path.insert(0,'tools')
from fsim import *
from rseq import retail_seq
from rorder import load
b=Base(sys.argv[1],sys.argv[2])
T=b.build(b.state); r,d=evaluate(b,T,(2,3)); print(r)
for v,(W,H) in ((2,(256,256)),(3,(512,256))):
    R=load(sys.argv[1],v); ok,S,C=retail_seq(R,W,H)
    off=[i for i,t in enumerate(b.T) if t['vol']==v][0]
    ident=lambda i:(b.T[off+i]['mat'],)+b.T[off+i]['id']
    rs=[frozenset(ident(i) for i in c['g']) for c in S]
    geo=lambda s:frozenset((m,t) for m,t,bk in s)
    first,ch,per=d[v]
    os_=[frozenset((T[i]['mat'],)+T[i]['id'] for i in c) for c in ch]
    ourset=set(os_); ourgeo=collections.Counter(geo(s) for s in os_)
    miss=collections.Counter(); missg=collections.Counter()
    for s in rs:
        if s not in ourset: miss[next(iter(s))[0]]+=1
        if ourgeo[geo(s)]==0: missg[next(iter(s))[0]]+=1
    print('vol',v,'retail charts',len(rs),'ours',len(os_),'missing exact by mat',dict(miss),'missing even by geometry',dict(missg))
    # first positions where sequence differs (geometry-equivalent)
    k=0
    while k<min(len(rs),len(os_)) and geo(rs[k])==geo(os_[k]): k+=1
    print(' geo-equal prefix',k)
