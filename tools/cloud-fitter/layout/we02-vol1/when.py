# when.py U V w h statefiles: after which of our (at-place) charts the skyline would put a w-wide box at (U,V)
import sys,pickle; sys.path.insert(0,'tools')
from eng import *
from numpy.lib.stride_tricks import sliding_window_view as swv
e=Eng(); b=e.b; st=dict(b.state)
U,V0,w,h=map(int,sys.argv[1:5])
for p in sys.argv[5:]: st.update(pickle.load(open(p,'rb')))
V=1; r,d,T=e.evaluate(st,[V],strict=False); f,ch,per=d[V]; fsim.pack(T,ch,V); WH=fsim.pack.wh
W,H=fsim.PAGE[V]; Top=np.zeros(W,dtype=np.int64)
for k in range(f):
    m=swv(Top,w).max(1); x=int(np.argmin(m))
    if (x,int(m[x]))==(U,V0): print('fits after chart',k-1,'next chart',k,'seed',T[ch[k][0]]['mat'],T[ch[k][0]]['id'])
    ww,hh=WH[k]; mm=swv(Top,ww).max(1); xx=int(np.argmin(mm)); Top[xx:xx+ww]=int(mm[xx])+hh
m=swv(Top,w).max(1); x=int(np.argmin(m)); print('at f',f,'sky',x,int(m[x]))
