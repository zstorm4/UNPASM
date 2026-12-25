cd /d/unpasm-source/Output/meshwork/a3w/rec; mkdir -p final
UNPASM_STORE='D:\unpasm-source\Code\unpasm\Recovered' ../b21/lmtools.exe worlds /d/unpasm-source/Original_Sources/retailxbox.mst final --recover > final.out 2>&1; grep "^unpasm" final.out
n=0; for f in dep/*.wld dep/*.aid; do cmp -s $f final/$(basename $f) && n=$((n+1)) || echo "DIFF $(basename $f)"; done; echo "$n of $(ls dep/*.wld dep/*.aid | wc -l) identical"
cd ../work/me; timeout 200 ../../b21/lmtools.exe meshes /d/unpasm-source/Original_Sources/retailxbox.mst b21 --flat --jobs 1 gom_ctylsr1 grzzboss_00 gess_beamsa gomp04hil1a gorr_jmpblk > /dev/null 2>&1; for f in $(cd bm36; find . -name '*.ape'); do cmp bm36/$f b21/$f && echo same $f; done; echo FINISHED
