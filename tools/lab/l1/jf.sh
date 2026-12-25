#!/bin/bash
# jf.sh <folder> <out tag> <data file>: joint least squares (levelfit's JFIT) from pasm's bake in <folder>\inst.lmv
cd /d/unpasm-source/Output/meshwork/L1/$1; export FIXCACHE=fix.bin NCPU=${NCPU:-2} CPU0=${CPU0:-8} JFIT=$2 TRSR=0.7
../csj/simj.exe walk.csv inst.lmv lights.txt inst.aid Hemisphere.h Z$2 -1e5 -1e5 -1e5 1e5 1e5 1e5 -lights ../$3 -amb 0,0,0 -bounce 500 -free x -iters 0 -objtris objx.csv -masks mg.csv -vtx vc.csv -vw 0.3 -trs lmv -clear 0.12 > $2.log 2>&1
