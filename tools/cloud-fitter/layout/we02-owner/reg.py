import sys; sys.path.insert(0,'/mnt/project-files/lm-task-inputs')
import score
fn,m,x0,x1,y0,y1=sys.argv[1],int(sys.argv[2]),*map(int,sys.argv[3:7])
na,nb,T,I,t=score.read(fn)
for name,k in (('retail',m),('ours',na+m)):
  w,h=T[k]; print(name,w,h)
  for c,cn in enumerate('RGB'):
    print(' ',cn,'   '+' '.join('%4d'%x for x in range(x0,x1)))
    for y in range(y0,y1):
      print('   %4d '%y+' '.join('%4d'%I[k][(y*w+x)*3+c] for x in range(x0,x1)))
