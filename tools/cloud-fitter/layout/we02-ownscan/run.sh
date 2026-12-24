#!/bin/bash
# run.sh <tag> <r54-b|r56-d> <lights> [extra args]: sim ldump with ownQ's lmtools (PASMRASTER, -bounce, 1M samples)
T=/home/user/work/we02/swarm/ownQ/build/bin/Release/net8.0/lmtools
tag=$1; bake=$2; L=$3; shift 3
case $bake in r54-b) SRC=/home/user/work/we02/r54/b/out/we02multi02.wld;; r56-d) SRC=/home/user/work/we02/r56/d/out/we02multi02.wld;; *) SRC=$bake; bake=$BAKE;; esac
PASMRASTER=1 UNPASM_LOCAL=/home/user/pasm/PasmFolders/Local timeout 1500 $T lmbake /home/user/pasm/bakes/we02multi02/$bake/mettlearms_xb.mst we02multi02 $L -source $SRC -samples 1000000 -vertsamples 1 -bounce -shooters -ldump ld/$tag.ld -ldumponly "$@" > ld/$tag.log 2>&1
