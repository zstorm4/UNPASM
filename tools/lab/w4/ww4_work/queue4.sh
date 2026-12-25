# queue4.sh <build>: orders with fewer runs for the hard lists, then averages, world by world
cd /d/unpasm-source/Output/meshwork/ww4; B=$1; export RUNS=1500
bash work/sumloop3.sh $B h1 we15multi15 1000031 3000032
for w in we08multi08 we06multi06 we14multi14 we09multi09 we04multi04 we05multi05 we01multi01 we07multi07 we02multi02; do bash work/go3.sh $B d4 h1 $w; bash work/sumloop3.sh $B h1 $w 1000031; done
echo QUEUE4_END
