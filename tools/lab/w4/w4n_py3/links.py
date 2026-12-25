# links.py <world> <folder> <sib|-> <out folder> [kinds|*] [walkjoin options]: walkjoin -links over every kind, the orders put into the whole world
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w4n/py3'); from ord import *
import subprocess,re,shutil,concurrent.futures as cf
R='D:/unpasm-source/Original_Sources/retailxbox.mst'
w,d,sib,out,ks=sys.argv[1:6]; opt=sys.argv[6:]; os.chdir(W); s=wldsrc.load(d+'/'+w+'.wld')[0]; f=bytearray(open(d+'/'+w+'.wld','rb').read()); base=s.voff+188*s.nv
fr=[]
if sib!='-': fr=['-free','x/free.'+d.replace('/','_')]; subprocess.run([sys.executable,'-I','py/free.py',w,d,sib,fr[1]]+([os.environ['KEEP']] if 'KEEP' in os.environ else []))
os.makedirs('x/lk_'+out,exist_ok=True)
def one(k):
	o='x/lk_%s/%s.%d'%(out,w,k); 
	if os.path.exists(o): os.remove(o)
	a=subprocess.run([W+(os.environ.get('BLD','y1'))+'/lmtools.exe','walkjoin',R,d,'data','x/wj',w,str(k),'-links','-order',o]+(fr or ['-all'])+opt,capture_output=True,text=True).stdout; return k,a,o
tot=[0,0]
KS=range(len(s.mats)) if ks=='*' else [int(k) for k in ks.split(',')]
with cf.ThreadPoolExecutor(int(os.environ.get('J','2'))) as ex:
	for k,a,o in ex.map(one,[k for k in KS if s.mats[k].num]):
		t=s.mats[k]; L=[l for l in a.splitlines()]; c=[l.strip()[:190] for l in L if ' lists, ' in l or 'links' in l or 'not asked' in l or l.startswith('  cost') or 'item' in l[:7]]
		m=[re.search(r'cost (\d+)',l) for l in L]; m=[int(x[1]) for x in m if x]; 
		ls=re.search(r'(\d+) lists, (\d+) items.*, (\d+) not.*cost (\d+)',a); lk=re.search(r'(\d+) links, (\d+) against',a)
		print(k,t.raw[8:24].split(b'\0')[0].decode(),t.num//3,'lists %s items %s free %s cost %s'%ls.groups() if ls else a[-200:],'links %s against %s'%lk.groups() if lk else '','->',m[-1] if m else '', re.search(r'  cost \d+: (.*); right',a)[1][:150] if '; right' in a else '','not asked %d'%a.count('not asked') if 'not asked' in a else '',flush=True)
		if os.path.exists(o):
			q=[[int(z) for z in l.split()] for l in open(o)]; slots=sorted(z[0] for z in q); ix={z:s.ix[t.first+3*z:t.first+3*z+3] for z in slots}
			mv=sum(a!=b[0] for a,b in zip(slots,q)); tot[0]+=mv
			for z,(i,r) in zip(slots,q):
				v=ix[i]; r=max(r,0); v=v[r:]+v[:r]
				for c in range(3): struct.pack_into('<I',f,base+20*(t.first+3*z+c),v[c])
os.makedirs(out,exist_ok=True); open(out+'/'+w+'.wld','wb').write(f); shutil.copy('d7/'+w+'.aid',out)
