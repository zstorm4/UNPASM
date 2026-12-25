import sys,csv,collections; from lib6 import *
na,nb,W,H,I=lmv(sys.argv[1]); T=float(sys.argv[3]) if len(sys.argv)>3 else 7; C=[]
for r in csv.DictReader(open(sys.argv[2])):
    if r['map']=='-1': continue
    m,x,y=int(r['map']),int(r['x']),int(r['y']); k=(y*W[m]+x)*3; d=[I[na+m][k+c]-I[m][k+c] for c in range(3)]
    if max(map(abs,d))>T: C.append((tuple(float(r[c]) for c in('px','py','pz')),(float(r['nx']),float(r['ny']),float(r['nz'])),tuple(I[m][k:k+3]),tuple(I[na+m][k:k+3]),m,x,y))
print(len(C)); used=[0]*len(C); G=[]
for i,a in enumerate(C):
    if used[i]: continue
    q=[i]; used[i]=1
    for j in q:
        for k2,b in enumerate(C):
            if not used[k2] and sum((C[j][0][t]-b[0][t])**2 for t in range(3))<15**2 and sum(C[j][1][t]*b[1][t] for t in range(3))>.7: used[k2]=1; q.append(k2)
    G.append(q)
G.sort(key=lambda q:-sum(sum((C[i][2][c]-C[i][3][c])**2 for c in range(3)) for i in q))
for q in G[:32]:
    e=sum(sum((C[i][2][c]-C[i][3][c])**2 for c in range(3)) for i in q); p=[sum(C[i][0][t] for i in q)/len(q) for t in range(3)]; md=[sum(C[i][3][c]-C[i][2][c] for i in q)/len(q) for c in range(3)]; w=max(q,key=lambda i:sum((C[i][2][c]-C[i][3][c])**2 for c in range(3)))
    print('%6d n %d at %.0f %.0f %.0f n %.1f/%.1f/%.1f mean ours-retail %+.0f/%+.0f/%+.0f worst retail %s ours %s P %s'%((e,len(q))+tuple(p)+C[q[0]][1]+tuple(md)+(C[w][2],C[w][3],C[w][0])))
