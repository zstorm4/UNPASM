#!/bin/bash
# bld.sh dir : build dir/store/we02multi02.txt with lmtools (brief's build), lmpack -check (lmtools-main) -> check.txt, pkx.csv via lmtools-pk
B=/home/user/build/lmtools/bin/Release/net8.0/lmtools
L=/home/user/build/lmtools-main/bin/Release/net8.0/lmtools
P=/home/user/build/lmtools-pk/bin/Release/net8.0/lmtools
d=$1; cd $d || exit 1
rm -rf out
UNPASM_LOCAL=- UNPASM_STORE=$PWD/store timeout 280 $B worlds /home/user/work/retailxbox.mst out we02multi02 --recover > build.log 2>&1
W=$(find out -name we02multi02.wld | head -1)
$L lmpack $W -check /home/user/work/retailxbox.mst we02multi02 > check.txt 2>&1
UNPASM_LOCAL=- $P lmpack $W -check /home/user/work/retailxbox.mst we02multi02 -out pkx.csv > pkx.log 2>&1
grep -i 'all vol' check.txt
