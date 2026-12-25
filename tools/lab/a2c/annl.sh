#!/bin/bash
# annl.sh <build> <mesh>..: meshes whose lists the annealing solves, plain, 1 job; compared with best1289 (annl_<build>.txt)
cd /d/unpasm-source/Output/meshwork/a2c || exit 1
b=$1; shift
for n in "$@"; do s=$(date +%s)
$b/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst an_$(basename $b)_$n --flat --jobs 1 $n > an_$(basename $b)_$n.out 2>&1; x=$?
c="another file than best1289"; cmp -s an_$(basename $b)_$n/APE/$n.ape ../best1289/$n.ape && c="same file as best1289"
echo "$n $(( $(date +%s) - s ))s exit $x; $c; $(grep -a 'triangle order for NvTriStrip\|still left, annealed' an_$(basename $b)_$n.out | cut -c9-110 | tr '\n' ';') $($b/lmtools.exe sphemu an_$(basename $b)_$n/APE ../ret_raw $n | tail -1 | cut -c1-60)" >> annl_$(basename $b).txt
done
