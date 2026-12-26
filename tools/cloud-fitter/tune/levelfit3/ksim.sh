#!/bin/bash
# ksim.sh <dir>: simulate <dir>/we02multi02.txt and verify against runs/base.ld (pasm r52-c + sim delta)
cd /home/user/work/we02/swarm/lampN; d=$1
scripts/simcand.sh $d/we02multi02.txt $d/sim.ld && python3 scripts/jverify.py runs/base.ld $d/sim.ld > $d/verify.txt 2>&1
echo "== $d"; grep -v '^    map' $d/verify.txt | grep -v 'base shooter'
