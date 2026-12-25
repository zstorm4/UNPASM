# joinch.py <full dump> <out> <vol> <u,v> <u,v>: two of retail's charts that hidden triangles join, made one
import sys
L=open(sys.argv[1]).read().split('\n'); v,a,b=sys.argv[3:6]; o=[]; on=False; n=0; ci={}; 
for i,l in enumerate(L):
    f=l.split('\t')
    if f[0]=='vol': on=f[1]==v; n=0
    if on and f[0]=='c': ci[n]=i; n+=1
    if on and f[0]=='c' and f[1]+','+f[2]==a: A=n-1
    if on and f[0]=='c' and f[1]+','+f[2]==b: B=n-1
x=[int(z) for z in L[ci[A]].split('\t')[1:]]; y=[int(z) for z in L[ci[B]].split('\t')[1:]]; u=min(x[0],y[0]); t=min(x[1],y[1]); m=[u,t,max(x[0]+x[2],y[0]+y[2])-u,max(x[1]+x[3],y[1]+y[3])-t,x[4]+y[4]]; print('one chart',m)
L[ci[A]]='c\t'+'\t'.join(map(str,m)); L[ci[B]]='c\t0\t0\t0\t0\t0'; on=False
for i,l in enumerate(L):
    f=l.split('\t')
    if f[0]=='vol': on=f[1]==v
    if on and f[0]=='t' and f[5]==str(B): f[5]=str(A); L[i]='\t'.join(f)
open(sys.argv[2],'w').write('\n'.join(L))
