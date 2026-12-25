import sys,geocmp
o,T=geocmp.rd(sys.argv[1]); c=list(map(float,sys.argv[2:5])); r=float(sys.argv[5])
for i,x in enumerate(o):
	d=sum((a-b)**2 for a,b in zip(x[2][9:],c))**.5
	if d<r: print(i,x[0],'fl %x'%x[1],[round(v,2) for v in x[2][9:]],'d %.1f'%d,x[5][:80])
