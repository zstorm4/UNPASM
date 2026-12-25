# uxt.sh <in> <out> <minutes> : exact search on all six pages (towers in, blocks the simulator cannot vouch for left out)
cd /d/unpasm-source/Output/meshwork/L6; export KEPT=sky/dyn.txt UMASK=w/mask.txt; L6GN="$GRP" UMIN=$3 L6OUT=w/$2.txt L6RES=w/$2.csv bash l6utL.sh ux w/$1.txt w/$2.log; echo "DONE $(date +%T)"
