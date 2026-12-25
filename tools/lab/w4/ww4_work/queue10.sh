cd /d/unpasm-source/Output/meshwork/ww4; B=$1; export RUNS=1500
for w in we14multi14 we09multi09; do bash work/go3.sh $B d7 h8 $w; bash work/sumloop3.sh $B h8 $w 1000031; done
echo QUEUE10_END
