#!/bin/bash
# iter.sh <prev round> <variant> <new tag> : ldump on that bake's master and a strength tuner pass from its file
set -e
P=$1; V=$2; N=$3; cd /home/user/work/we06/tune
python3 -c "
h=open('v10b.txt').readline(); L=open('/home/user/work/we06/$P/$V/store/we06multi06.txt').read().splitlines(True); L[0]=h; open('b$N.txt','w').write(''.join(L))"
python3 gen2.py b$N.txt pert$N.txt
T=/home/user/build/lmtools-tune/bin/Release/net8.0/lmtools; M=/home/user/pasm/bakes/we06multi06/$P-$V/mettlearms_xb.mst
PASMRASTER=1 UNPASM_LOCAL=- timeout 580 $T lmbake $M we06multi06 pert$N.txt -source /home/user/work/we06/$P/$V/out/we06multi06.wld -ldump ownpert$N.ld > ownpert$N.log 2>&1
