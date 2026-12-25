#!/bin/bash
# lpp.sh <in> <out> <step> <margin> <rounds> <reference lights: every block right> lamp...: the lamps' places from the vertex and object colours by linear programming, round by round:
# texels that break a page block and shadows that flip for the worse are added as limits until none is left. TAG names the run's folder.
W=${W:-we08multi08}; A="../base/$W.aid ../ret"; I=$1; O=$2; ST=$3; MG=$4; N=$5; RF=$6; shift 6; T=/tmp/lpp_$TAG; mkdir -p $T; GH=${GH:-/tmp/ghost.txt}; export TOLF=$T/tol
PH=${PH:-.002} DUMP=$T/d ./vgn ../scene.bin $I $A 0 ${PR:-xyz} $T/x "$@"; : > $T/bx; : > $T/bl; : > $T/t; cat ${CUTS:-/dev/null} > $T/cu; cat ${TOLS:-/dev/null} > $T/tol; best=99999
for k in $(seq $N); do python3 lp.py $T/d ${PR:-xyz} $I $O $ST $MG $T/bx $T/t $T/cu > $T/log || { echo "no answer"; break; }
./ml ../scene.bin $O $A | while read p b r; do grep -q -F -x "$p $b" $GH || echo "$p $b"; done | tr -d p | tr , ' ' | awk '{print $1,$2,$3}' > $T/w
s=$(echo | ./tries2 ../scene.bin $O $A - - $GH 0 0 - | tail -1); q=$(echo $s | awk '{print $4*3+$6}'); [ $q -le $best ] && { best=$q; cp $O $T/best.lights; }
rm -f $T/w.*; [ -s $T/w ] && split -n r/4 $T/w $T/w.; for q in $T/w.*; do [ -s $q ] && ./culp ../scene.bin $O $A $RF $q > ${q/w./tw.} 2> ${q/w./jw.} & done; wait; cat $T/tw.* 2>/dev/null | python3 tolmerge.py $T/tol; cat $T/jw.* > $T/j 2>/dev/null; rm -f $T/tw.* $T/jw.*; ./cuts ../scene.bin $I $A $O $T/j > $T/c1; cat $T/c1 >> $T/cu; echo "$k $s; $(grep -o 'left.*' $T/log | cut -c5-70); $(grep -c vertex $T/c1) + $(grep -c texel $T/c1) cuts of $(wc -l < $T/j), $(wc -l < $T/tol) texels"
cut -d' ' -f1 $T/tol | tr , ' ' | sort -u > $T/bl; ./texj ../scene.bin $I $A $RF $T/bl "$@" > $T/t 2> $T/jump; [ -s $T/w ] || [ -s $T/c1 ] || break; done; grep -v Opt $T/log
