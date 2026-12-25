# undplace.py <world> <volume>: where in retail's vertex buffers the undrawn triangles' vertices lie, between which drawn materials: the only places their material can have
import sys,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
w,n=sys.argv[1:3]; m=wm.load('D:/unpasm-source/Output/meshwork/wld/vol_ret/%s_v%03d.ape'%(w,int(n)))
use=collections.defaultdict(dict)
for k,x in enumerate(m.mats):
	for c in x.cl:
		for t in wm.seqs(m,c):
			for i in t[1]: use[c.vb].setdefault(i,set()).add(k)
for vb,v in enumerate(m.vbs):
	R=[]
	for i in range(v['n']):
		k=tuple(sorted(use[vb].get(i,())))
		if R and R[-1][0]==k: R[-1][2]=i
		else: R.append([k,i,i])
	print('vb',vb,'st',v['st'],'inf',v['inf'],[(('/'.join('%d:%s'%(q,m.mats[q].layers[-12:]) for q in k) or 'UNDRAWN'),a,b) for k,a,b in R if b-a>1 or not k])
