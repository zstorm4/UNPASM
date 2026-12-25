# ustat.sh <build> <mesh>: the best walk of each list against the art's order (artorder)
cd /d/unpasm-source/Output/meshwork/a3; UNPASM_USEORDERTEST=2 UNPASM_RESUMEAPE='D:/unpasm-source/Output/meshwork/a3/artorder' $1/lmtools.exe meshes /d/unpasm-source/Original_Sources/retailxbox.mst tu2 --flat --jobs 1 --nocomboorder $2 > u5_$2.out 2>&1
py -I - u5_$2.out <<'P'
import re,sys
best=None;tot=[0,0,0];w={}
for l in open(sys.argv[1]):
	m=re.match(r'\s+walk (\d+): (\d+) of (\d+) faces elsewhere(.*)',l)
	if m:
		d=(int(m.group(2)),int(m.group(1)),int(m.group(3)),m.group(4)[:230])
		if best is None or d[0]<best[0]: best=d
	if 'useorder:' in l:
		f='FOUND' in l;tot[0]+=1;tot[1]+=f
		if not f and best: print(l.split('list at')[1][:24].strip(),'best walk %d: %d of %d%s'%(best[1],best[0],best[2],best[3]));tot[2]+=best[0]==0
		best=None
print('lists',tot[0],'found',tot[1],'walk exact but corners',tot[2])
P
