# go.sh <build> <base> <out> <world>... : the stored answers on the base, units for what is wrong, then the merge with parents and one order, twice
cd /d/unpasm-source/Output/meshwork/ww4; B=$1; I=$2; O=$3; shift 3; R=/d/unpasm-source/Original_Sources/retailxbox.mst
for w in "$@"; do P=../w5/par_mp/$w.tsv
ST=st2 XTRA="-walk 200" bash work/merge.sh $B $I $O $w > /dev/null
for n in 1 2 3; do timeout 1800 ./$B/lmtools.exe lmjoint $R $O $w -units st2/$w.txt $P -max 2500 -runs ${RUNS:-8000} > x/u.$w 2>&1; echo "$w pass $n: $(grep -c SOLVED x/u.$w) solved, $(grep -c ' left,' x/u.$w) left"
ST=st2 XTRA="-walk 500 -kin $P -tie 40" bash work/merge.sh $B $O $O $w | tail -1; grep "clipper files\|one order" log/${O}_$w.log | tail -2
[ $(grep -c "SOLVED" x/u.$w) = 0 ] && break; done; done; echo GO_END
