#!/bin/bash
# c65 (mesh-a4 4c7c020 on main 8b3c15f), 3 jobs: s101 = set70.txt less the 7 c62 wrote (s99), s100 = sample23.txt, s102 = those 7 again, s103 = bm25 on grzzboss_00...
cd /d/unpasm-source/Output/meshwork/a4 || exit 1
R=../../../Original_Sources/retailxbox.mst
ls s99/APE | grep '\.ape$' | sed 's/\.ape$//' > s99_seven.txt
tr -d '\r' < set70.txt | grep -vxFf s99_seven.txt > set63.txt
run() { echo "$1 start $(date +%H:%M:%S)" >> s101.time; UNPASM_SEGDIAG=1 $2/lmtools.exe meshes $R $1 --flat --jobs 3 $3 > $1.out 2>&1; echo "$1 exit $? $(date +%H:%M:%S)" >> s101.time; }
run s101 ./c65 "$(tr '\n' ' ' < set63.txt)"
run s100 ./c65 "$(tr -d '\r' < sample23.txt | tr '\n' ' ')"
run s103 ../bm25 grzzboss_00
run s102 ./c65 "$(tr '\n' ' ' < s99_seven.txt)"
