# prepw.sh <dir with <world>.wld/.aid/.txt (data file)> <world> : L4's prepw.sh, for any source, run in <dir>/sim; UV pages from LC/sc/live. Terms ns / h / z.
D=$1; W=$2; C=/d/unpasm-source/Work5/t3/cs; U='D:\unpasm-source\Code\unpasm\unpasm_1210.exe'; M='D:\unpasm-source\Output\meshwork\LC\live.mst'
export UNPASM_LOCAL="$(cygpath -w /d/unpasm-source/Output/meshwork/LC/Local)"; H=/d/unpasm-source/Output/meshwork/LC; mkdir -p $D/sim; cd $D/sim
cp ../$W.wld src.wld; cp ../$W.aid src.aid; cp -p /d/unpasm-source/Code/unpasm/Recovered/$W.txt d.txt; cp $H/sc/live/$W/lmv/*.lmv w.lmv
$C/awalk2.exe "$U" src.wld walk.csv > walk.log 2>&1; $C/alights.exe "$U" src.wld > lights.txt
$C/objtris.exe "$U" "$M" $W obj.csv > obj.log 2>&1; $C/objtris2.exe "$U" "$M" $W "$UNPASM_LOCAL" objnd.csv > objnd.log 2>&1; { cat obj.csv; tail -n +2 objnd.csv; } > objx.csv
py -I $C/greymask.py obj.csv.masks.csv "$UNPASM_LOCAL" mg.csv grey > mg.log 2>&1
py -I $H/amb.py lights.txt > amb.txt; wc -l *.csv; cat amb.txt; tail -2 walk.log obj.log objnd.log mg.log
