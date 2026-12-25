# exq.sh <folder> <world> [kinds]: which kinds' charts are not retail's when the volumes are laid out in full (nothing is moved)
cd /d/unpasm-source/Output/meshwork/w4n; D=$1; w=$2; K="$3"; [ -n "$K" ] || K=$(seq 0 $(($(py -I -c "
import sys; sys.path.insert(0,'../w5/py'); import wldsrc
print(len(wldsrc.load('$D/$w.wld')[0].mats))" | tr -d '\r')-1)))
one(){ a=$(./${BLD:-z3}/lmtools.exe walkjoin ../../../Original_Sources/retailxbox.mst $D data x/wj $w $1 -links -all -charts -exact 0 2>/dev/null); l=$(echo "$a" | grep "laid out in full:" | grep -o "[0-9]*:[0-9]*" | grep -v ":0$" | tr '\n' ' '); c=$(echo "$a" | grep "^  cost" | grep -v "cost 0:" | cut -c1-90); [ -n "$l$c" ] && echo "kind $1: $l $c"; }
n=0; for k in $K; do one $k & n=$((n+1)); [ $((n%2)) = 0 ] && wait; done; wait
