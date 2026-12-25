# mendz.sh <base folder> <order file>...: kept orders put into the base, chart cost, laid again by the links; averages of both
cd /d/unpasm-source/Output/meshwork/w3m; R=D:/unpasm-source/Original_Sources/retailxbox.mst; b=$1; shift
for f in "$@"; do t=$(basename $f); py -I py/putord.py $b we09multi09 0 $f Y_$t; ./y36/lmtools.exe walkjoin $R Y_$t data x/wj we09multi09 0 -all -links -charts -order x/om_$t > x/mm_$t; py -I py/putord.py Y_$t we09multi09 0 x/om_$t Z_$t
echo "$t: $(grep -o 'cost [0-9]*: .*' x/mm_$t | head -1) | before $(bash work/offs.sh Y_$t | tr '\n' ' ') | $(tail -1 x/mm_$t | cut -c1-30) after $(bash work/offs.sh Z_$t | tr '\n' ' ')"; done
