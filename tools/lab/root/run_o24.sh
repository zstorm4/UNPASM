#!/bin/bash
# o24: full mesh extraction, build bm27 = meshwork\src f39b5be, run in the user's visible terminal...
cd /d/unpasm-source/Output/meshwork || exit 1
echo "o24 started $(date +%H:%M:%S)"
UNPASM_INVDIAG=1 UNPASM_SEGDIAG=1 UNPASM_FUDIAG=1 ./bm27/lmtools.exe meshes ../../Original_Sources/retailxbox.mst o24 --flat --jobs 12 2>&1 | tee o24.out
rc=${PIPESTATUS[0]}
echo "o24 ended $(date +%H:%M:%S), exit code $rc" | tee -a o24.out
echo "$rc" > o24.done
