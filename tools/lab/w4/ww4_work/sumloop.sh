# sumloop.sh <build> <dir> <world> <n>...: the sums again and again from where the last pass left them, another seed each time
cd /d/unpasm-source/Output/meshwork/ww4; B=$1; D=$2; w=$3; shift 3
for N in "$@"; do ST=st2 XTRA="-walk 300 -kin ../w5/par_mp/$w.tsv -tie 40 -sums $N -alts 10" bash work/merge.sh $B $D ${D}x $w | tail -1 | cut -c1-120; l=$(grep "average pos" log/${D}x_$w.log | tail -2); echo "$l" | cut -c1-190; [ -s ${D}x/$w.wld ] && cp ${D}x/$w.wld ${D}x/$w.aid $D/; [ $(echo "$l" | grep -c ", 0 not retail") = 2 ] && break; done; echo LOOP_END $w
