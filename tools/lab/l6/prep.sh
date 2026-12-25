#!/bin/bash
# prep.sh <folder> : simulator inputs of the installed we06 (source t0/rt, worker 2's clean.mst and Local; pasmw2 idle)
H=/d/unpasm-source/Output/meshwork/L6; T=/d/unpasm-source/Output/lmverify/simw; W=we06multi06; D=$H/$1; mkdir -p $D/src; cd $D
U=/d/unpasm-source/Code/unpasm/lmtools.exe; UO=/d/unpasm-source/Code/unpasm/unpasm_1211_presplit.exe; V=/d/unpasm-source/Code/unpasm/unpasm_vr.exe; R=/d/unpasm-source/Original_Sources/retailxbox.mst; SN='D:\unpasm-source\Instances\w2\clean.mst'
export UNPASM_LOCAL='D:\unpasm-source\Instances\w2\PasmFolders\Local'
cp $(find $H/t0/rt -name $W.wld) src/inst.wld; cp $(find $H/t0/rt -name $W.aid) src/inst.aid; cp $H/live.txt live.txt; cp $T/Hemisphere.h .
$T/awalk2.exe "$(cygpath -w $U)" src/inst.wld walk.csv > walk.log 2>&1; $T/alights.exe "$(cygpath -w $U)" src/inst.wld > lights.txt 2>&1
$T/objtris.exe "$(cygpath -w $UO)" "$SN" $W obj.csv > obj.log 2>&1; $T/objtris2.exe "$(cygpath -w $UO)" "$SN" $W "$UNPASM_LOCAL" objnd.csv > objnd.log 2>&1
{ cat obj.csv; tail -n +2 objnd.csv; } > objx.csv; py -I $T/greymask.py obj.csv.masks.csv "$UNPASM_LOCAL" mg.csv grey > mg.log 2>&1
$T/objvtx.exe "$(cygpath -w $UO)" "$SN" $W "$UNPASM_LOCAL" ov.csv > ov.log 2>&1
$U lmcompare $R "$SN" $W -export lmv > lmc.txt 2>&1; mv lmv/*.lmv inst.lmv; $U vrcolors $R "$SN" $W -csv vc.csv > vc.log 2>&1; $U lmcompare $R "$SN" $W -dump trs.csv > trs.log 2>&1
$V vrdiff $R "$SN" vr.txt $W -dump vd.csv > vr.log 2>&1; py -I /d/unpasm-source/Output/inv/st1r/objsum.py vr.txt; ls -la
