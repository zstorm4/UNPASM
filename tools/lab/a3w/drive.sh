cd /d/unpasm-source/Output/meshwork/a3w; I=/d/unpasm-source/Instances/w3
for i in $(seq 720); do if [ -e $I/busy ] || tasklist | grep -qi "^pasmw3"; then n=0; else n=$((n+1)); fi; [ $n -ge 9 ] && break; sleep 10; done; [ $n -ge 9 ] || { echo "worker 3 not free"; exit 1; }
echo "worker 3 free $(date +%T)"; bash work/waitidle.sh || exit 1
bash /d/unpasm-source/Code/tools/inst/wrefresh.sh 3 || exit 1
for f in gate58/data/*.txt; do b=$(basename $f); n=$(wc -c < /d/unpasm-source/Code/unpasm/Recovered/$b); cmp -s <(head -c $n $f) /d/unpasm-source/Code/unpasm/Recovered/$b || { echo "data file changed: $b: STOPPED"; exit 1; }; done; echo "data files as the gate's"
bash work/vis.sh v01 gate58/src2 wecrruins02 2>&1; echo VIS_END
grep -q "put back" work/drive.out || { echo STOPPED; exit 1; }
bash work/gate58.sh 1 11
