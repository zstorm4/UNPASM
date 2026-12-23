# hgt.py [state.pkl]: vol1 skyline height needed at lumel 1.0 / 2.0 with width 1024 (page height unbounded)
import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkp.csv','committed/store/we08multi08.txt'); fastnb.install(b)
st=dict(b.state)
for p in sys.argv[1:]: st.update(pickle.load(open(p,'rb')))
T=b.build(st); E=rep.neighbours(T)
for V in (1,2):
    ch=rep.charts(T,E,V)
    for l in ((1.0,2.0) if V==1 else (0.5,1.0)):
        pack.top=0; p=pack(T,ch,V,l,(1024,100000)); print('top',pack.top)
        import numpy as np
        print('vol',V,'L',l,'charts',len(ch),'height',max(y+0 for *_,x,y in p))
