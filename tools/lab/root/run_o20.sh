#!/bin/bash
# o20: full mesh extraction, build bm5 = meshwork\src 656bb18, run in the user's visible terminal...
cd /d/unpasm-source/Output/meshwork || exit 1
echo "o20 started $(date +%H:%M:%S)"
UNPASM_INVDIAG=1 UNPASM_SEGDIAG=1 ./bm5/lmtools.exe meshes ../../Original_Sources/retailxbox.mst o20 --flat --jobs 12 2>&1 | tee o20.out
rc=${PIPESTATUS[0]}
echo "o20 ended $(date +%H:%M:%S), exit code $rc" | tee -a o20.out
echo "$rc" > o20.done
