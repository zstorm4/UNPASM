# permo.py <world> <box> <walk> <objs> mesh|inst : leaves each object mesh (or placement) out of pasm's list, boxed, and names the blocks that come to retail's / leave it
import sys,subprocess,os,re
w,box,wk,ob,mode=sys.argv[1:6]; d='%s/ctl/sim/'%w; amb=open(d+'amb.txt').read().strip(); L=open(d+ob).read().split('\n'); h=L[0]; R=[l for l in L[1:] if l]; key=(lambda l:l.split(',')[1].split(' ')[-1]) if mode=='mesh' else (lambda l:l.split(',')[1])
free=next(l.split()[0] for l in open(d+'d.txt') if l[0]!='#' and len(l.split())>=13 and l.split()[1]!='3'); exe=os.environ.get('SIMX','sim11k.exe')
def run(rows):
	open(d+'po.csv','w').write('\n'.join([h]+rows)+'\n'); e=dict(os.environ,DUMPRAW='po_r.csv',AFF='c')
	subprocess.run([os.path.abspath(exe),wk,'w.lmv','lights.txt','src.aid','D:/unpasm-source/Work5/t3/cs/Hemisphere.h','zo']+box.split(',')+['-lights','d.txt','-amb',amb,'-free',free,'-iters','0','-objtris','po.csv','-masks','mg.csv'],cwd=d,env=e,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
	t=subprocess.run([os.path.abspath('rt.exe'),d+'po_r.csv','ret/'+w,amb,'-list','99999'],stdout=subprocess.PIPE,stderr=subprocess.DEVNULL,text=True).stdout; S=set()
	for l in t.split('\n'):
		q=re.match(r'(\d+) .*sim unlike retail \d+ blocks ([^|]*)',l)
		if q: S|={q[1]+':'+x for x in q[2].split()}
	return S
B=run(R); print('base unlike',len(B),flush=True); K=[]; [K.append(k) for k in map(key,R) if k not in K]
for k in K:
	S=run([l for l in R if key(l)!=k])
	if S!=B: print(k,'fixed',sorted(B-S)[:8],'broken',len(S-B),sorted(S-B)[:5],flush=True)
print('done',len(K))
