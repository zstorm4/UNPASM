# merge.py <base folder> <from folder> <world> <out folder> <kinds>: these kinds' index records, and the vertices they use, taken from another folder's world (same vertex numbers; the index lists may stand elsewhere)
import sys,os,shutil; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,b,w,o,K=sys.argv[1:6]; A=wldsrc.load(a+'/'+w+'.wld')[0]; B=wldsrc.load(b+'/'+w+'.wld')[0]; f=bytearray(A.a); ia,ib=A.voff+188*A.nv,B.voff+188*B.nv; assert A.nv==B.nv; nv=0
for k in map(int,K.split(',')):
    m,n=A.mats[k],B.mats[k]; assert m.num==n.num,k
    f[ia+20*m.first:ia+20*(m.first+m.num)]=B.a[ib+20*n.first:ib+20*(n.first+n.num)]
    V=set(B.ix[n.first:n.first+n.num]); other={i for q,t in enumerate(A.mats) if q!=k for i in A.ix[t.first:t.first+t.num]}
    for j in V:
        x,y=A.voff+188*j,B.voff+188*j
        if A.a[x:x+188]!=B.a[y:y+188]: assert j not in other,('shared',j); f[x:x+188]=B.a[y:y+188]; nv+=1
os.makedirs(o,exist_ok=True); open(o+'/'+w+'.wld','wb').write(f); shutil.copy(a+'/'+w+'.aid',o) if os.path.exists(a+'/'+w+'.aid') else shutil.copy('d7/'+w+'.aid',o); print('kinds',K,'vertices',nv)
