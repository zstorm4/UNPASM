#!/bin/bash
# ann.sh <lights> <name> <rounds> <secs> [prefixes]: annealing rounds one after another, reach and heat changing
cur=$1; R=(.1 .03 .06 .015 .15 .05 .02 .08); H=(1.5 1 2.5 1 2 1.5 .7 3)
for i in $(seq 0 $(($3-1))); do o=/tmp/$2_$i.lights; K=${K:-96} VW=${VW:-.1} T=${H[$((i%8))]} ./anneal ../scene.bin $cur ../base/${W:-we08multi08}.aid ../ret $o $4 ${GH:-/tmp/ghost.txt} ${R[$((i%8))]} $((RANDOM)) ${HOT:-/tmp/hot.txt} "${@:5}" > /tmp/$2_$i.txt 2>&1; [ -f $o ] && cur=$o; cp $cur /tmp/$2_best.lights; echo "$i: $(head -1 /tmp/$2_$i.txt | cut -d, -f1) => $(tail -1 /tmp/$2_$i.txt)"; done; echo done
