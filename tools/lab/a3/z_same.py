# do 00's and 01's files number segment 0's vertices alike?
import sys,struct
src=open('py/artdiff.py').read().replace('\nmain()\n','\n'); exec(src)
r=[]
for f in ('qa1_grdzzobby00/APE/grdzzobby00.ape','s0/APE/grdzzobby01.ape'):
    SZ=sizes(f); nm,sk,M,V,I=rd(f)[0]; r.append((nm,[v[:12] for v in V],[tuple(I[k:k+3]) for k in range(0,len(I),3)]))
print(r[0][0]==r[1][0],'verts at the same places',r[0][1]==r[1][1],'same triangles',sorted(tuple(sorted(t)) for t in r[0][2])==sorted(tuple(sorted(t)) for t in r[1][2]))
