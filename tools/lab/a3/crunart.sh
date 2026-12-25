# crun.sh <tag> <build> <flags> <meshes...>: the late passes alone on o23's files (UNPASM_RESUMEAPE), then sphemu against retail
cd /d/unpasm-source/Output/meshwork/a3; T=$1; E=$2/lmtools.exe; F=$3; shift 3; mkdir -p $T
( time UNPASM_COMBODIAG=1 UNPASM_RESUMEAPE='D:/unpasm-source/Output/meshwork/a3/artorder' $E meshes /d/unpasm-source/Original_Sources/retailxbox.mst $T --flat --jobs ${JOBS:-1} $F "$@" ) > $T.out 2>&1
echo ALLDONE >> $T.out
