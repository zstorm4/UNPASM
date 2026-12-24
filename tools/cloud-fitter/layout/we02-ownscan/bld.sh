#!/bin/bash
# bld.sh <dir>: build <dir>/store/we02multi02.txt (brief's build, read-only retail master), lmpack -check -> check.txt
B=/home/user/build/lmtools/bin/Release/net8.0/lmtools
L=/home/user/build/lmtools-main/bin/Release/net8.0/lmtools
d=$1; cd $d || exit 1
rm -rf out
UNPASM_LOCAL=- UNPASM_STORE=$PWD/store timeout 280 $B worlds /home/user/work/retailxbox.mst out we02multi02 --recover > build.log 2>&1
W=$(find out -name we02multi02.wld | head -1)
$L lmpack $W -check /home/user/work/retailxbox.mst we02multi02 > check.txt 2>&1
echo "$d: $(grep -i 'all vol' check.txt) | $(grep -o 'triangles in the stored source order[^;]*' build.log)"
