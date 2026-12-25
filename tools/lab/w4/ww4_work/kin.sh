# kin.sh <build> <out> <walk> <world>... : merges with the parents' pieces held together, answers in st2
cd /d/unpasm-source/Output/meshwork/ww4; B=$1; O=$2; K=$3; shift 3
for w in "$@"; do ST=st2 XTRA="-walk $K -kin ../w5/par_mp/$w.tsv" bash work/merge.sh $B d3 $O $w; grep "pieces apart in" log/${O}_$w.log | tail -1; done; echo KIN_END
