# freeloop.sh <world> <kind> <folder> <tag> <seeds from> <to> <heats...>: annealed again and again from the best so far
cd /d/unpasm-source/Output/meshwork/w3m; w=$1; k=$2; D=$3; X=$4; a=$5; b=$6; shift 6; H=("$@"); R=D:/unpasm-source/Original_Sources/retailxbox.mst; best=999; i=0
for n in $(seq $a $b); do h=${H[$((i % ${#H[@]}))]}; i=$((i+1)); ./y40/lmtools.exe walkjoin $R $D data x/wj $w $k -all -links -charts -keycost -runs ${RUNS:-40000} -heat $h -seed $n -order x/$X.o > x/$X.run 2>&1; c=$(grep "^  cost" x/$X.run | tail -1 | cut -d' ' -f4 | tr -d :); echo "$n $h $(tail -1 x/$X.run | cut -c1-120)"
if [ "$c" -le "$best" ]; then py -I py/putord.py $D $w $k x/$X.o $X.t; rm -rf $X; mv $X.t $X; D=$X; best=$c; fi; [ "$c" = 0 ] && break; done; echo FREE_DONE $best
