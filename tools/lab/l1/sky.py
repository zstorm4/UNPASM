# sky.py <data in> <data out> [-nolamps]: the solved sky; -nolamps: every lamp line out
import sys,re
v={'horiz_red':155,'horiz_green':135,'horiz_blue':80,'zenith_red':207,'zenith_green':119,'zenith_blue':88}
o=[]
for l in open(sys.argv[1],encoding='latin1',newline=''):
    m=re.match(r'#! aid light_map_skylight_(\w+)=',l)
    if m and m.group(1) in v: l='#! aid light_map_skylight_%s=%d%s'%(m.group(1),v[m.group(1)],l[len(l.rstrip()):])
    if '-nolamps' in sys.argv and not l.startswith('#') and len(l.split())>12 and l.split()[1] in '01': continue
    o.append(l)
open(sys.argv[2],'w',encoding='latin1',newline='').write(''.join(o))
