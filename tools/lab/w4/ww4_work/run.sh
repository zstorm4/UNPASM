cd /d/unpasm-source/Output/meshwork/ww4; B=$1; O=$2; X=$3; shift 3
for w in "$@"; do bash work/solve.sh $B $X $w; bash work/merge.sh $B d0 $O $w; done; echo RUN_END
