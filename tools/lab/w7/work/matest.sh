# matest.sh: mask-alpha proof with the column empty: worlds and textures, deployed against new; unpasm.exe from eaba50f against new
cd /d/unpasm-source/Output/meshwork/w7/mat; R='D:\unpasm-source\Original_Sources\retailxbox.mst'; W=$(ls old/Recovered | sed -n 's/^\(w.*\)\.txt$/\1/p'); echo "worlds: $(echo $W | wc -w)"
for d in old new; do rm -rf w_$d t_$d; mkdir w_$d t_$d; ./$d/lmtools.exe worlds "$R" w_$d $W --recover > w_$d.out 2>&1; ./$d/lmtools.exe textures "$R" t_$d > t_$d.out 2>&1; done
cmpd() { n=0; k=0; for f in $(cd $1; find . -type f | tr ' ' '?' | sort); do k=$((k+1)); cmp -s "$1"/$f "$2"/$f && n=$((n+1)) || echo "DIFFERS $f"; done; echo "$1 / $2: $n of $k files the same; files only in one: $(diff <(cd $1; find . -type f|sort) <(cd $2; find . -type f|sort) | grep -c '^[<>]')"; }
diff -rq w_old w_new | head; echo "worlds: $(find w_old -name '*.wld' -o -name '*.aid' | wc -l) old, $(find w_new -name '*.wld' -o -name '*.aid' | wc -l) new, $(diff -rq w_old w_new | wc -l) differences"
diff -rq t_old t_new | head; echo "textures: $(find t_old -type f | wc -l) old, $(find t_new -type f | wc -l) new files, $(diff -rq t_old t_new | wc -l) differences; messages: $(diff t_old.out t_new.out | wc -l) lines differ"
echo DONE
