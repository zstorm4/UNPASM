# pres.py <copy.lmv> <page> : blocks where the bake differs from retail, by the triangle that owns the texel: count, mean difference (retail - bake), triangle's place / material
import gzip,struct,sys,collections
import os; sys.path.insert(0,os.getcwd())
b=gzip.open(sys.argv[1]).read(); m,na,nb,nt=struct.unpack_from('<4I',b,0); o=16; I=[]
for i in range(na+nb):
    w,h=struct.unpack_from('<2H',b,o); o+=4; I.append((w,h,o)); o+=w*h*3
pg=int(sys.argv[2]); os.chdir('sky1'); from lmap import *
A=collections.defaultdict(lambda:[0,0,[0,0,0],0,0,0]); lbs=set(); tot=0; un=0
for l in open('raw_ns.csv'):
    q=l.split(',',4)
    if q[0]=='lb' or int(q[0])-na!=pg: continue
    x,y=int(q[1]),int(q[2]); i=(y*I[pg][0]+x)*3; r=b[I[pg][2]+i:I[pg][2]+i+3]; s=b[I[na+pg][2]+i:I[na+pg][2]+i+3]; a=A[int(q[3])]; a[0]+=1; tot+=1
    if r!=s:
        un+=1; a[1]+=1
        for c in range(3): a[2][c]+=r[c]-s[c]
    a[3]+=r[1]; a[4]+=s[1]; a[5]=max(a[5],abs(r[1]-s[1]))
print('page',pg,I[pg][:2],'texels',tot,'unlike',un,'triangles',len(A))
for t,a in sorted(A.items(),key=lambda k:-k[1][1])[:int(sys.argv[3]) if len(sys.argv)>3 else 30]:
    s,c,n,k=info(t); ce=[sum(p[i] for p in c)/3 for i in range(3)]
    print('unlike %5d of %5d  diff %+.1f %+.1f %+.1f max %d retail G %.0f bake %.0f | '%(a[1],a[0],*[v/max(1,a[1]) for v in a[2]],a[5],a[3]/a[0],a[4]/a[0]),s,'at (%.0f %.0f %.0f) n (%.2f %.2f %.2f)'%(*ce,*n[0]))
