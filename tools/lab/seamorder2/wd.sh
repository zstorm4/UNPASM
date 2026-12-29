# wd.sh <snap> <copies>: wmasked differences that matter only
cd /d/unpasm-source/Output/meshwork/L5/we02; bash wm.sh "$@" > /dev/null 2>&1; T=$(basename $1 .mst); shift
for c in "$@"; do echo "== $c"; F=$(ls -t ../wm_${T}_*_$c/*pieces.tsv | head -1); cut -f2,6 $F | sed -E 's/mesh gap:[0-9]+ //; s/mesh hdr name:[0-9]+ //; s/texture instance:[0-9]+ ?//; s/mem:[0-9]+ ?//; s/lit:[0-9]+//' | awk -F'\t' '$2!="" && $2!=" " && !/detail/' ; done
