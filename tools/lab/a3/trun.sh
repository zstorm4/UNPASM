# trun.sh <tag> <build> <flags in quotes> <meshes...> : one extraction, 1 job, diag on
cd /d/unpasm-source/Output/meshwork/a3
M=/d/unpasm-source/Original_Sources/retailxbox.mst
T=$1; E=$2/lmtools.exe; F=$3; shift 3
rm -rf $T; mkdir $T
( time UNPASM_JOINTDIAG=1 UNPASM_SEGDIAG=1 $E meshes $M $T --flat --jobs ${JOBS:-1} $F "$@" ) > $T.out 2>&1
echo ALLDONE >> $T.out
