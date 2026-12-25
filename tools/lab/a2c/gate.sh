#!/bin/bash
# gate.sh <build path> <tag>: the 173 sample meshes by the real search (g_smp_<tag>), then the 1,234 of o26.orders put back (g_rp_<tag>); 1 job.  From agent 8's smp.sh / replay2.sh
cd /d/unpasm-source/Output/meshwork/a2c || exit 1
b=$1; t=$2; mapfile -t A < smp.txt
$b/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst g_smp_$t --flat --jobs 1 "${A[@]}" > g_smp_$t.out 2>&1; echo "sample exit $?: $(ls g_smp_$t/APE/*.ape | wc -l) files"
names=(); for f in ../o26.orders/*.txt; do n=${f##*/}; names+=("${n%.txt}"); done
$b/lmtools.exe meshes ../../../Original_Sources/retailxbox.mst g_rp_$t --flat --jobs 1 --orders ../o26.orders "${names[@]}" > g_rp_$t.out 2>&1; echo "replay exit $?: $(ls g_rp_$t/APE/*.ape | wc -l) files; $(grep -a 'put back from their saved' g_rp_$t.out | cut -c1-140)"
