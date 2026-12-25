# opt2.py <world> <base folder> <sib spec> <tag> "<opts>" ["<opts>"...] : each set of ord.py options over the whole world; the lists that are not right in any
import sys,os,subprocess,shutil; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from ord import *
w,base,sib,tag=sys.argv[1:5]; O=sys.argv[5:]; os.chdir(W); R='D:/unpasm-source/Original_Sources/retailxbox.mst'; A,got=cached(base+'/'+w+'.wld',sib); res={}; tot=[]; parts(sib)
for j,o in enumerate(O):
	T='o_%s%d'%(tag,j); os.makedirs(T,exist_ok=True); os.makedirs('wl/'+T,exist_ok=True); shutil.copy('d7/'+w+'.aid',T); 
	if o=='base': shutil.copy(base+'/'+w+'.wld',T)
	else: write(base+'/'+w+'.wld',A,got,dict(x.split('=',1) for x in o.split()),T+'/'+w+'.wld')
	subprocess.run([W+'../w1/i11/lmtools.exe','walklists',R,T,'wl/'+T,w],capture_output=True); c=0
	for l in open('wl/%s/%s.tsv'%(T,w)):
		q=l.rstrip('\n').split('\t')
		if q[6] in '01': res.setdefault((int(q[1]),float(q[2]),q[3],int(q[4])),{})[j]=q[6]; c+=q[6]=='1'
	tot.append(c)
for j,o in enumerate(O): print(j,tot[j],o)
for k in sorted(res):
	v=[res[k].get(j,'-') for j in range(len(O))]
	if '0' in v: print('%d:%s %s %d'%k,' '.join(x if x!='1' else '+' for x in v))
