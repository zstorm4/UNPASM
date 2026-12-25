# mkdata.py <lamps.txt> <out data file> : live data file with only its lights and sky changed
import sys
SK=dict(horiz_red=196,horiz_green=164,horiz_blue=96,zenith_red=149,zenith_green=145,zenith_blue=223,intens=1)
nl='\n'; t=open('live.txt',encoding='latin1',newline='').read(); o=[]
for l in t.split('\n'):
    l=l.rstrip('\r')
    if l.startswith('#! aid light_map_skylight_'):
        k=l.split('skylight_')[1].split('=')[0]
        if k in SK: l=l.split('=')[0]+'='+str(SK[k])
    elif l and not l.startswith('#') and not l.startswith('lmambient'): continue
    o.append(l)
while o and o[-1]=='': o.pop()
for l in open(sys.argv[1]):
    l=l.strip()
    if not l or l[0]=='#': continue
    f=l.split(' ')
    if f[1]=='2': f[0]='moonlm'
    if f[1] in '12' and len(f)>13: f=f[:13]
    o.append(' '.join(f))
open(sys.argv[2],'w',encoding='latin1',newline='').write(nl.join(o)+nl)
