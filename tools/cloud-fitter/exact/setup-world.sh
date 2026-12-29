#!/bin/bash
# setup-world.sh <world, e.g. we05multi05> <work folder> [data file]: everything the solver needs for one world, then its score as it stands
set -e; W=$1; D=$2; S=${3:-/home/user/src/data/Worlds/$W.txt}; H=$(cd "$(dirname "$0")" && pwd); LT=${LT:-/home/user/build/lmtools/bin/Release/net8.0/lmtools}; LAB=${LAB:-/home/user/build/lab/proj/bin/Release/net8.0/lmtools}; R=${R:-/home/user/mst/mettlearms_xb.mst}; SRC=${SRC:-$R}
mkdir -p $D/store $D/base $D/cut $D/rawtga $D/sim /tmp/lc; cp $S $D/store/; cp $H/*.cpp $H/*.h $H/*.py $H/*.sh $D/sim/; cp "${DXT32:?set DXT32 to the compressor program, see README.md}" $D/sim/dxt32; cd $D
UNPASM_STORE=$D/store $LT worlds $SRC raw $W --recover | tail -1; find raw -name "$W.wld" -exec cp {} base/ \; ; find raw -name "$W.aid" -exec cp {} base/ \;
$LT walklists $R base cut $W -wld | tail -1; cp base/$W.aid cut/; $LAB lmscene $R $W cut/$W.wld base/$W.wld scene.bin | tail -1
$LT raw $R rawtga tga | tail -1; $LAB lmobjpages $R $W ${UNPASM_LOCAL:?set UNPASM_LOCAL to the local folder of pasm}/APE scene.bin.obj | tail -1; python3 -I sim/retpages.py rawtga $W scene.bin ret
$LAB lmverts $R $W vert.csv; $LAB lmobj $R $W obj.csv; for f in vert obj; do paste -d, $f.csv <(cut -d, -f8-10 $f.csv) > sim/$f.csv; done
cd sim; ls *.cpp | sed 's/.cpp//' | xargs -P 4 -I{} sh -c 'g++ -O2 -ffp-contract=off -pthread -o {} {}.cpp 2>/dev/null || echo "{} did not compile"'
./cnt ../scene.bin ../base/$W.aid ../ret ../scene.bin.lights
