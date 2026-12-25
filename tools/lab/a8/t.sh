#!/bin/bash
# t.sh <build> <tag> <mesh> <cluster> [VAR=value...]: one list alone on an a8 build, INVDIAG=1, 1 job; prints its invert line
cd /d/unpasm-source/Output/meshwork/a8 || exit 1
b=$1; t=$2; m=$3; c=$4; shift 4
mkdir -p t; s=$(date +%s)
env UNPASM_ONLYCLUSTER=$c UNPASM_INVDIAG=1 "$@" ./$b/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst t/x_$t --flat --jobs 1 $m > t/$t.out 2>&1
echo "$t ($m $c $*): $(( $(date +%s) - s )) s"; grep -a 'invert:' t/$t.out | grep -a "cluster at ${c%%,*} " | tail -1 | sed 's/.*strips)://' | cut -c1-700
