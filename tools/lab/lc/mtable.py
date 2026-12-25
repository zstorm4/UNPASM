# mtable.py : the scan over all 44 worlds as one table a texture: our alpha, the DXT3 step, the net blocks (broken - fixed against live) over ALL worlds for every alpha in the step, the best alphas, worlds that speak -> malpha.tsv
import re,glob,collections,subprocess,sys
D=collections.defaultdict(lambda:collections.defaultdict(dict))
for p in glob.glob('tmp/ms_*.txt'):
	w=p[7:-4]
	for l in open(p):
		q=re.match(r'solo (\S+) (-?\d+) blocks touched (\d+), fixed (\d+), broken (\d+)',l)
		if q: D[q[1]][w][int(q[2])]=(int(q[4]),int(q[5]))
import objlist
rows=[]
for t,W in D.items():
	p0=objlist.passof(t)
	if p0 is None: rows.append((0,t,'texture not found by pasm\'s search')); continue
	a0=round(255*(1-p0)); n=round(a0/17); lo,hi=max(0,17*n-8),min(255,17*n+8); S={}
	for d in range(-9,10):
		a=a0-d
		if not lo<=a<=hi: continue
		S[a]=[sum(W[w].get(d,(0,0))[k] if d else 0 for w in W) for k in (0,1)]
	net={a:v[1]-v[0] for a,v in S.items()}; b=min(net.values()); best=sorted(a for a in net if net[a]==b)
	sp=[]
	for w in W:
		m={a:(W[w].get(a0-a,(0,0))[1]-W[w].get(a0-a,(0,0))[0] if a!=a0 else 0) for a in net}; k=min(m.values())
		if len(set(m.values()))>1: g=sorted(a for a in m if m[a]==k); sp.append((k,w,'%d-%d:%+d'%(g[0],g[-1],k)))
	rows.append((b,t,a0,'%d-%d'%(lo,hi),best,S[best[len(best)//2]],[x[1]+' '+x[2] for x in sorted(sp)]))
with open('malpha.tsv','w') as f:
	f.write('texture\tours\tstep\tbest alphas\tfixed\tbroken\tworlds (their own best alphas: net blocks)\n')
	for r in sorted(rows,key=lambda r:(r[0],r[1])):
		if len(r)>3: f.write('%s\t%d\t%s\t%s\t%d\t%d\t%s\n'%(r[1],r[2],r[3],'%d-%d'%(r[4][0],r[4][-1]),r[5][0],r[5][1],'; '.join(r[6])))
		else: f.write('%s\t%s\n'%(r[1],r[2]))
	
print('textures',len(rows),'that want another alpha',sum(1 for r in rows if r[0]<0))
