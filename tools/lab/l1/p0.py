import gzip,struct,sys
def pg(fn,k,side):
    b=gzip.open(fn).read(); m,na,nb,nt=struct.unpack_from('<4I',b,0); o=16
    for i in range(na+nb):
        w,h=struct.unpack_from('<2H',b,o); o+=4
        if i==k+(na if side else 0): return w,h,b[o:o+w*h*3]
        o+=w*h*3
k=int(sys.argv[2]); w,h,R=pg(sys.argv[1],k,0); _,_,B=pg(sys.argv[1],k,1); step=int(sys.argv[3])
P={}
for l in open('sky1/raw_ns.csv'):
    q=l.split(',',4)
    if q[0]!='lb' and int(q[0])-21==k: P[(int(q[1]),int(q[2]))]=int(q[3])
C={}
for (x,y) in P:
    i=(y*w+x)*3; d=[R[i+c]-B[i+c] for c in range(3)]
    if any(d): C.setdefault((x//step,y//step),[]).append((d,[R[i+c] for c in range(3)]))
for (a,b),v in sorted(C.items(),key=lambda z:(z[0][1],z[0][0])): print('(%3d %3d) %3d texels  r-b %+.1f %+.1f %+.1f of %.0f/%.0f/%.0f'%(a*step,b*step,len(v),*[sum(d[0][c] for d in v)/len(v) for c in range(3)],*[sum(d[1][c] for d in v)/len(v) for c in range(3)]))
