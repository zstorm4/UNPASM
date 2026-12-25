#!/bin/bash
# mkall2.sh <dir> <working lights> [src data file]: candidate data file, checks, build as the task says, built lights read back and forecast
set -e; D=$1; LS=$2; SRC=${3:-/home/user/src/data/Worlds/we05multi05.txt}; A=/home/user/work/we05m/agentD; mkdir -p $D; cd $A
python3 mkcand2.py $LS $D/we05multi05.txt $SRC; python3 checkonly.py $D/we05multi05.txt > $D/check.txt; cat $D/check.txt
diff /home/user/src/data/Worlds/we05multi05.txt $D/we05multi05.txt > $D/diff.txt || true
cp $LS $D/solver.lights
cd $D; rm -rf store out; mkdir -p store && cp we05multi05.txt store/we05multi05.txt && UNPASM_STORE=$PWD/store /home/user/build/lmtools-mesh/bin/Release/net8.0/lmtools worlds /home/user/work/retailxbox.mst out we05multi05 --recover > build.txt 2>&1; tail -1 build.txt
AID=$(find out -name we05multi05.aid); cp $AID built.aid; cmp built.aid $A/base/we05multi05.aid && echo "aid identical to control" || echo "aid differs from control"
python3 $A/wldcmp.py $A/base/we05multi05.wld $(find out -name we05multi05.wld) > wldcmp.txt; cat wldcmp.txt
/home/user/work/we05m/agentB/lab/proj/bin/Release/net8.0/lmtools lmscene $(find out -name we05multi05.wld) built.lights > /dev/null
cd $A && python3 forecast.py $D/built.lights $D/built.aid | tee $D/forecast.txt
VAID=$D/built.aid bash vfull.sh $D/built.lights | tee -a $D/forecast.txt
rm -rf $D/store $D/out; ./cleanlc.sh
