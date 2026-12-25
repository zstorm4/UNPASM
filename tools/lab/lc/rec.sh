# rec.sh <dir holding <world>.txt> <world> : recover with the deployed lmtools into <dir>/src
W=$2; cd $1 || exit 1; rm -rf src; UNPASM_STORE="$(cygpath -w $PWD)" UNPASM_LOCAL=- /d/unpasm-source/Code/unpasm/lmtools.exe worlds 'D:\unpasm-source\Original_Sources\retailxbox.mst' src $W --recover > rec.log 2>&1
f=$(find src -name $W.wld); M=/d/unpasm-source/Original_Sources/PASM/PasmFolders/Local; mv $f ${f%.wld}.aid . ; rm -rf src
for x in wld aid; do cmp $W.$x $M/$W.$x && echo "$1 .$x = main Local"; done; diff $W.aid $M/$W.aid; tail -2 rec.log
