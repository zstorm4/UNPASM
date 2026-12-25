#!/bin/bash
# run_inc2.sh <tag> <build folder> <previous run tag> [jobs] [mode] : a mesh run in the least time (12/22, agent 5)...
#   One lmtools run over all the meshes, the longest first (o<prev>\times.tsv, written by every run), its lists' searches kept in
#   meshwork\lcache (--listcache): a search made before with the same search source (searchhash.txt: NvStrip.cs, StripInvert.cs,
#   StripSim.cs, ListCache.cs) and the same input is not made again.
#   mode inc (default): the meshes masked-equal in norm_r<prev>.tsv are put back from their solved orders (meshorders on o<prev>\APE,
#     --orders: the previous run's file byte for byte, a second a mesh); the others are searched, with --listcacheright: where the
#     search source changed, a list's kept order that is right in everything stays and only the lists left are searched.
#   mode late: every mesh decompiled for real, lists from the cache where the search source is the same.  With an unchanged search it
#     gives what a full run gives, in minutes, and tests a late pass (sums, SphereFit, ComboOrder) on the right meshes too.
#   mode full: as late, and nothing taken from another search source (it still fills the cache): after a change to the search.
#   Writes o<tag>\ (APE, times.tsv), o<tag>.out, o<tag>.done; then score with: bash round2.sh r<tag> o<tag>/APE r<prev>
set -u
cd /d/unpasm-source/Output/meshwork || exit 1
T=$1; B=$2; P=$3; J=${4:-8}; MODE=${5:-inc}
mkdir "o$T" 2>/dev/null || { echo "o$T exists"; exit 1; }
[ -f "norm_r$P.tsv" ] && [ -d "o$P/APE" ] || { echo "no norm_r$P.tsv or o$P/APE"; exit 1; }
[ -f "$B/searchhash.txt" ] || { echo "$B has no searchhash.txt (build.ps1 of mesh-a5 or later)"; exit 1; }
MST=../../Original_Sources/retailxbox.mst
M=$(awk -F'\t' '$2=="EXACT"||$2=="MEM"{print $1}' norm_r$P.tsv)
echo "o$T started $(date +%H:%M:%S): mode $MODE, $(echo "$M" | wc -l) right in r$P, build $B, $J jobs" | tee o$T.out
A="--listcache lcache"
[ -f o$P/times.tsv ] && A="$A --slowfirst o$P/times.tsv"
[ "$MODE" = full ] || A="$A --listcacheright"
if [ "$MODE" = inc ]; then
	# (the orders of the previous run's right meshes; made once a run and build)
	O=o$T.orders; rm -rf "$O"
	./$B/lmtools.exe meshorders $MST o$P/APE $O $M 2>&1 | tail -3 | tee -a o$T.out
	[ ${PIPESTATUS[0]} -eq 0 ] || { echo "meshorders failed" | tee -a o$T.out; exit 1; }
	echo "orders made $(date +%H:%M:%S)" | tee -a o$T.out
	A="$A --orders $O"
fi
UNPASM_TIMES=1 UNPASM_BANDDIAG=1 UNPASM_INVDIAG=1 UNPASM_SEGDIAG=1 UNPASM_FUDIAG=1 ./$B/lmtools.exe meshes $MST o$T --flat --jobs $J $A 2>&1 | tee -a o$T.out
rc=${PIPESTATUS[0]}
n=0; for f in $M; do cmp -s o$T/APE/$f.ape o$P/APE/$f.ape || { n=$((n+1)); echo "  changed from o$P, right there: $f"; }; done | tee -a o$T.out
echo "o$T ended $(date +%H:%M:%S), exit code $rc" | tee -a o$T.out
echo $rc > o$T.done
