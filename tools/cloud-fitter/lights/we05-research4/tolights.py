# data file -> lights file for lmbake: header with the .aid sky (0-1 units), then the light lines as they are
import sys
src,dst=sys.argv[1],sys.argv[2]
aid={}
lines=open(src,encoding='latin-1').read().split('\n')
world=lines[0].split()[1].rstrip(':')
for ln in lines:
    if ln.startswith('#! aid light_map_skylight_'):
        k,v=ln[len('#! aid light_map_skylight_'):].split('=');aid[k]=float(v)
out=[]
if aid.get('detail',0)>=1:
    g=lambda k,d: aid.get(k,d)
    h=[g('horiz_red',127.5)/255,g('horiz_green',63.75)/255,g('horiz_blue',0)/255]
    z=[g('zenith_red',25.5)/255,g('zenith_green',25.5)/255,g('zenith_blue',127.5)/255]
    I=g('intens',1.0)
    h=[x*I for x in h]; z=[x*I for x in z]
    out.append('# %s: floor 0/0/0; sky h %s z %s'%(world,'/'.join('%.9g'%x for x in h),'/'.join('%.9g'%x for x in z)))
else:
    out.append('# %s: floor 0/0/0; sky h 0/0/0 z 0/0/0'%world)
for ln in lines[1:]:
    if ln and not ln.startswith('#'): out.append(ln)
open(dst,'w').write('\n'.join(out)+'\n')
