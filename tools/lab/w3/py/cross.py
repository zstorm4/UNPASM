# cross.py <pieces.wld> <vol>: where each coordinate of a volume's running sum crosses a power of two (only these places let an order change the sum)
import sys,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from volsum import *
K=load(sys.argv[1],int(sys.argv[2])); s=(0.,0.,0.,0); e=[None]*3; O=[{},{},{}]
for k,(nm,sh,T) in enumerate(K):
	for n,t in enumerate(T):
		for p in t:
			s=run(s,[[p]])
			for c in range(3):
				x=math.frexp(s[c])[1]
				if x!=e[c]: O[c].setdefault((k,nm,len(T),max(x,e[c] or 0)-1),[]).append(n); e[c]=x
for c in range(3):
	print('xyz'[c]); 
	for k,v in O[c].items():
		if k[3]>=13: print('  ',k[0],k[1],'of',k[2],'2^%d'%k[3],'at triangles',v[:12],len(v))
