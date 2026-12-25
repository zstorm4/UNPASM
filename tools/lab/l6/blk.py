# blk.py <x.lmv of the bake> <sim residual csv> <lampless csv> : 4x4 blocks unlike retail, by how much lamp light reaches them
import sys,csv,collections; from lib6 import *
na,nb,W,H,I=lmv(sys.argv[1]); A={}
for r in csv.DictReader(open(sys.argv[2])):
    if r['map']!='-1': A[(int(r['map']),int(r['x']),int(r['y']))]=r
B={(int(r['map']),int(r['x']),int(r['y'])):r for r in csv.DictReader(open(sys.argv[3])) if r['map']!='-1'}
C=collections.Counter(); D=collections.Counter(); ex=[]
for m in range(nb):
    w,h=W[m],H[m]; a,b=I[m],I[na+m]
    for by in range(0,h,4):
        for bx in range(0,w,4):
            px=[(x,y) for y in range(by,by+4) for x in range(bx,bx+4)]; cov=[p for p in px if (m,)+p in A]
            un=any(a[(y*w+x)*3+c]!=b[(y*w+x)*3+c] for x,y in px for c in range(3))
            nbh=[(m,x,y) for y in range(by-1,by+5) for x in range(bx-1,bx+5) if (m,x,y) in A]
            if not nbh: k='uncovered'
            else:
                lamp=max(max(int(A[q]['o'+c])-int(B[q]['o'+c]) for c in 'RGB') for q in nbh); lit=max(int(B[q]['oG']) for q in nbh)
                k='dark, no lamp' if lamp==0 and lit<=20 else 'sky/sun only' if lamp==0 else 'lamp 1-4' if lamp<5 else 'lamp 5-20' if lamp<=20 else 'lamp >20'
            C[k]+=1; D[k]+=un
            if un and k in('sky/sun only','dark, no lamp') and cov: ex.append((m,bx,by,cov))
for k in C: print('%-15s blocks %5d unlike %5d (%.1f%%)'%(k,C[k],D[k],100*D[k]/C[k]))
print(len(ex))
for m,bx,by,cov in ex[::max(1,len(ex)//30)]:
    w=W[m]; x,y=cov[len(cov)//2]; r=A[(m,x,y)]; k=(y*w+x)*3; print(m,bx,by,'P',r['px'],r['py'],r['pz'],'n',r['nx'],r['ny'],r['nz'],'retail',tuple(I[m][k:k+3]),'pasm',tuple(I[na+m][k:k+3]),'sim',r['oR'],r['oG'],r['oB'])
