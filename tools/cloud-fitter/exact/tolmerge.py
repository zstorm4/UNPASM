import sys
# tolmerge.py <tol> <new rows>: add texel limits; one that did not help is halved, and put on the far side of nought once it is tiny
B={}
for l in open(sys.argv[1]): a,x,y=l.split(); x,y=float(x),float(y); o=B.get(a,(-9,9)); B[a]=(max(o[0],x),min(o[1],y))
out=[]
for l in sys.stdin:
    a,x,y=l.split(); x,y=float(x),float(y); o=B.get(a,(-9,9))
    if x>-9 and o[0]>-9 and x<=o[0]*(.9 if o[0]<0 else 1.1)+1e-9: x=o[0]*.5 if o[0]<-.0008 else .0006 if o[0]<=.0004 else o[0]*2
    if y<9 and o[1]<9 and y>=o[1]*(.9 if o[1]>0 else 1.1)-1e-9: y=o[1]*.5 if o[1]>.0008 else -.0006 if o[1]>=-.0004 else o[1]*2
    out.append(f'{a} {x:.5f} {y:.5f}\n')
open(sys.argv[1],'a').write(''.join(out))
