# queue.sh: one job after another, when the sums of we12 / we11 are through
cd /d/unpasm-source/Output/meshwork/ww4
until grep -q "LOOP_END we11multi11" work/sl12.out; do sleep 10; done
bash work/go.sh b53r d4 h1 we03multi03 > work/q1.out 2>&1
bash work/sumloop.sh b53r h1 we10multi10 3000005 3000006 >> work/q1.out 2>&1
bash work/sumloop.sh b53r h1 we15multi15 1000005 1000006 >> work/q1.out 2>&1
bash work/sumloop.sh b53r h1 we03multi03 1000005 1000006 >> work/q1.out 2>&1
bash work/go.sh b53r d4 h1 we09multi09 we14multi14 we06multi06 we08multi08 we04multi04 we05multi05 we01multi01 we07multi07 we02multi02 > work/q2.out 2>&1
echo QUEUE_END
