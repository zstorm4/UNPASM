#!/bin/bash
# left.sh <lights>: the wrong blocks, without the ones only the model gets wrong
./ml ../scene.bin $1 ../base/${W:-we08multi08}.aid ../ret | while read p b r; do grep -q -F -x "$p $b" /tmp/ghost.txt || echo "$p $b"; done
