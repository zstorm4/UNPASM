# permm.py <world> <seg> <box x0,y0,z0,x1,y1,z1> <walk> : moves each material of a volume to every other place in pasm's list and lists the blocks that come to retail's / leave it (boxed sim)
import sys,subprocess,os,re
w,seg,box,wk=sys.argv[1:5]; seg=int(seg); d='%s/ctl/sim/'%w; amb=open(d+'amb.txt').read().strip(); L=open(d+wk).read().split('\n'); h=L[0]; R=[l.split(',') for l in L[1:] if l]
a=[r for r in R if int(r[1])<seg]; m=[r for r in R if int(r[1])==seg]; b=[r for r in R if int(r[1])>seg]; K=[]; [K.append(r[2]) for r in m if r[2] not in K]; G={k:[r for r in m if r[2]==k] for k in K}
free=next(l.split()[0] for l in open(d+'d.txt') if l[0]!='#' and len(l.split())>=13 and l.split()[1]!='3')
def run(order):
	out=a+[r for k in order for r in G[k]]+b; open(d+'pw.csv','w').write('\n'.join([h]+[','.join([str(i)]+r[1:]) for i,r in enumerate(out)])+'\n')
	e=dict(os.environ,DUMPRAW='pr.csv'); subprocess.run([os.path.abspath('sim11k.exe'),'pw.csv','w.lmv','lights.txt','src.aid','D:/unpasm-source/Work5/t3/cs/Hemisphere.h','zp']+box.split(',')+['-lights','d.txt','-amb',amb,'-free',free,'-iters','0','-objtris','objx.csv','-masks','mg.csv'],cwd=d,env=e,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
	t=subprocess.run([os.path.abspath('rt.exe'),d+'pr.csv','ret/'+w,amb,'-list','99999'],stdout=subprocess.PIPE,stderr=subprocess.DEVNULL,text=True).stdout; S=set()
	for l in t.split('\n'):
		q=re.match(r'(\d+) .*sim unlike retail \d+ blocks ([^|]*)',l)
		if q: S|={q[1]+':'+x for x in q[2].split()}
	return S
B=run(K); print('order',[(k,G[k][0][3],len(G[k])) for k in K],'base unlike',len(B),flush=True); seen={tuple(K)}
for i in range(len(K)):
	for j in range(len(K)):
		o=K[:i]+K[i+1:]; o.insert(j,K[i])
		if tuple(o) in seen: continue
		seen.add(tuple(o)); S=run(o)
		if S!=B: print(G[K[i]][0][3],K[i],'to',j,'fixed',sorted(B-S),'broken',len(S-B),sorted(S-B)[:6],flush=True)
