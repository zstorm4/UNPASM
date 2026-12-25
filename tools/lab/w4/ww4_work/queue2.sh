# queue2.sh <build>: sums of the worlds that are right but for them, one after another
cd /d/unpasm-source/Output/meshwork/ww4; B=$1; cp h3/we11multi11.* h1/
for w in we11multi11 we10multi10 we15multi15 we03multi03; do bash work/sumloop.sh $B h1 $w 1000021 4000022 8000023; done; echo SUMQ_END
