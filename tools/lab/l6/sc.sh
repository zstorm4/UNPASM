#!/bin/bash
# sc.sh <tag> <copy>... : pages, four measures and checks of copies in builds/snap_L6<tag>.mst; per object against the control $K
cd /d/unpasm-source/Output/meshwork/L6; B="D:\\unpasm-source\\Instances\\w2\\builds\\snap_L6$1.mst"; T=$1; shift; U=/d/unpasm-source/Instances/w2/unpasm/lmtools.exe; R='D:\unpasm-source\Original_Sources\retailxbox.mst'; export UNPASM_LOCAL=-; W=we06multi06; V=/d/unpasm-source/Output/lmverify/work
for c in "$@"; do d=sc/$T/$c; rm -rf $d; mkdir -p $d; echo "== $c ($T)"
 $U lmcompare $R "$B" $W=$c -export "$(cygpath -w $PWD/$d/lmv)" > $d/lmc.txt 2>&1; mv $d/lmv/*.lmv $d/x.lmv; py -I D:/UNPASM/duet/score.py $d/x.lmv 2>&1 | tee $d/sc.txt | head -2 | tr '\n' ' '
 $U lmlampscan $R "$B" $W $c -box -100000 -100000 -100000 100000 100000 100000 -samples 5000000 -dump $d/all.csv > /dev/null 2>&1; echo " | all texels $(py -I $V/texrms.py $d/all.csv)"
 /d/unpasm-source/Code/unpasm/unpasm_vr.exe vrdiff $R "$B" $d/vr.txt $W=$c -dump $d/vd.csv > /dev/null 2>&1; py -I /d/unpasm-source/Output/inv/st1r/objsum.py $d/vr.txt; echo "vrcolors: $($U vrcolors $R "$B" $W=$c 2>&1 | grep vary | cut -c1-160)"
 echo "$($U instkinds $R "$B" $W=$c 2>&1 | tail -1 | cut -c1-140) | $($U lmsettings "$B" $c 2>&1 | tail -1 | cut -c1-120)"; $U worldinfo "$B" $c 2>&1 | head -1 | cut -c17-200
 py -I pages.py "$B" $c; [ -n "$K" ] && [ "$c" != "$K" ] && py -I $V/objcmp.py sc/$T/$K/vr.txt $d/vr.txt 0.3; done
