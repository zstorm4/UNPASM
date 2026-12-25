#!/bin/bash
# run_inc.sh <tag> <build folder> <previous run tag> [jobs] : an incremental full mesh run (12/22, the user: iterate faster)...
#   - the meshes masked-equal in norm_r<prev>.tsv are replayed: every list's order taken from o<prev>\APE (UNPASM_RESUMEAPE), no
#     search, so every late pass (sums, SphereFit, ComboOrder, lightmap UVs) still runs and a regression shows (seconds a mesh);
#   - the others get the full search.
#   A change to the search stage itself is not re-tested on the replayed meshes: an overnight full run (run_oNN.sh) covers that.
#   Writes o<tag>\ (APE), o<tag>.out, o<tag>.done; then score with: bash round2.sh r<tag> o<tag>/APE r<prev>
set -u
cd /d/unpasm-source/Output/meshwork || exit 1
T=$1; B=$2; P=$3; J=${4:-8}
[ -d "o$T" ] && { echo "o$T exists"; exit 1; }
[ -f "norm_r$P.tsv" ] && [ -d "o$P/APE" ] || { echo "no norm_r$P.tsv or o$P/APE"; exit 1; }
M=$(awk -F'\t' '$2=="EXACT"||$2=="MEM"{print $1}' norm_r$P.tsv | tr '\n' ' ')
U=$(awk -F'\t' '$2!="EXACT"&&$2!="MEM"{print $1}' norm_r$P.tsv | tr '\n' ' ')
echo "o$T started $(date +%H:%M:%S): $(echo $M | wc -w) replayed from o$P, $(echo $U | wc -w) searched, build $B, $J jobs" | tee o$T.out
UNPASM_RESUMEAPE="$(cygpath -w $PWD/o$P/APE)" ./$B/lmtools.exe meshes ../../Original_Sources/retailxbox.mst o$T --flat --jobs $J $M 2>&1 | tee -a o$T.out
echo "replay ended $(date +%H:%M:%S)" | tee -a o$T.out
UNPASM_INVDIAG=1 UNPASM_SEGDIAG=1 UNPASM_FUDIAG=1 ./$B/lmtools.exe meshes ../../Original_Sources/retailxbox.mst o$T --flat --jobs $J $U 2>&1 | tee -a o$T.out
echo "search ended $(date +%H:%M:%S)" | tee -a o$T.out
n=0; for f in $M; do [ -f o$T/APE/$f.ape ] && ! cmp -s o$T/APE/$f.ape o$P/APE/$f.ape && { n=$((n+1)); echo "  replay changed: $f"; }; done | tee -a o$T.out
echo "o$T ended $(date +%H:%M:%S)" | tee -a o$T.out
echo 0 > o$T.done
