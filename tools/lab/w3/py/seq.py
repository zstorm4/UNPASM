# seq.py <world> <in> <kind> <out> [seeds=n runs=n heat=x free=1 chain=file]: the lists that are not right one after another, each alone, the right ones' orders kept (free=1: not kept, then all annealed together)
import sys,os,subprocess,re; W='D:/unpasm-source/Output/meshwork/w3m/'; os.chdir(W); R='D:/unpasm-source/Original_Sources/retailxbox.mst'
w,d,k,out=sys.argv[1:5]; o=dict(seeds='12',runs='30000',heat='1.5',free='0',chain=''); o.update(x.split('=') for x in sys.argv[5:]); tag='%s_%s_%s'%(w[:4],k,out); B=W+os.environ.get('BLD','y18')+'/lmtools.exe'
def wj(d,*a): return subprocess.run([B,'walkjoin',R,d,'data','x/wj',w,k,'-all','-links','-charts']+list(a),capture_output=True,text=True).stdout
def state(d):
	a=wj(d,'-show','x/sq_%s.txt'%tag,'-order','x/sq_%s.o'%tag); m=[l for l in a.splitlines() if ' lists, ' in l][0]; c={q.rsplit(':',1)[0]:int(q.rsplit(':',1)[1]) for q in m.split('cost',1)[1].split(': ',1)[1].split() if ':' in q}
	O={}; key=None
	for l in open('x/sq_%s.txt'%tag):
		q=l.rstrip('\n').split('\t')
		if q[0]=='L': key=q[1]
		elif q[0]=='in':
			u=[]; s=set()
			for z in q[1].split():
				if z not in s: s.add(z); u.append(z)
			O[key]=' '.join(u)
	return c,O
def put(d,f,out): subprocess.run([sys.executable,'-I','py/putord.py',d,w,k,f,out],check=True)
cur=d; bad=set()
for step in range(12):
	c,O=state(cur); L={x:v for x,v in c.items() if not x.startswith('charts')}; print('state',c,flush=True)
	T=[x for x in sorted(L,key=L.get) if x not in bad]
	if not T: break
	t=T[0]; rows=[] if o['free']=='1' else [O[x] for x in O if x not in L]
	if o['chain']: rows+=open(o['chain']).read().splitlines()
	open('x/sq_%s.ch'%tag,'w').write('\n'.join(rows)); best=None
	for sd in range(1,int(o['seeds'])+1):
		f='x/sq_%s.s'%tag; a=wj(cur,'-chain','x/sq_%s.ch'%tag,'-only',t,'-runs',o['runs'],'-heat',o['heat'],'-seed',str(sd),'-order',f); m=re.findall(r'^  cost (\d+)',a,re.M); q=int(m[-1]) if m else 0
		if best is None or q<best: best=q
		if q==0: break
	print(' ',t,'seeds',sd,'best',best,flush=True)
	if best: bad.add(t); continue
	put(cur,f,out); cur=out
	if o['chain']: subprocess.run([sys.executable,'-I','py/rechain.py',f,o['chain'],'x/sq_%s.c2'%tag],check=True); o['chain']='x/sq_%s.c2'%tag if o['chain']!='x/sq_%s.c2'%tag else o['chain']
print('END',c)
