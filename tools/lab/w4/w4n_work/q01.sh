# q01.sh: after we07's searches, we01's kinds 29 and 30, each from the order it has and from the solved lists
cd /d/unpasm-source/Output/meshwork/w4n; export BLD=z3; while ! [ $(grep -c "seeds, best\|cost 0" x/sd07.out) -ge 1 ]; do sleep 5; done
bash work/seeds.sh we01multi01 l11 30 700 -rounds 2 -runs 15000; [ -s x/sd_we01multi01.30 ] && cp x/sd_we01multi01.30 x/sd_we01multi01.30a
bash work/seeds.sh we01multi01 l11 29 900 -rounds 2 -runs 15000
