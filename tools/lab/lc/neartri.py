# neartri.py <sim dir> x y z r : list triangles (world walk, object casters) with a corner or box within r of the point
import sys
d=sys.argv[1]; P=list(map(float,sys.argv[2:5])); r=float(sys.argv[5])
def near(v): return all(min(v[k::3])-r<P[k]<max(v[k::3])+r for k in range(3))
for n,o in (('walk.csv',7),('objx.csv',2)):
	c={}
	for l in open(d+'/'+n).read().split('\n')[1:]:
		f=l.split(',')
		if len(f)<o+9: continue
		v=list(map(float,f[o:o+9]))
		if near(v): 
			if n[0]=='w': print(f[0],f[2],f[3],'fl',f[4],'two',f[5],[[round(x,2) for x in v[i:i+3]] for i in (0,3,6)])
			else: c.setdefault(f[1],[]).append(v)
	for k,v in c.items(): print(k,len(v),[[round(x,2) for x in v[0][i:i+3]] for i in (0,3,6)])
