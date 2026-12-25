# cells.py <res.csv> [cell]: where the model is off: loss by cell of the world, signed mean (model - retail) of the texels out of tolerance, the direction they face
import sys,collections
C=collections.defaultdict(lambda:[0,0,0.0,[0,0,0],[0,0,0],[0,0,0]]); s=float(sys.argv[2]) if len(sys.argv)>2 else 25
f=open(sys.argv[1]); next(f); T=0
for l in f:
    p=l.split(','); L=float(p[15]); 
    c=C[tuple(int(float(p[3+i])//s) for i in range(3))]; c[0]+=1; T+=L
    if L>0:
        c[1]+=1; c[2]+=L
        for i in range(3): c[3][i]+=int(p[9+i])-int(p[12+i]); c[4][i]+=float(p[6+i]); c[5][i]+=float(p[3+i])
print('loss',round(T))
for k,c in sorted(C.items(),key=lambda x:-x[1][2])[:int(sys.argv[3]) if len(sys.argv)>3 else 40]:
    n=max(1,c[1]); print('at (%4.0f %4.0f %4.0f) loss %6.0f (%.1f%%) texels %5d of %5d  model-retail %+6.1f %+6.1f %+6.1f  facing (%+.1f %+.1f %+.1f)'%(*[v/n for v in c[5]],c[2],100*c[2]/T,c[1],c[0],*[v/n for v in c[3]],*[v/n for v in c[4]]))
