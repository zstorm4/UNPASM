# ux.sh <in> <out> <minutes> ; env GRP
cd /d/unpasm-source/Output/meshwork/L6; export KEPT=sky/dyn.txt; L6GN="$GRP" UMIN=$3 L6OUT=w/$2.txt L6RES=w/$2.csv bash l6u.sh ux w/$1.txt w/$2.log; echo "DONE $(date +%T)"
