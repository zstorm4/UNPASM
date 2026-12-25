#!/bin/bash
# l1.sh <mode> <lamp file> <log> : sim6 on we01 with the solved sky (env L6*)
cd /d/unpasm-source/Output/meshwork/L1; export FIXCACHE=${FIXC:-fit/fix_sk.bin}; AFF=${AFF:-768} L6MODE=$1 cs6/${EXE:-simv.exe} sky1/walk.csv ${LMV:-sky1/w.lmv} sky1/lights.txt src/sk.aid s0/Hemisphere.h fit/zz -1e5 -1e5 -1e5 1e5 1e5 1e5 -lights $2 -amb 0,0,0 -free none -iters 0 -objtris sky1/objx.csv -masks sky1/mg.csv ${VTX:+-vtx $VTX} > $3 2>&1
