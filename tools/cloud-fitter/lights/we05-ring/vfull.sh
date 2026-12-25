#!/bin/bash
# vfull.sh <lights>: vertex-lit (vert.csv, 2011 corners) and placed-object (objn.csv, 3733 corners) colours vs retail: corners off, uncapped sum, mean per corner-channel, capped sum
cd /home/user/work/we05m/agentD/sim
for c in vert:2011 objn:3733; do n=${c%%:*}; N=${c##*:}; ./vres ../scene.bin $1 ${VAID:-../base/we05multi05.aid} ../ret $n.csv 9000 | python3 -c "
import sys,re
s=0;k=0;cs=0
for l in sys.stdin:
    m=re.search(r'ours +(\d+) +(\d+) +(\d+) retail +(\d+) +(\d+) +(\d+)',l)
    if not m: continue
    v=list(map(int,m.groups())); d=sum(abs(v[i]-v[i+3]) for i in range(3)); k+=1; s+=d; cs+=min(d,30)
print('$n off %d sum %d mean %.3f capped %d'%(k,s,s/($N*3),cs))"; done
