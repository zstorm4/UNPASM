# free.py <world> <folder> <sib spec> <out>: the items that may move: all but those the sibling has corner for corner and by texture coordinates
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w4n/py3'); from ord import *
w,d,sib,out=sys.argv[1:5]; A,got=cached(W+d+'/'+w+'.wld',sib); keep=set(sys.argv[5].split(',')) if len(sys.argv)>5 else None
with open(out,'w') as f:
	for n,x in enumerate(A):
		if x[1]: continue
		g=got.get(n)
		if not g or g[3]!='=' or (keep and nm(g) not in keep): f.write('%d\t%d\n'%(x[2],x[3]))
