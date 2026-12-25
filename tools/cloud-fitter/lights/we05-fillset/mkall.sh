#!/bin/bash
# mkall.sh <n> <lights>: candN/we05multi05.txt from a light list, checks, build as the task says, built lights scored
set -e; N=$1; LS=$2; A=/home/user/work/we05m/agentC; D=$A/cand$N; mkdir -p $D; cd $A
python3 mkcand.py $LS $D/we05multi05.txt; python3 checkonly.py $D/we05multi05.txt > $D/check.txt; cat $D/check.txt
diff /home/user/src/data/Worlds/we05multi05.txt $D/we05multi05.txt > $D/diff.txt || true
cp $LS $D/solver.lights
cd $D; rm -rf store out; mkdir -p store && cp we05multi05.txt store/we05multi05.txt && UNPASM_STORE=$PWD/store /home/user/build/lmtools-mesh/bin/Release/net8.0/lmtools worlds /home/user/work/retailxbox.mst out we05multi05 --recover > build.txt 2>&1; tail -1 build.txt
cmp $(find out -name we05multi05.aid) $A/base/we05multi05.aid && echo "aid identical to control"
python3 $A/wldcmp.py $A/base/we05multi05.wld $(find out -name we05multi05.wld) > wldcmp.txt; cat wldcmp.txt
/home/user/work/we05m/agentB/lab/proj/bin/Release/net8.0/lmtools lmscene $(find out -name we05multi05.wld) built.lights
cd $A && python3 forecast.py $D/built.lights | tee $D/forecast.txt
python3 -c "
import sys; sys.path.insert(0,'$A'); from vq import vq
o=vq('$D/built.lights'); v=vq('$D/built.lights','vert.csv'); print('placed-object corners not equal %d (capped diff sum %d) of 3733; vertex-lit corners not equal %d (capped %d) of 2011'%(o[0],o[1],v[0],v[1]))" | tee -a $D/forecast.txt
rm -rf $D/store $D/out
