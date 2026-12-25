# sums.sh <folder> <world> <kinds> <tries> <seeds>: averages' orders searched seed after seed, each kind on from its best; best orders put into <folder>s
cd /d/unpasm-source/Output/meshwork/w4n; D=$1; w=$2; K=$3; N=$4; S=$5; O=${D}s; mkdir -p $O; cp $D/$w.* $O/; R=../../../Original_Sources/retailxbox.mst
for k in $K; do for s in $(seq 1 $S); do a=$(./${BLD:-z3}/lmtools.exe walkjoin $R $O data x/wj $w $k -links -all -charts -exsum -sums $N -seed $s -order x/su_$w.$k 2>/dev/null | grep "mend\|now off"); echo "kind $k seed $s: $(echo "$a" | tr '\n' '|' | cut -c1-200)"; py -I py/putord.py $O $w $k x/su_$w.$k x/su_$w.d > /dev/null; cp x/su_$w.d/$w.wld $O/; echo "$a" | grep -q "now off by 0 " && break; done; done
bash work/chk2.sh $O $w
