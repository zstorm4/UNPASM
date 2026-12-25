#!/bin/bash
# o21: full mesh extraction, build bm11 = meshwork\src 16c9a1f, run in the user's visible terminal...
cd /d/unpasm-source/Output/meshwork || exit 1
echo "o21 started $(date +%H:%M:%S)"
UNPASM_INVDIAG=1 UNPASM_SEGDIAG=1 ./bm11/lmtools.exe meshes ../../Original_Sources/retailxbox.mst o21 --flat --jobs 12 2>&1 | tee o21.out
rc=${PIPESTATUS[0]}
echo "o21 ended $(date +%H:%M:%S), exit code $rc" | tee -a o21.out
echo "$rc" > o21.done
