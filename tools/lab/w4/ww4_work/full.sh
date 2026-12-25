# full.sh <build> <out> <tie steps> <runs> <world>... : units for what is wrong, then the merge with parents and ties; answers in st2
cd /d/unpasm-source/Output/meshwork/ww4; B=$1; O=$2; K=$3; N=$4; shift 4; R=/d/unpasm-source/Original_Sources/retailxbox.mst
for w in "$@"; do I=d3; for d in m12 m13 $O; do [ -f $d/$w.wld ] && I=$d; done
timeout 900 ./$B/lmtools.exe lmjoint $R $I $w -units st2/$w.txt ../w5/par_mp/$w.tsv -max 2500 -runs $N | cut -c1-230
ST=st2 XTRA="-walk 500 -kin ../w5/par_mp/$w.tsv -tie $K" bash work/merge.sh $B $I $O $w; grep "pieces apart in\|cut between" log/${O}_$w.log | tail -2; done; echo FULL_END
