# wm.py <seam output> <data dir> <tag>: wishes and must pairs (seams that are right now, and the collision pairs) in source numbers -> ord/wish_<tag>.txt, ord/must_<tag>.txt
import sys,subprocess,json; sf,dd,tag=sys.argv[1:4]; sys.argv=['x']; sys.path.insert(0,'ord'); from ordr import *
L=open(sf).read().split('\n'); R={}
for k in ('seam','keep'):
    open('w/_%s.txt'%k,'w').write(''.join(l+'\n' for l in L if l.startswith(k))); subprocess.run(['py','ord/smap.py','w/_%s.txt'%k,'w/tris.txt',dd],stdout=subprocess.DEVNULL,check=True); R[k]=json.load(open('ord/pairs.json'))
W={};K={}
for g,x,y,k,a,b in R['seam']:
    if x and y and x[0]!=y[0]: W[(y[0],x[0])]=W.get((y[0],x[0]),0)+g
for g,x,y,k,a,b in R['keep']:
    if x and y and x[0]!=y[0]: K[(x[0],y[0])]=K.get((x[0],y[0]),0)-g
for (v,u),g in list(W.items()):
    if (u,v) in K: h=K.pop((u,v)); W[(v,u)]=g-h; print('both ways',v,u,g,h)
W={k:g for k,g in W.items() if g>0}; bad=[k for k in K if k[0]>k[1]]; print('wishes',len(W),sum(W.values()),'keeps',len(K),'against the order',len(bad)); nm=sum(1 for g,x,y,*_ in R['seam']+R['keep'] if not x or not y); print('without a source',nm)
p=pos(order(dd+'/we14multi14.txt')); H=[(p[a],p[b]) for a,b in HARD]; H=[h for h in H if h[0]<h[1]]
open('ord/wish_%s.txt'%tag,'w').write(''.join('%d %d %d\n'%(v,u,g) for (v,u),g in sorted(W.items(),key=lambda q:-q[1]))); open('ord/must_%s.txt'%tag,'w').write(''.join('%d %d\n'%h for h in H+[k for k in K if k[0]<k[1]]))
