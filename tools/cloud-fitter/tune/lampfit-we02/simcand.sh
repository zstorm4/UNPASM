#!/bin/bash
# simcand.sh <data file> <out.ld>: the fixed simulator (local-TGA masks, pasm edge links, shooter-side bounce trace) on every lamp of a data file
F=$1; O=$2; T=/home/user/work/we02/swarm/eastI/build/bin/lmtools
python3 - "$F" "$O.lights" <<'PY'
import sys
L=open(sys.argv[1]).read().split('\n'); out=[L[0]]+[l for l in L[1:] if l.strip() and not l.startswith('#')]
open(sys.argv[2],'w').write('\n'.join(out)+'\n')
PY
PASMRASTER=1 UNPASM_LOCAL=/home/user/pasm/PasmFolders/Local timeout 1500 $T lmbake /home/user/pasm/bakes/we02multi02/r42-b/mettlearms_xb.mst we02multi02 $O.lights -source /home/user/work/we02/r42/b/out/we02multi02.wld -samples 1000000 -vertsamples 1 -bounce -shooters -ldump $O -ldumponly > $O.log 2>&1
