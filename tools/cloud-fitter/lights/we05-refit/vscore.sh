#!/bin/bash
# vscore.sh <lights>: vertex-lit and placed-object colours vs retail: equal, within 2, sum of differences capped at 30 per corner
cd /home/user/work/we05m/agentB/sim
for c in vert objn; do ./vres ../scene.bin $1 ../base/we05multi05.aid ../ret $c.csv 5000 | python3 -c "
import sys,re
eq=w2=0;s=0;n=0
for l in sys.stdin:
    m=re.search(r'ours +(\d+) +(\d+) +(\d+) retail +(\d+) +(\d+) +(\d+)',l)
    if not m: continue
    v=list(map(int,m.groups())); d=sum(abs(v[i]-v[i+3]) for i in range(3)); n+=1; eq+=d==0; w2+=d<=2; s+=min(d,30)
print('$c n',n,'equal',eq,'within2',w2,'capped sum',s)"; done
