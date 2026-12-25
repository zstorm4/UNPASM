#!/bin/bash
# o19: full mesh extraction, build bm3 = meshwork\src 908c9c2, run in the user's visible terminal...
cd /d/unpasm-source/Output/meshwork || exit 1
echo "o19 started $(date +%H:%M:%S)"
UNPASM_INVDIAG=1 UNPASM_SEGDIAG=1 ./bm3/lmtools.exe meshes ../../Original_Sources/retailxbox.mst o19 --flat --jobs 12 2>&1 | tee o19.out
rc=${PIPESTATUS[0]}
echo "o19 ended $(date +%H:%M:%S), exit code $rc" | tee -a o19.out
echo "$rc" > o19.done
