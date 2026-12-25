#!/bin/bash
# prep.sh <data file> <source without ext> <master copy> <copy name> <folder>: simj inputs for we01 (after levelfit\prepw2.sh)
export N=3; . /d/unpasm-source/Code/tools/inst/wenv.sh; W=we01multi01; DF=$1; SRC=$2; M=$3; C=$4; D=$5; T=/d/unpasm-source/Output/lmverify/simw; UO=/d/unpasm-source/Code/unpasm/unpasm_1211_presplit.exe; SN=$(cygpath -w $M)
mkdir -p $D/src; cd $D; cp $T/Hemisphere.h .; cp $DF live.txt; cp $SRC.wld src/inst.wld; cp $SRC.aid src/inst.aid
$T/awalk2.exe "$(cygpath -w $U)" src/inst.wld walk.csv > walk.log 2>&1; $T/alights.exe "$(cygpath -w $U)" src/inst.wld > lights.txt 2>al.log
$T/objtris.exe "$(cygpath -w $UO)" "$SN" $C obj.csv > obj.log 2>&1; $T/objtris2.exe "$(cygpath -w $UO)" "$SN" $C "$UNPASM_LOCAL" objnd.csv > objnd.log 2>&1
{ cat obj.csv; tail -n +2 objnd.csv; } > objx.csv; py -I $T/greymask.py obj.csv.masks.csv "$O" mg.csv grey > mg.log
$U lmcompare $R "$SN" $W=$C -export lmv > lmc.txt 2>&1; mv lmv/*.lmv inst.lmv
$U vrcolors $R "$SN" $W=$C -csv vc.csv > vc.log 2>&1; $U lmcompare $R "$SN" $W=$C -dump trs.csv > trs.log 2>&1
$U vrdiff $R "$SN" vr.txt $W=$C -dump vd.csv > vrd.log 2>&1
tail -2 *.log; ls -la; py -I D:/UNPASM/duet/score.py inst.lmv
