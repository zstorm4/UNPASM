#!/bin/bash
# o18: full mesh extraction, build b70, run in the user's visible terminal...
cd /d/unpasm-source/Output/meshwork || exit 1
echo "o18 started $(date +%H:%M:%S)"
UNPASM_INVDIAG=1 UNPASM_SEGDIAG=1 ./b70/lmtools.exe meshes ../../Original_Sources/retailxbox.mst o18 --flat --jobs 12 2>&1 | tee o18.out
rc=${PIPESTATUS[0]}
echo "o18 ended $(date +%H:%M:%S), exit code $rc" | tee -a o18.out
echo "$rc" > o18.done
