#!/bin/bash
# sc.sh <master> <copy>...: pages equal / bytes off, by triangle, all texels, vertex-lit by face (vlit.py) of copies of we01
cd /d/unpasm-source/Output/meshwork/L1; R=/d/unpasm-source/Original_Sources/retailxbox.mst; U=/d/unpasm-source/Instances/w3/unpasm/lmtools.exe; W=we01multi01; M=$1; shift; export UNPASM_LOCAL=-
[ -d vl/ret ] || { mkdir -p vl; }
for c in "$@"; do py -I pagebytes.py $R $M $W $c > sc_$c.pages; rm -rf lmv_$c; $U lmcompare $R $M $W=$c -export lmv_$c > sc_$c.lmc 2>&1; mv lmv_$c/*.lmv $c.lmv; rm -rf lmv_$c
 x=$($U lmmap $R $M tmpm $W=$c -px 300 2>&1 | grep -o 'rms [0-9./]*' | head -1); rm -rf tmpm
 $U raw "$M" vl/raw_$c wld > /dev/null 2>&1; mkdir -p vl/t_$c; cp vl/raw_$c/$c.wld vl/t_$c/$W.wld; rm -rf vl/raw_$c; py -I ../wld/wsplit.py vl/t_$c vl/t_$c/vol > /dev/null 2>&1; v=$(py -I ../a3w/work/vlit.py ../a3w/work/ret vl/t_$c/vol $W 2>&1 | grep -i "by face" | cut -c1-120); rm -rf vl/t_$c
 echo "$c | $(tail -1 sc_$c.pages | sed 's/we01multi01 //') | tri $(py -I D:/UNPASM/duet/score.py $c.lmv | head -1) | texels $x | $v"; done
