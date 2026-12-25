# rs.sh <tag> <build> <from APE folder> <flags> <meshes...>: the late passes alone on that folder's files, then sphemu against retail
cd /d/unpasm-source/Output/meshwork/a3; T=$1; E=$2/lmtools.exe; R=$(cygpath -m $(realpath $3)); F=$4; shift 4; mkdir -p $T
( time UNPASM_COMBODIAG=1 UNPASM_RESUMEAPE="$R" $E meshes /d/unpasm-source/Original_Sources/retailxbox.mst $T --flat --jobs ${JOBS:-1} $F "$@" ) > $T.out 2>&1
echo ALLDONE >> $T.out
