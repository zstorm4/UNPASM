# walk.sh <whole dir> <out> <world>... : "#! walk" lines and worlds from the whole worlds; the volume keys against retail
cd /d/unpasm-source/Output/meshwork/w4n; D=$1; O=$2; shift 2; export UNPASM_STORE='D:\unpasm-source\Output\meshwork\w4n\data'; mkdir -p $O
../w5/e4/lmtools.exe worlds ../../../Original_Sources/retailxbox.mst $O "$@" --recover -v --makewalk "D:/unpasm-source/Output/meshwork/w4n/$D" > work/$O.out 2>&1
../w5/e4/lmtools.exe wldkeys ../../../Original_Sources/retailxbox.mst $O "$@" > work/$O.keys; tail -30 work/$O.out | cut -c1-400; tail -4 work/$O.keys
