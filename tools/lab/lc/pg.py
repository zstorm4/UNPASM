# pg.py <world> <page> x0 y0 x1 y1 : lit triangles of retail's page whose chart touches the texel box: uv in texels, corners, normal
import sys,glob; sys.path.insert(0,'D:/UNPASM/duet'); import score
w,p=sys.argv[1],int(sys.argv[2]); x0,y0,x1,y1=map(float,sys.argv[3:7]); na,nb,S,I,T=score.read(glob.glob('sc/live/%s/lmv/*.lmv'%w)[0]); W,H=S[p]; print(W,H)
for i,(a,_,g,ua,ub) in enumerate(T):
	if a!=p: continue
	us=[ua[z]*W for z in (0,2,4)]; vs=[ua[z]*H for z in (1,3,5)]
	if max(us)<x0 or min(us)>x1 or max(vs)<y0 or min(vs)>y1: continue
	print(i,[(round(u,2),round(v,2)) for u,v in zip(us,vs)],[tuple(round(z,2) for z in g[3+3*j:6+3*j]) for j in range(3)],tuple(round(z,2) for z in g[:3]))
