# cls.py <world> <folder> <out> <kind>...: the kinds' copies for walksums -ties: kind TAB class TAB items (a row a copy, each in the first one's order); groups that turn and move alike are one object
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from tie import *
w,d,out=sys.argv[1:4]; R=[]
def tr(T,a,b): 
	M,mv=clones.turn(T[a],T[b]); return tuple(round(x,2) for r in M for x in r)+tuple(round(x) for x in mv)
for k in sys.argv[4:]:
	T,U,cls=classes(d+'/'+w+'.wld',int(k)); C=[]
	for r,ms in cls: 
		r=sorted(r); maps=[{a:a for a in r}]+ms; big=max(r,key=lambda z:clones.math.dist(T[z][0],T[z][1])); C.append([r,maps,[tr(T,big,m[big]) for m in maps]])
	# merge classes whose copies move alike, whichever copy is first
	i=0
	while i<len(C):
		j=i+1
		while j<len(C):
			if len(C[i][1])==len(C[j][1])>1:
				for b in range(len(C[j][1])):
					base=C[j][1][b]; inv={v:a for a,v in base.items()}; q=max(base.values(),key=lambda z:clones.math.dist(T[z][0],T[z][1])); X=[tr(T,q,m[inv[q]]) for m in C[j][1]]
					near=lambda x,y:all(abs(p-q_)<=(.03 if n<9 else 1.5) for n,(p,q_) in enumerate(zip(x,y))); al=[next((n for n,x in enumerate(X) if near(x,y)),None) for y in C[i][2]]
					if None not in al and len(set(al))==len(al):
						new=[]
						for c,n in enumerate(al): m=dict(C[i][1][c]); m.update({v:C[j][1][n][a] for a,v in base.items()}); new.append(m)
						C[i][1]=new; C[i][0]=sorted(C[i][0]+list(base.values())); del C[j]; j-=1; break
			j+=1
		i+=1
	print('kind',k,[(len(r),len(m)) for r,m,t in C])
	for n,(r,maps,t) in enumerate(C):
		for m in maps: R.append('%s\t%d\t%s'%(k,n,' '.join(str(m[a]) for a in r)))
open(out,'w').write('\n'.join(R)+'\n')
