# part.py: orders between x/ident (sum right) and x/_tY (charts right): the 17 items' run cut at each place; walkjoin's chart cost of each, and the averages where it is 0
import subprocess,os,sys,struct; os.chdir('D:/unpasm-source/Output/meshwork/w3m'); R='D:/unpasm-source/Original_Sources/retailxbox.mst'
L=[int(l.split()[0]) for l in open('x/_tY')]; n=len(L); I=list(range(n)); B=list(range(1178,1195)); pos={z:i for i,z in enumerate(L)}
def cand(S):
	# items of S stand as in the laying (before the same items), the others as they are
	o=[z for z in I if z not in S]
	for z in sorted(S):
		# before the first item (not in B) that follows it in the laying
		nx=next(y for y in L[pos[z]+1:] if y not in B); o.insert(o.index(nx),z)
	return o
def cost(o):
	open('x/pt.o','w').write('\n'.join('%d 0'%z for z in o)+'\n'); subprocess.run(['py','-I','py/putord.py','Y_hitB_0_0','we09multi09','0','x/pt.o','PT'],check=True)
	t=subprocess.run(['./y36/lmtools.exe','walkjoin',R,'PT','data','x/wj','we09multi09','0','-all','-links','-charts','-order','x/pt.l'],capture_output=True,text=True).stdout
	return next(l for l in t.splitlines() if 'items in them' in l).split('cost ')[1].strip()
for name,S in [('prefix%d'%k,set(B[:k])) for k in map(int,sys.argv[1].split(','))]:
	c=cost(cand(S)); print(name,c,end=' ',flush=True)
	if c.startswith('0:'): print(subprocess.run(['bash','work/offs.sh','PT'],capture_output=True,text=True).stdout.replace('\n',' '),flush=True); os.makedirs('PT_'+name,exist_ok=True); __import__('shutil').copy('PT/we09multi09.wld','PT_'+name)
	else: print(flush=True)
