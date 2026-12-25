# queue3.sh <build>: every multiplayer world on W5's newer parents: orders, then averages
cd /d/unpasm-source/Output/meshwork/ww4; B=$1
bash work/go3.sh $B d4 h1 we12multi12 we15multi15 we03multi03 we04multi04 we08multi08 we06multi06 we14multi14 we09multi09 we05multi05 we01multi01 we07multi07 we02multi02
for w in we15multi15 we03multi03 we04multi04 we08multi08 we06multi06 we14multi14; do bash work/sumloop3.sh $B h1 $w 1000031 3000032; done
echo QUEUE3_END
