exec(open('z_sky.py').read().split("t,w=T(2)")[0])
x=m.mats[0];c=x.cl[0];vb=c.vb;tr=wm.tris(m,c)
t=[tuple(wm.pos(m,vb,i) for i in q) for q in tr];P=collections.Counter(p for q in t for p in q);pole=max(P,key=P.get);R,rest=rings(t,pole)
at={pole:(-1,0)}
for i,r_ in enumerate(R):
	for k,p in enumerate(r_): at[p]=(i,(k-0)%22)
idx=sorted(set(i for q in tr for i in q));print(len(idx),idx[0],idx[-1])
print(' '.join('%d.%d'%at[wm.pos(m,vb,i)] for i in idx))
print('strips',[(n,s) for n,s in c.strips],c.list)
