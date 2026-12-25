#!/bin/bash
# samp.sh <build> <tag> [VAR=value...]: a2\sample.txt's right meshes extracted with the real search, 1 job; then compared with o24\APE
cd /d/unpasm-source/Output/meshwork/a8 || exit 1
b=$1; t=$2; shift 2
mapfile -t N < <(tr -d '\r' < ../a2/sample.txt; echo)
s=$(date +%s)
env "$@" ./$b/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst p/x_$t --flat --jobs 1 ${N[@]} > p/$t.out 2>&1
echo "$t: $(( $(date +%s) - s )) s" > p/$t.log
n=0; d=0
for f in $(find p/x_$t -name '*.ape'); do n=$((n+1)); cmp -s $f ../o24/APE/$(basename $f) || { d=$((d+1)); echo "differs: $f" >> p/$t.log; }; done
echo "$n files, $d differ from o24" >> p/$t.log
