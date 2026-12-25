# mend0.sh <order file> <seed> <heat> : a kept order of kind 0 put into M24_190, its lists mended, the averages after
cd /d/unpasm-source/Output/meshwork/w3m; R=D:/unpasm-source/Original_Sources/retailxbox.mst; t=$(basename $1)
[ -s Y_$t/we09multi09.wld ] || py -I py/putord.py M24_190 we09multi09 0 $1 Y_$t
echo "$t before: $(bash work/offs.sh Y_$t | tr '\n' ' ')"
timeout 100 ./y36/lmtools.exe walkjoin $R Y_$t data x/wj we09multi09 0 -all -links -charts -runs 3000 -heat $3 -seed $2 -order x/om_$t > x/mm_$t; grep "cost" x/mm_$t | cut -c1-160; py -I py/putord.py Y_$t we09multi09 0 x/om_$t Z_$t; echo "$t after: $(bash work/offs.sh Z_$t | tr '\n' ' ')"
