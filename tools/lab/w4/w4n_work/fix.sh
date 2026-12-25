# fix.sh <folder> <world> <out>: the wrong lists of a whole world laid again as near its order as retail's lists let them, whole again -> <out>; both checked
cd /d/unpasm-source/Output/meshwork/w4n; D=$1; w=$2; O=$3; R=/d/unpasm-source/Original_Sources/retailxbox.mst; mkdir -p fx $O; : > fx/$w.$D.txt
timeout 1200 ./b2/lmtools.exe lmjoint $R wl/$D $w -units fx/$w.$D.txt par2/$w.tsv -max 2500 -runs ${RUNS:-300} > fx/$w.$D.log 2>&1; echo "units: $(grep -c SOLVED fx/$w.$D.log) solved, $(grep -c 's: left' fx/$w.$D.log) left"
timeout 1200 ./b2/lmtools.exe lmjoint $R wl/$D $w -merge fx/$w.$D.txt -out fx -v -kin par2/$w.tsv > fx/$w.$D.mlog 2>&1
./b2/lmtools.exe lmjoint $R fx $w -whole par2/$w.tsv $O | tail -1 | cut -c1-220; bash work/chk2.sh $O $w
