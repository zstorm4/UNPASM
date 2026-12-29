# sb.sh <tag> <data>... : structure bake (no lights) of up to 5 data files; differences from retail that matter
cd /d/unpasm-source/Output/meshwork/L5/we02; T=$1; shift; A=""; N=""; k=0; for d in "$@"; do c=wl5${T:1}$(echo abcde | cut -c$((k+1)))02; py nolight.py $d gt/$c.txt; bash rec.sh gt/$c.txt gt/$c; A="$A $c=gt/$c"; N="$N $c"; k=$((k+1)); done
bash bake.sh $T $A > bake_$T.out 2>&1; tail -1 bake_$T.out; grep "NOT CLEAN\|FAILED" bake_$T.out; bash wd.sh snap/$T.mst $N
