# rq.sh <build> <flags> <meshes>: chain only, each its own folder q_<mesh>, one after the other
cd /d/unpasm-source/Output/meshwork/a3; B=$1; F=$2; shift 2; export UNPASM_CHAINONLY=1
for m in "$@"; do bash rs.sh q${QT:-}_$m $B ${FROM:-s0/APE} "$F" $m; done
