# finish.sh <tag> <world>: the world made again from df_<tag> as it stands, and every check there is without pasm
cd /d/unpasm-source/Output/meshwork/w4n; T=$1; w=$2; R=/d/unpasm-source/Original_Sources/retailxbox.mst; X=${INT:-../w1/i11}
UNPASM_STORE="$(cygpath -w $PWD/df_$T)" $X/lmtools.exe worlds $R rf_$T $w --recover > work/rf_$T.out 2>&1
for c in clipweld clipattr wldkeys; do ../w5/e4/lmtools.exe $c $R rf_$T $w 2>&1 | head -${H:-3} | cut -c1-200; done; bash work/fc.sh rf_$T $w | grep "lists:\|not right\|all vol\|averages retail" | cut -c1-200
