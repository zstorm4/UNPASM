#!/bin/bash
# pq.sh (pr.sh with the invert line) <build> <tag> <mesh> <cluster> [VAR=value...]: one list alone, 1 job, UNPASM_EVALPROF=1; prints the prof lines and the invert line
cd /d/unpasm-source/Output/meshwork/a8 || exit 1
b=$1; t=$2; m=$3; c=$4; shift 4
s=$(date +%s)
env UNPASM_ONLYCLUSTER=$c UNPASM_EVALPROF=1 UNPASM_INVDIAG=1 "$@" ./$b/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst p/x_$t --flat --jobs 1 $m > p/$t.out 2>&1
echo "$t ($m $c $*): $(( $(date +%s) - s )) s"; grep -a 'prof:' p/$t.out; grep -a 'invert:' p/$t.out | grep -a "cluster at ${c%%,*} " | tail -1 | sed 's/.*strips)://' | cut -c1-600
