# score.sh <tag> <snapshot> <world>... : four measures of a bake against the live copy (work\base.mst)
cd /d/unpasm-source/Output/meshwork/ww4; T=$1; S=$2; shift 2; A=""; for w in "$@"; do A="$A $w=$w"; done
bash work/score2.sh $S ${T}_new $A > work/sc_${T}_new.txt 2>&1; bash work/score2.sh work/base.mst ${T}_live $A > work/sc_${T}_live.txt 2>&1; py -I work/g58.py $T "$@"; echo SCORE_END
