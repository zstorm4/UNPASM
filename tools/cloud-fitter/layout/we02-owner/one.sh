#!/bin/bash
# one.sh <lights line file> <out.ld>: direct light of the given lamp lines alone (no bounce), r54-b master, -ldump
F=$1; O=$2; T=/home/user/build/lmtools-main/bin/Release/net8.0/lmtools
( head -1 /home/user/work/we02/swarm/map1P/s/cur.lights; cat $F ) > $O.lights
PASMRASTER=1 UNPASM_LOCAL=/home/user/pasm/PasmFolders/Local timeout 900 $T lmbake /home/user/pasm/bakes/we02multi02/r54-b/mettlearms_xb.mst we02multi02 $O.lights -source /home/user/work/we02/r54/b/out/we02multi02.wld -samples 1000000 -vertsamples 1 -ldump $O -ldumponly > $O.log 2>&1
