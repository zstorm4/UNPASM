# queue6.sh <build>: worlds on d7 (fronts from the collision packets), orders then averages
cd /d/unpasm-source/Output/meshwork/ww4; B=$1; export RUNS=1500
for w in we14multi14 we01multi01 we07multi07 we02multi02 we09multi09 we04multi04 we05multi05 we08multi08; do bash work/go3.sh $B d7 h8 $w; bash work/sumloop3.sh $B h8 $w 1000031; done
echo QUEUE9_END
