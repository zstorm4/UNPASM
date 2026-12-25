#!/bin/bash
# plain4.sh <build>: the four rratad meshes by a plain whole-mesh run, one after another, 1 job; a line each in plain_<build>.txt
cd /d/unpasm-source/Output/meshwork/a2c || exit 1
b=$1
for n in grdrratad01 gowrratad00 grmrratad01 grmrratad00; do s=$(date +%s)
$b/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst pl_${b}_$n --flat --jobs 1 $n > pl_${b}_$n.out 2>&1; x=$?
c="another file than best1289"; cmp -s pl_${b}_$n/APE/$n.ape ../best1289/$n.ape && c="same file as best1289"
echo "$n $(( $(date +%s) - s ))s exit $x; $c; $(grep -a 'triangle order for NvTriStrip' pl_${b}_$n.out | cut -c1-110); $($b/lmtools.exe sphemu pl_${b}_$n/APE ../ret_raw $n | tail -1 | cut -c1-60)" >> plain_$b.txt
done; echo END >> plain_$b.txt
