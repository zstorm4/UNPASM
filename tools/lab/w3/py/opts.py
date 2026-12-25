# opts.py <world> <base folder> <siblings> <far> <opt>... : every kind by each option at once (lists stand alone by kind): lists wrong per kind and option
import sys,os,subprocess,collections,re
w,base,sib,far=sys.argv[1:5]; O=sys.argv[5:]; W='D:/unpasm-source/Output/meshwork/w3m/'; os.chdir(W); X=W+'../w1/i11/lmtools.exe'; R='D:/unpasm-source/Original_Sources/retailxbox.mst'
import shutil
sys.path.insert(0,W+'../w5/py'); import wldsrc
S=wldsrc.load(base+'/'+w+'.wld'); nk=max(len(s.mats) for s in S)
res={}
for o in O:
	T='o_'+w[2:4]+o.replace(',','_'); os.makedirs(T,exist_ok=True); os.makedirs('wl/'+T,exist_ok=True); shutil.copy('d7/'+w+'.aid',T)
	if o=='base': shutil.copy(base+'/'+w+'.wld',T)
	else:
		e=dict(os.environ,CHAINS='*:'+o) if o!='0' else dict(os.environ)
		r=subprocess.run([sys.executable,'-I','py/sib4.py',base+'/'+w+'.wld',sib,'-','-',T+'/'+w+'.wld',far],env=e,capture_output=True,text=True)
		if r.returncode: print(r.stderr[-600:]); sys.exit(1)
	subprocess.run([X,'walklists',R,T,'wl/'+T,w],capture_output=True)
	for l in open('wl/%s/%s.tsv'%(T,w)):
		q=l.rstrip('\n').split('\t')
		if q[6] not in '01': continue
		res.setdefault((int(q[1]),q[2],q[3],int(q[4])),{})[o]=q[6]
print('list',*O)
for k in sorted(res):
	v=[res[k].get(o,'-') for o in O]
	if '0' in v: print('%d:%s %s %d'%k,' '.join(x if x!='1' else '+' for x in v))
