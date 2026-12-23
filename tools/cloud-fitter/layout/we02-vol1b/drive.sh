#!/bin/bash
# my/drive.sh tag start.pkl [maxsteps]: alternate cons5 (frontier search) and linkfix until neither moves the frontier
cd /home/user/work/we02/swarm/agentM
export BOXCHK=1 BOXDUP=1 DUPSTRICT=1 KEEP=1 EXACT=1 EXACTFROM=363
tag=$1; cur=$2; max=${3:-40}; n=0; last=""
while [ $n -lt $max ]; do
  n=$((n+1))
  python3 tools/cons5.py 1 runs/${tag}_c$n.pkl 30 $cur > runs/${tag}_c$n.log 2>&1
  cur=runs/${tag}_c$n.pkl; e1=$(tail -n 1 runs/${tag}_c$n.log); echo "step $n cons5: $e1"
  python3 my/linkfix.py runs/${tag}_l$n.pkl 8 $cur > runs/${tag}_l$n.log 2>&1
  cur=runs/${tag}_l$n.pkl; e2=$(tail -n 1 runs/${tag}_l$n.log); echo "step $n linkfix: $e2"
  if [ "$e2" == "$last" ]; then
    python3 my/autoperm.py runs/${tag}_p$n.pkl $cur > runs/${tag}_p$n.log 2>&1
    e3=$(tail -n 1 runs/${tag}_p$n.log); echo "step $n autoperm: $e3"
    cur=runs/${tag}_p$n.pkl
    if [ "$e3" == "$e2" ]; then echo stalled; break; fi
  fi
  last=$e2
done
echo FINAL $cur
