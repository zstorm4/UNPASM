# jverify.py <base.ld> <cand.ld> : predicted measures of a candidate (pasm r52-c + fixed-sim delta)
import sys; sys.path.insert(0,'/home/user/work/we02/swarm/lampN/scripts'); from jlib import *
C=Ctx(); B=LD(sys.argv[1]); N=LD(sys.argv[2])
for L,n in ((B,'base'),(N,'cand')): print(n,'shooter/next texels',[(m,v,u,t.round(1).tolist()) for m,v,u,t in shooter(L)[:2]])
measures(C,B,N,tris=[int(x) for x in sys.argv[3:]])
