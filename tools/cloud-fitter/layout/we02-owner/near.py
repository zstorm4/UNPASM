import sys; sys.path.insert(0,'/mnt/project-files/lm-task-inputs')
import score
fn=sys.argv[1]; m=int(sys.argv[2]); x0,x1,y0,y1=map(float,sys.argv[3:7])
R=score.rows(fn)
for r in R:
  if r[1]!=m: continue
  u=r[7][0::2]; v=r[7][1::2]
  if max(u)<x0 or min(u)>x1 or max(v)<y0 or min(v)>y1: continue
  g=r[6]; print(r[0], '%+.0f'%r[5], 'sq%.0f'%sum(r[4]), 'n',tuple(round(x,2) for x in g[:3]), [tuple(round(x,2) for x in g[3+3*j:6+3*j]) for j in range(3)], r[7])
