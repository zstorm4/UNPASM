# ctest.sh <tag> <build> <meshes>: crun with my own extraction (pid 55404) paused meanwhile
P='powershell -NoProfile -ExecutionPolicy Bypass -File D:/unpasm-source/Output/meshwork/a3/pause.ps1 -Id 55404 -Stop'
cd /d/unpasm-source/Output/meshwork/a3; $P 1 > /dev/null; t=$1; b=$2; shift 2; bash crun.sh $t $b "" "$@"; $P 0 > /dev/null; grep -E "climbed|->|^real|positions from" $t.out | grep -v unpasm: | cut -c1-300
