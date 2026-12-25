cd /d/unpasm-source/Output/meshwork/ww4; export XTRA="-ms 5000"
for X in 170 400 2000; do bash work/solve.sh $1 $X we01multi01 we11multi11 we08multi08 we10multi10 we05multi05 we15multi15 we04multi04 we03multi03 we09multi09 we14multi14 we07multi07 we02multi02 we12multi12; done
