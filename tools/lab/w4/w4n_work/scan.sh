# scan.sh <world> <siblings> <fixed OBJ> <variants...>: lists wrong, charts, averages for each
w=$1; s=$2; F=$3; shift 3; for o in "$@"; do echo "$o | $(OBJ="$F;$o" bash /d/unpasm-source/Output/meshwork/w4n/work/one.sh $w "$s" 2>/dev/null | grep "lists:\|averages\|all vol\|_" | sed 's/drawn.*//;s/triangles at.*//;s/averages retail.s in//;s/^we[^ ]* //' | cut -c1-${W:-150} | tr '\n' ' ')"; done
