# solve.sh <max> <world>... : the wrong stripped lists of each world, answers to st\<world>.txt
cd /d/unpasm-source/Output/meshwork/ww4; B=$1; X=$2; shift 2; mkdir -p log
for w in "$@"; do ./$B/lmtools.exe lmjoint /d/unpasm-source/Original_Sources/retailxbox.mst d1 $w -solve st/$w.txt -max $X $XTRA >> log/solve_$w.log 2>&1; tail -1 log/solve_$w.log; done; echo SOLVE_END
