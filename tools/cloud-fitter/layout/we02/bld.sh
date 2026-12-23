#!/bin/bash
# bld.sh dir : build dir/store/we02multi02.txt with lmtools-main, lmpack -check -> check.txt (+ -out main.csv)
L=/home/user/build/lmtools-main/bin/Release/net8.0/lmtools
d=$1; cd $d || exit 1
rm -rf out
UNPASM_LOCAL=- UNPASM_STORE=$PWD/store timeout 280 $L worlds /home/user/work/retailxbox.mst out we02multi02 --recover > build.log 2>&1
UNPASM_LOCAL=- $L lmpack $(find out -name we02multi02.wld | head -1) -check /home/user/work/retailxbox.mst we02multi02 -out main.csv > check.txt 2>&1
grep -i 'all vol' check.txt
