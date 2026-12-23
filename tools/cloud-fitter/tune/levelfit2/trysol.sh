#!/bin/bash
# trysol.sh <sol> <tag> <subset>... : apply, simulate and verify each subset (N, lamps, or all)
S=$1; T=$2; shift 2; cd /home/user/work/we02/swarm/lampK
for k in "$@"; do d=try/${T}_$k; mkdir -p $d
 python3 scripts/japply.py $S ${SRC:-/home/user/src/data/Worlds/we02multi02.txt} $d/we02multi02.txt $([ $k != all ] && echo $k) > $d/apply.log
 scripts/simcand.sh $d/we02multi02.txt $d/sim.ld
 python3 scripts/jverify.py runs/base.ld $d/sim.ld > $d/verify.txt 2>&1
 echo "== $d $(cat $d/apply.log)"; grep -v '^    map' $d/verify.txt | grep -v shooter; grep 'cand shooter' $d/verify.txt
done
