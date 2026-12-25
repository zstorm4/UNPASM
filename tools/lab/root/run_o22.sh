#!/bin/bash
# o22: full mesh extraction, build bm16 = meshwork\src d2c6fd9, run in the user's visible terminal...
cd /d/unpasm-source/Output/meshwork || exit 1
echo "o22 started $(date +%H:%M:%S)"
UNPASM_INVDIAG=1 UNPASM_SEGDIAG=1 UNPASM_FUDIAG=1 ./bm16/lmtools.exe meshes ../../Original_Sources/retailxbox.mst o22 --flat --jobs 12 2>&1 | tee o22.out
rc=${PIPESTATUS[0]}
echo "o22 ended $(date +%H:%M:%S), exit code $rc" | tee -a o22.out
echo "$rc" > o22.done
