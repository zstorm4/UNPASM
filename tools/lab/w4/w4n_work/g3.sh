# g3.sh <world> <sibling> <deg> <move>
cd /d/unpasm-source/Output/meshwork/w4n; py -I py/greedy3.py ${B:-wh_t} $1 ../../../Original_Sources/worlds/$2.wld $3 $4 ${FAR:-60} wg > work/g3_$1.out 2>&1
