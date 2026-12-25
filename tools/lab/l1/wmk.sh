#!/bin/bash
# wmk.sh <master> <entry name>: wmasked.py of that entry as we01multi01 (worlds' own scorer, w2g\wm)
cd /d/unpasm-source/Output/meshwork/L1; D=wm/L1_$2; rm -rf $D wm/raw; mkdir -p $D; /d/unpasm-source/Instances/w3/unpasm/lmtools.exe raw $1 wm/raw wld > /dev/null 2>&1; cp wm/raw/$2.wld $D/we01multi01.wld; rm -rf wm/raw; F=$(cygpath -m $PWD/$D); cd ../w2g/wm; rm -rf vol_L1_$2 sec_L1_$2.tsv; py -I wmasked.py "$F" we01multi01 2>&1 | grep "^we01\|pieces by\|^  " | cut -c1-300; rm -rf vol_L1_$2 sec_L1_$2.tsv w_L1_$2*
