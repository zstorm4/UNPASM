# rs2.sh <tag> <build> <from> <seconds> <mesh>: whole late pass, cut after so long
cd /d/unpasm-source/Output/meshwork/a3; mkdir -p $1; UNPASM_COMBODIAG=1 UNPASM_RESUMEAPE=$(cygpath -m $(realpath $3)) timeout $4 $2/lmtools.exe meshes /d/unpasm-source/Original_Sources/retailxbox.mst $1 --flat --jobs 1 $6 $5 > $1.out 2>&1; echo ENDED >> $1.out
