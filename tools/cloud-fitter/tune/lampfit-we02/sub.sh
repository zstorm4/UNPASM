#!/bin/bash
# sub.sh <data file> <names,..> <out.ld> : sim bake of only the named lamps from a data file (1M samples, pasm texels)
F=$1; N=$2; O=$3; T=/home/user/build/lmtools-tune/bin/Release/net8.0/lmtools
python3 - "$F" "$N" "$O.lights" <<'PY'
import sys
f,n,o=sys.argv[1],set(sys.argv[2].split(',')),sys.argv[3]
L=open(f).read().split('\n'); out=[L[0]]+[l for l in L if l.split(' ')[0] in n and not l.startswith('#')]
open(o,'w').write('\n'.join(out)+'\n')
PY
PASMRASTER=1 UNPASM_LOCAL=- timeout 1500 $T lmbake /home/user/pasm/bakes/we02multi02/r40-b/mettlearms_xb.mst we02multi02 $O.lights -source /home/user/work/we02/r40/b/out/we02multi02.wld -ldump $O -vertsamples 1 -samples 1000000 > $O.log 2>&1
