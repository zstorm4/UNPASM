cd /d/unpasm-source/Output/meshwork/w3m; R=D:/unpasm-source/Original_Sources/retailxbox.mst; S=D:/unpasm-source/Output/meshwork/w1/t48; O=../w1/k_1/s; mkdir -p $O
run(){ mkdir -p $O/$1; ( timeout 170 $2 "${@:3}" > $O/$1.out 2>&1; echo "$1 exit $? lines $(wc -l < $O/$1.out) md5 $(grep -v "sec\|[0-9] s\b" $O/$1.out | sed "s#$O/$1##g" | md5sum | cut -c1-8)" ); }
N=../w1/i20/lmtools.exe
for w in we14multi14; do run n_a $N walkjoin $R $S data $O/n_a $w 55 -all -links -charts -runs 200 -heat 1 -seed 1 -order $O/n_a/o; run o_a $1 walkjoin $R $S data $O/o_a $w 55 -all -links -charts -runs 200 -heat 1 -seed 1 -order $O/o_a/o; cmp $O/n_a/o $O/o_a/o && echo "walkjoin same order"; done
run n_c $N walkjoinc $R $S data $O/n_c we10multi10 1 -all -links -charts -runs 200 -heat 1 -seed 1 -order $O/n_c/o; run o_c $2 walkjoin $R $S data $O/o_c we10multi10 1 -all -links -charts -runs 200 -heat 1 -seed 1 -order $O/o_c/o; cmp $O/n_c/o $O/o_c/o && echo "walkjoinc same order"
run n_b $N walkjoinb $R $S data $O/n_b we09multi09 24 -all -links -charts -runs 200 -heat 1 -seed 1 -order $O/n_b/o; run o_b $3 walkjoin $R $S data $O/o_b we09multi09 24 -all -links -charts -runs 200 -heat 1 -seed 1 -order $O/o_b/o; cmp $O/n_b/o $O/o_b/o && echo "walkjoinb same order"
run n_k $N wldkeys $R $S we03multi03 we10multi10; run o_k $4 wldkeys $R $S we03multi03 we10multi10; tail -2 $O/n_k.out | cut -c1-140
