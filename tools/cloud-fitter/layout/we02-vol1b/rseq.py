# infer retail's chart order by replaying the skyline packer; print our vs retail sequences
import sys,pickle; sys.path.insert(0,'tools')
from rorder import *
sys.setrecursionlimit(100000)
def retail_seq(R,W,H,L=8.8):
    G=retail_groups(R)
    C=[]
    for g in G:
        g=sorted(g); rows=[R[i] for i in g]
        (u,v,_,_),w,h=placement(rows,L)
        C.append(dict(g=g,U=int(round(u)),V=int(round(v)),w=min(max(w,6),W),h=min(max(h,6),H),first=g[0]))
    C.sort(key=lambda c:c['first'])
    Top=[0]*W; left=list(range(len(C))); seq=[]
    def place(w):
        nBest=H; nAt=-1
        for x in range(0,W-w+1):
            seg=Top[x:x+w]
            if max(seg)>=nBest: continue
            nAt=x; nBest=max(seg)
        return nAt,nBest
    cache={}
    def dfs():
        if not left: return True
        tried=0
        for k in list(left):
            c=C[k]; at,b=place(c['w'])
            if at==c['U'] and b==c['V']:
                old=Top[at:at+c['w']]; Top[at:at+c['w']]=[b+c['h']]*c['w']; left.remove(k); seq.append(k)
                if dfs(): return True
                seq.pop(); left.append(k); left.sort(); Top[at:at+c['w']]=old
                tried+=1
                if tried>3: return False
        return False
    ok=dfs()
    return ok,[C[k] for k in seq],C
if __name__=='__main__':
    vol=int(sys.argv[2]); W,H=int(sys.argv[3]),int(sys.argv[4])
    R=load(sys.argv[1],vol)
    ok,S,C=retail_seq(R,W,H,float(sys.argv[5]))
    print('replay ok',ok,len(S),'of',len(C))
    pickle.dump((S,C),open('tools/rseq_v%d.pkl'%vol,'wb'))
    ours=collections.OrderedDict()
    for i,r in enumerate(R): ours.setdefault(int(r['chart']),[]).append(i)
    O=list(ours.values())
    nm=lambda i:R[i]['material']+':'+R[i]['triangle']+('b' if R[i]['back']!='0' else '')
    k=0
    while k<min(len(O),len(S)) and sorted(O[k])==S[k]['g']: k+=1
    print('same prefix',k)
    lo=max(0,k-3)
    print('OURS  :',' | '.join(' '.join(nm(i) for i in c) for c in O[lo:k+25]))
    print('RETAIL:',' | '.join(' '.join(nm(i) for i in c['g']) for c in S[lo:k+25]))
