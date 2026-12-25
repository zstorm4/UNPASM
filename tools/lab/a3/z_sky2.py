exec(open('z_sky.py').read().split("t,w=T(2)")[0])
t,w=T(0);P=collections.Counter(p for q in t for p in q);pole=max(P,key=P.get);R,rest=rings(t,pole);n=22;W=set(rot(q) for q in t);res=[]
for d in(1,-1):
	for s in range(n):
		for sh in(0,1):
			Q=[[r_[(s+d*k-i*sh)%n] for k in range(n)] for i,r_ in enumerate(R)][::-1]
			for dg in(0,1):
				F=[]
				for i in range(len(Q)-1):
					for k in range(n):
						na,nb,nc,nd=Q[i][k],Q[i+1][k],Q[i+1][(k+1)%n],Q[i][(k+1)%n]
						F+=[(na,nb,nc),(na,nc,nd)] if dg==0 else [(nb,nc,nd),(nb,nd,na)]
				for c0 in(0,1):
					G=F+[(pole,Q[-1][(k+1)%n],Q[-1][k]) for k in range(n)] if c0==0 else F+[(pole,Q[-1][k],Q[-1][(k+1)%n]) for k in range(n)]
					G2=[(pole,)+x[1:] for x in G[-n:]]
					for rv in(0,1):
						FF=[(q[1],q[0],q[2]) for q in G] if rv else G
						if all(rot(q) in W for q in FF): res.append((av(FF),d,s,sh,dg,c0,rv))
						# every quad column by column as well
print(len(res));rank(res,w)
ys=[len(r) for r in R];print(ys,[round(r[0][1]) for r in R],pole)
