# tags.py <base folder/world .wld> <siblings> <kind>: each triangle's object (c = copy) and number, in the order it stands
import sys,os,runpy
b,s,k=sys.argv[1:4]; sys.argv=['x',b,s,'-','-','NUL','60']; os.environ['KINDS']=''
g=runpy.run_path('D:/unpasm-source/Output/meshwork/w4n/py/sibput3.py'); k=int(k); out=[]
for x in g['tris'](b):
	if x[2]!=k: continue
	f=g['find'](x[0],x[4]); c=g['CL'].get((k,x[3]))
	t=('%d'%g['SB'][f[0][0]][1],f[0][0],f[0][1]) if f else ('c%d'%c[0],c[1],c[2]) if c else ('?',0,0)
	if out and out[-1][0]==t[0] and t[0]!='?' and out[-1][2]+1==t[1] and not t[2]: out[-1][2]=t[1]
	elif out and t[0]=='?' and out[-1][0]=='?': out[-1][2]+=1
	else: out.append([t[0],t[1],t[1],t[2]])
print(' '.join('%s:%d-%d%s'%(o[0],o[1],o[2],'r%d'%o[3] if o[3] else '') for o in out))
