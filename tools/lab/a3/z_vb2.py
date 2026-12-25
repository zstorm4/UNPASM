import sys
exec(open('py/dome.py').read().split("if __name__")[0])
n,mi=sys.argv[1],int(sys.argv[2]);m=wm.load('../ret_raw/%s.ape'%n);x=m.mats[mi];c=x.cl[0];vb=c.vb;tr=wm.tris(m,c)
t=[tuple(wm.pos(m,vb,i) for i in q) for q in tr];C=comps(t);at={}
print('avg',struct.unpack('<3f',x.avg),'strips',[(a,b) for a,b in c.strips],c.list,'nverts',m.vbs[vb]['n'])
for ci,q in enumerate(C):
	P=collections.Counter(p for w in q for p in w);k=max(P.values());pole=max(P,key=P.get);r=rings(q,pole) if k>=12 else None
	if r:
		R,rest=r;at[pole]='%s:P'%ci;print('part',ci,'faces',len(q),'rings',len(R),'rest',len(rest),[round(w[0][1]) for w in R],'pole',[round(v,2) for v in pole])
		for i,r_ in enumerate(R):
			for j,p in enumerate(r_): at[p]='%d:%d.%d'%(ci,i,j)
	else:
		ps=sorted(P,key=lambda p:(round(p[1]),math.atan2(p[2],p[0])));lv=sorted(set(round(p[1]) for p in P));print('part',ci,'faces',len(q),'levels',[(l,sum(round(p[1])==l for p in P)) for l in lv][:12])
		cnt=collections.Counter()
		for p in ps: l=lv.index(round(p[1]));at[p]='%d:%s%d'%(ci,'abcdefghijkl'[min(l,11)],cnt[l]);cnt[l]+=1
idx=sorted(set(i for q in tr for i in q));print(' '.join(at[wm.pos(m,vb,i)] for i in idx))
print('list tris',' '.join('/'.join(at[p] for p in q) for q in t[:c.list[0]]))
