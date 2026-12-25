#!/bin/bash
# o23: full mesh extraction, build bm22 = meshwork\src 487c2ee, run in the user's visible terminal...
cd /d/unpasm-source/Output/meshwork || exit 1
echo "o23 started $(date +%H:%M:%S)"
UNPASM_INVDIAG=1 UNPASM_SEGDIAG=1 UNPASM_FUDIAG=1 ./bm22/lmtools.exe meshes ../../Original_Sources/retailxbox.mst o23 --flat --jobs 12 2>&1 | tee o23.out
rc=${PIPESTATUS[0]}
echo "o23 ended $(date +%H:%M:%S), exit code $rc" | tee -a o23.out
echo "$rc" > o23.done
