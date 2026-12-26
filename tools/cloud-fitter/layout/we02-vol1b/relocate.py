# relocate.py vol n lo hi : can retail chart n be moved to step p (lo<=p<hi) with the whole replay still exact?
import sys,pickle,numpy as np
from numpy.lib.stride_tricks import sliding_window_view as swv
vol=int(sys.argv[1]); n=int(sys.argv[2]); lo,hi=int(sys.argv[3]),int(sys.argv[4])
S,C=pickle.load(open('tools/rseq_v%d.pkl'%vol,'rb'))
def replay(seq):
    Top=np.zeros(1024,dtype=np.int64)
    for k,c in enumerate(seq):
        m=swv(Top,c['w']).max(1); x=int(np.argmin(m)); b=int(m[x])
        if (x,b)!=(c['U'],c['V']): return k
        Top[x:x+c['w']]=b+c['h']
    return len(seq)
c=S[n]; rest=S[:n]+S[n+1:]
print('ok steps',[p for p in range(lo,hi) if replay(rest[:p]+[c]+rest[p:])==len(S)])
