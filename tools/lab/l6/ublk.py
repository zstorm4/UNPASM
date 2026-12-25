# ublk.py <x.lmv> <any res csv> [cell]: blocks unlike retail by surface area
import sys,csv,collections; from lib6 import *
na,nb,W,H,I=lmv(sys.argv[1]); cell=float(sys.argv[3]) if len(sys.argv)>3 else 60; A={}
for r in csv.DictReader(open(sys.argv[2])):
    if r['map']!='-1': A[(int(r['map']),int(r['x']),int(r['y']))]=r
T=collections.Counter(); U=collections.Counter(); D=collections.defaultdict(lambda:[0,0,0,0]); tot=0
for m in range(nb):
    w,h=W[m],H[m]; a,b=I[m],I[na+m]
    for by in range(0,h,4):
        for bx in range(0,w,4):
            c=[(x,y) for y in range(by,by+4) for x in range(bx,bx+4) if (m,x,y) in A]; un=any(a[(y*w+x)*3+k]!=b[(y*w+x)*3+k] for y in range(by,by+4) for x in range(bx,bx+4) for k in range(3)); tot+=un
            if not c: T['margin']+=1; U['margin']+=un; continue
            r=A[(m,)+c[len(c)//2]]; n=[float(r[k]) for k in('nx','ny','nz')]; i=max(range(3),key=lambda i:abs(n[i])); k=('xyz'[i]+('+' if n[i]>0 else '-'),)+tuple(int(float(r['p'+q])//cell*cell) for q in 'xyz'); T[k]+=1; U[k]+=un
            for x,y in c:
                j=(y*w+x)*3; d=D[k]; d[0]+=1
                for q in range(3): d[1+q]+=b[j+q]-a[j+q]
print('unlike',tot)
for k,u in U.most_common(46): d=D[k]; print('%4d of %4d %s'%(u,T[k],k), 'mean %+.2f/%+.2f/%+.2f'%tuple(d[1+q]/max(1,d[0]) for q in range(3)) if k!='margin' else '')
