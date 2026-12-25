# intro.py <folder> <list> <vertex from> <to>: which item brings each vertex in, now, and which could (we14 te14_rock04)
import subprocess,os,sys; os.chdir('D:/unpasm-source/Output/meshwork/w3m'); d,key,a,b=sys.argv[1:5]
subprocess.run([os.getcwd()+'/y34/lmtools.exe','walkjoin','D:/unpasm-source/Original_Sources/retailxbox.mst',d,'data','x/wj','we14multi14','55','-all','-links','-charts','-show','x/in.txt','-order','x/_t'],capture_output=True,env=dict(os.environ,W3_IDX='1')); on=False
for l in open('x/in.txt'):
	q=l.rstrip('\n').split('\t')
	if q[0]=='L': on=q[1]==key
	elif on and q[0]=='ix' and not q[1].startswith('lo'): F=[(int(x.split(':')[0]),tuple(map(int,x.split(':')[1].split(',')))) for x in q[1].split()]
for u in range(int(a),int(b)+1): L=[z for z,f in F if u in f]; print(u,'by',L[0] if L else '-','in',L)
