#!/bin/bash
# bld.sh dir  : build dir/store/we07multi07.txt, lmpack -check (main) and sim csv
d=$1; cd $d || exit 1
UNPASM_LOCAL=- UNPASM_STORE=$PWD/store timeout 280 /home/user/build/lmtools/bin/Release/net8.0/lmtools worlds /home/user/work/retailxbox.mst out we07multi07 --recover > build.log 2>&1
UNPASM_LOCAL=- /home/user/build/lmtools-main/bin/Release/net8.0/lmtools lmpack out/we07multi07.wld -check /home/user/work/retailxbox.mst we07multi07 > check.txt 2>&1
UNPASM_LOCAL=- /home/user/build/lmtools-sim/bin/Release/net8.0/lmtools lmpack out/we07multi07.wld -check /home/user/work/retailxbox.mst we07multi07 -out sim.csv > /dev/null 2>&1
grep -o 'vol 0.: [0-9]* tri.*\|all vol.*' check.txt | sed 's/triangles.*master: [0-9]* found, page [^ ]* \([0-9x]*\), /\1 /'
