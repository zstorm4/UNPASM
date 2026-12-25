#!/bin/bash
# buildchk.sh <candidate data file> <dir>: build with lmtools --recover (as the task says), take the lights pasm would get, score them in the solver
set -e; C=$1; D=$2; A=/home/user/work/we05m/agentB; mkdir -p $D/store; cp $C $D/store/we05multi05.txt
UNPASM_STORE=$PWD/$D/store /home/user/build/lmtools-mesh/bin/Release/net8.0/lmtools worlds /home/user/work/retailxbox.mst $D/out we05multi05 --recover > $D/build.txt 2>&1; tail -1 $D/build.txt
W=$(find $D/out -name we05multi05.wld); AI=$(find $D/out -name we05multi05.aid); cmp $AI $A/base/we05multi05.aid && echo "aid identical to control"
$A/lab/proj/bin/Release/net8.0/lmtools lmscene $W $D/built.lights
cd $A/sim && ./cnt ../scene.bin ../base/we05multi05.aid ../ret $A/$D/built.lights
