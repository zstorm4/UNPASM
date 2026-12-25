cd /d/unpasm-source/Output/meshwork/w1; R='D:\unpasm-source\Original_Sources\retailxbox.mst'; T=$1; [ -e k_$T ] && { echo "tag taken"; exit 1; }; mkdir -p k_$T/w k_$T/a k_$T/b
W=$(ls d45 | sed -n 's/^\(w.*\)\.txt$/\1/p'); UNPASM_STORE="$(cygpath -w $PWD/d45)" ./i20/lmtools.exe worlds "$R" k_$T/w $W --recover > k_$T/w.out 2>&1; tail -n1 k_$T/w.out | cut -c1-60
n=0; for f in $(cd t48; ls | grep -E 'wld$|aid$'); do cmp -s t48/$f k_$T/w/$f && n=$((n+1)) || echo "world differs: $f"; done; echo "worlds: $n of 116 as i16's"
for p in "i20 a" "i20m b"; do set -- $p; ./$1/lmtools.exe meshes "$R" k_$T/$2 --flat --jobs 4 --orders 'D:\unpasm-source\Code\unpasm\Meshes' > k_$T/$2.out 2>&1; tail -n 2 k_$T/$2.out | cut -c1-160; done
A=$(find k_$T/a -name '*.ape' | wc -l); echo "meshes: $A; $(diff -rq k_$T/a k_$T/b | wc -l) files differ from mesh main's build"
bash ucheck.sh i20 d45 t48 tools_$T; echo TOOLSDONE
