# mkwalk.sh <build> <in> <tag> <world>... : whole worlds (wh_<tag>) and walk worlds (wk_<tag>)
cd /d/unpasm-source/Output/meshwork/ww4; B=$1; I=$2; T=$3; shift 3
for w in "$@"; do ./$B/lmtools.exe lmjoint /d/unpasm-source/Original_Sources/retailxbox.mst $I $w -whole ../w5/par_mp/$w.tsv wh_$T | tail -1; done
bash work/walk.sh wh_$T wk_$T "$@" | grep "walk made\|volumes;" | cut -c1-420
