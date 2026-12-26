import sys; sys.path.insert(0,'/home/user/work/we02/swarm/map1P/s'); from post import *
raw=load_ld(sys.argv[1]); T={k:texel(v[0]) for k,v in raw.items()}; P=post(T)
na,nb,Tw,I,t=score.read('/home/user/pasm/bakes/we02multi02/r54-b/we02multi02.lmv'); k=na+1; w=Tw[k][0]
import math
d=[];
for (x,y),p in P.items():
    if 580<=x<660 and 515<=y<555:
        q=[I[k][(y*w+x)*3+c] for c in range(3)]; d.append(sum((p[c]-q[c])**2 for c in range(3))/3)
print('rms sim-post vs pasm in window: %.2f over %d'%(math.sqrt(sum(d)/len(d)),len(d)))
for c,cn in enumerate('RGB'[:1]):
  for y in range(526,538):
    print(y,' '.join('%3d'%P[(x,y)][c] for x in range(612,634)))
