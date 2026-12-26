#!/bin/bash
# chain.sh vol start.pkl tag rounds : alternate gs5 (until stuck) and sa.py (200 s) from the latest state
D=/home/user/work/we07/swarm/agentC; cd $D
v=$1; cur=$2; tag=$3; n=${4:-6}
for i in $(seq 1 $n); do
  ALLOWLOSS=1 python3 -u tools/gs5.py $v $cur runs/${tag}g$i 1200 $((i+40)) > runs/${tag}g$i.log 2>&1
  [ -f runs/${tag}g${i}_last.pkl ] && cur=runs/${tag}g${i}_last.pkl
  python3 -u tools/sa.py $v $cur runs/${tag}s$i 200 $((i+60)) > runs/${tag}s$i.log 2>&1
  [ -f runs/${tag}s${i}_best.pkl ] && cur=runs/${tag}s${i}_best.pkl
  echo "round $i $cur $(tail -n 1 runs/${tag}g$i.log) | $(tail -n 1 runs/${tag}s$i.log)" >> runs/${tag}chain.log
done
