#!/bin/bash
# prep.sh <world> <installed data file>: simulator inputs for <world> as installed (lmverify\<we..>\sim): source recovered from the data file, walk, lights,
# object casters (+ undrawn), masks, object vertices, bone map, the live snapshot's lmv and vrdiff dump. Reads only lmverify\Local (own copy) and the snapshot...
W=$1; DF=$2; H=/d/unpasm-source/Output/lmverify; T=$H/simw; D=$H/${W:0:4}/sim; mkdir -p $D/src $D/../out; cd $D
U=/d/unpasm-source/Code/unpasm/lmtools.exe; UO=/d/unpasm-source/Code/unpasm/unpasm_1211_presplit.exe; V=/d/unpasm-source/Code/unpasm/unpasm_vr.exe; R=/d/unpasm-source/Original_Sources/retailxbox.mst; SN=$(cygpath -w $H/live_snap_q2.mst)
export UNPASM_LOCAL="$(cygpath -w $H/Local)"
if [ ! -s src/inst.wld ]; then
	rm -rf st rt; mkdir st; cp -p $DF st/$W.txt
	UNPASM_STORE="$(cygpath -w $PWD/st)" $U worlds $R "$(cygpath -w $PWD/rt)" $W --recover > rec.log 2>&1
	cp $(find rt -name $W.wld | head -1) src/inst.wld && cp $(find rt -name $W.aid | head -1) src/inst.aid || { echo "no source"; exit 1; }
	cmp src/inst.wld $H/Local/$W.wld && echo "wld = the main Local's"; cmp src/inst.aid $H/Local/$W.aid && echo "aid = the main Local's"
fi
[ -s walk.csv ] || $T/awalk2.exe "$(cygpath -w $U)" src/inst.wld walk.csv
[ -s lights.txt ] || $T/alights.exe "$(cygpath -w $U)" src/inst.wld > lights.txt
[ -s obj.csv ] || $T/objtris.exe "$(cygpath -w $UO)" "$SN" $W obj.csv > obj.log 2>&1
[ -s objnd.csv ] || $T/objtris2.exe "$(cygpath -w $UO)" "$SN" $W "$UNPASM_LOCAL" objnd.csv > objnd.log 2>&1
[ -s objx.csv ] || { cat obj.csv; tail -n +2 objnd.csv; } > objx.csv
[ -s mg.csv ] || py -I $T/greymask.py obj.csv.masks.csv $H/Local mg.csv grey > mg.log
[ -s ov.csv ] || $T/objvtx.exe "$(cygpath -w $UO)" "$SN" $W "$UNPASM_LOCAL" ov.csv > ov.log 2>&1
cp -p $H/work/lmv_live_snap_q2/$W.lmv inst.lmv; cp -p $H/work/vd_live_snap_q2_$W.csv vd_inst.csv; cp -p $H/work/vd_pre_duet_1211_w1clean_$W.csv vd_before.csv
B=$(py -I -c "
import csv
print(' '.join(sorted(set(r['mesh'].lower() for r in csv.DictReader(open('vd_inst.csv')) if r['world']!='world'))))")
[ -s bm.csv ] || $T/bonemap.exe "$(cygpath -w $UO)" "$SN" bm.csv $B > bm.log 2>&1
ls -la
