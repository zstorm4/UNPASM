# undgrp.py <UN dump> <whole .wld> <kind> <lx,ly,lz>: per volume, the undrawn pieces in their vertices' order, each facing (+) or away (-) from the sun
import sys; src=open('py/undsolve.py').read(); sys.argv,LA=sys.argv[:4],sys.argv[4]; exec(src[:src.index('# constraints between')])
L=[float(v) for v in LA.split(',')]
fac=lambda T:dot(nrm(T),L)<0
for g,(U,own) in vols.items():
	R=sorted((max(u[3]),o,'+' if fac(u[4]) else '-') for u,o in zip(U,own)); print(g[0],'away',sum(r[2]=='-' for r in R),' '.join('%s%d'%(r[2],r[1]) for r in R))
