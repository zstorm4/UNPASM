# mrange.py <world>... : per see-through texture: the net change (broken - fixed blocks) for each move of its pass; the moves with the least, and what they fix
import sys,re,collections
for w in sys.argv[1:]:
	D=collections.OrderedDict()
	for l in open('tmp/ms_%s.txt'%w):
		q=re.match(r'solo (\S+) (-?\d+) blocks touched (\d+), fixed (\d+), broken (\d+)',l)
		if q: D.setdefault(q[1],{0:(0,0,0)})[int(q[2])]=(int(q[5])-int(q[4]),int(q[4]),int(q[5]))
	for t,m in sorted(D.items(),key=lambda x:min(v[0] for v in x[1].values())):
		b=min(v[0] for v in m.values()); g=sorted(k for k in m if m[k][0]==b); print('  %s %s best net %d at %s (fixed %d broken %d at %+d)%s | all: %s'%(w,t,b,'%+d..%+d'%(g[0],g[-1]),m[g[len(g)//2]][1],m[g[len(g)//2]][2],g[len(g)//2],' NO EFFECT' if len(g)==len(m) and b==0 else '',' '.join('%+d:%d'%(k,m[k][0]) for k in sorted(m)) if len(g)<len(m) else ''))
