cd /d/unpasm-source/Output/meshwork/a3; T=$1; B=$2; R=$(cygpath -m $(realpath $3)); shift 3; mkdir -p $T
UNPASM_SEGDIAG=1 UNPASM_RESUMEAPE="$R" $B/lmtools.exe meshes /d/unpasm-source/Original_Sources/retailxbox.mst $T --flat --jobs 1 --nocomboorder "$@" > $T.out 2>&1
