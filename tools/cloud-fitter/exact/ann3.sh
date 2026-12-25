#!/bin/bash
# ann3.sh <lights> <name> <rounds> <secs> [prefixes]: anneal2 in rounds, more reach
cur=$1; R=(${RR:-.02 .1 .004 .05 .25 .01 .03 .002}); H=(3 1.5 1 2.5 4 1 2 1.2)
for i in $(seq 0 $(($3-1))); do o=/tmp/$2_$i.lights; T=${H[$((i%8))]} ./anneal2 ../scene.bin $cur ../base/${W:-we08multi08}.aid ../ret $o $4 ${GH:-/tmp/ghost.txt} ${R[$((i%8))]} $((RANDOM)) ${HOT:-/tmp/hv.txt} "${@:5}" > /tmp/$2_$i.txt 2>&1; [ -f $o ] && cur=$o; cp $cur /tmp/$2_best.lights; echo "$i: $(tail -1 /tmp/$2_$i.txt)"; done; echo done
