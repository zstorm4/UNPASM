# rec.sh <data file> <out without ext> : recover we06 with worker 2's lmtools
cd /d/unpasm-source/Output/meshwork/L6; export UNPASM_LOCAL='D:\unpasm-source\Instances\w2\PasmFolders\Local'; T=rt_$$; mkdir -p $T/st; cp $1 $T/st/we06multi06.txt
UNPASM_STORE="$(cygpath -w $PWD/$T/st)" /d/unpasm-source/Instances/w2/unpasm/lmtools.exe worlds 'D:\unpasm-source\Original_Sources\retailxbox.mst' "$(cygpath -w $PWD/$T/rt)" we06multi06 --recover > $T/log 2>&1
for e in wld aid; do cp $(find $T/rt -name we06multi06.$e) $2.$e; done; grep "recovered" $T/log | cut -c1-200; rm -rf $T
