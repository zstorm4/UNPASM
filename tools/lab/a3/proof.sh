# proof.sh <tag> <build> <from APE folder> <norm tag>: every masked-equal mesh through the late pass, against that folder byte for byte
cd /d/unpasm-source/Output/meshwork/a3; T=$1; B=$2; R=$3; mkdir -p $T; mapfile -t M < <(awk -F'\t' '$2=="MEM"||$2=="EXACT"{print $1}' norm_$4.tsv | tr -d "\r" | grep -vx "${SKIP:-none}")
UNPASM_RESUMEAPE=D:/unpasm-source/Output/meshwork/a3/$R $B/lmtools.exe meshes /d/unpasm-source/Original_Sources/retailxbox.mst $T --flat --jobs ${JOBS:-2} "${M[@]}" > $T.out 2>&1
n=0; d=0; for m in "${M[@]}"; do n=$((n+1)); cmp -s "$T/APE/$m.ape" "$R/$m.ape" || { d=$((d+1)); echo "$m"; }; done > $T.diff; echo "$(wc -l < $T.diff) of ${#M[@]} differ" | tee -a $T.out; echo PROOFDONE >> $T.out
