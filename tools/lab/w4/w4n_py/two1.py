# two1.py <folder> <world> <kind> : for a two-sided kind, each list as walklists has it: position in retail's list -> item + side, and wrong lists' asked order
import sys,re,subprocess,struct,math,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
d,w,k=sys.argv[1],sys.argv[2],int(sys.argv[3]); R='D:/unpasm-source/Original_Sources/retailxbox.mst'
log=subprocess.run(['../w1/i11/lmtools.exe','walklists',R,d,'wl/'+d,w,'-wld','-v'],capture_output=True,text=True).stdout
A=wldsrc.load(d+'/'+w+'.wld')[0]; m=A.mats[k]; tex=m.raw[8:24]
F=lambda s,ix:[struct.unpack('<3f',s.pos[j]) for j in ix]; T=[F(A,A.ix[m.first+3*n:m.first+3*n+3]) for n in range(m.num//3)]
for n,t in enumerate(T): print(n,A.ix[m.first+3*n:m.first+3*n+3],' '.join('(%.2f,%.2f,%.2f)'%p for p in t))
subprocess.run(['cp',d+'/'+w+'.aid','wl/'+d]); subprocess.run(['D:/unpasm-source/Output/meshwork/w4n/b7/lmtools.exe','lmjoint',R,'wl/'+d,w,'-listof','x/lo1.txt'],capture_output=True); P=wldsrc.load('wl/'+d+'/'+w+'.wld')
L=collections.defaultdict(list)
for l in open('x/lo1.txt'): s,mi,i,key=l.split(); L[key].append((int(s),int(mi),int(i)))
for key,E in L.items():
	s=P[E[0][0]]; q=s.mats[E[0][1]]
	if q.raw[8:24]!=tex: continue
	o=[]
	for si,mi,i in E:
		t=F(s,P[si].ix[P[si].mats[mi].first+3*i:P[si].mats[mi].first+3*i+3]); h=[n for n in range(len(T)) if sorted(T[n])==sorted(t)]; o.append('%d(%s)'%(i,'/'.join(map(str,h))))
	print('list',key,len(E),' '.join(o))
print('\n'.join(l for l in log.splitlines() if 'two-sided' in l and tex.split(b'\0')[0].decode() in l))
