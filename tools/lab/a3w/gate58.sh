# gate58.sh <first batch> <last batch>
cd /d/unpasm-source/Output/meshwork/a3w; [ -e snaps/base58.mst ] || cp -p /d/unpasm-source/Instances/w3/clean.mst snaps/base58.mst
cmp -s snaps/base58.mst /d/unpasm-source/Instances/w3/clean.mst || { echo "worker 3's clean master is not the base"; exit 1; }
for b in $(seq $1 $2); do W=$(sed -n ${b}p work/batches.txt); T=g$(printf %02d $b); echo "##### $T $W $(date +%T)"
	bash work/bake2.sh $T gate58/src2 $W > work/bake_$T.out 2>&1; cat work/bake_$T.out
	grep -q "put back" work/bake_$T.out || { echo STOPPED; exit 1; }
	x=$(sed -n 's/^worlds baked: //p' work/bake_$T.out | tr -d '\r' | tr ' ' '\n' | sort | xargs); [ "$x" = "$(echo $W | tr ' ' '\n' | sort | xargs)" ] || { echo "baked other worlds: STOPPED"; exit 1; }
	A=""; for w in $W; do A="$A $w=$w"; done
	bash work/score2.sh /d/unpasm-source/Instances/w3/builds/snap_$T.mst ${T}_new $A > work/sc_${T}_new.txt 2>&1; bash work/score2.sh snaps/base58.mst ${T}_live $A > work/sc_${T}_live.txt 2>&1
	py -I work/g58.py $T $W; echo "BATCH $T SCORED $(date +%T)"
done; echo GATE58_END
