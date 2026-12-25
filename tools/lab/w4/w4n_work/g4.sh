# g4.sh <world> <siblings: file@deg@move+...> [state]
cd /d/unpasm-source/Output/meshwork/w4n; py -I py/greedy4.py ${B:-wh_t} $1 "$2" ${FAR:-60} wg $3 > work/g4_$1.out 2>&1; tail -15 work/g4_$1.out
