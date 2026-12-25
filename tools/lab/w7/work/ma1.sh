# ma1.sh: mask-alpha proof with rows: one row (tesh_wind02 214) against the empty column, lmtools and unpasm; then rows that must be refused
cd /d/unpasm-source/Output/meshwork/w7/mat; R='D:\unpasm-source\Original_Sources\retailxbox.mst'
cp old/lmtexel.csv one.csv; echo 'tesh_wind02,,,,214' >> one.csv
export UNPASM_LMTEXEL='D:\unpasm-source\Output\meshwork\w7\mat\one.csv'; rm -rf t_one; mkdir t_one; ./new/lmtools.exe textures "$R" t_one > t_one.out 2>&1
echo "one row, against the empty column:"; diff -rq t_new t_one; diff t_new/_texel0.txt t_one/_texel0.txt; diff t_new.out t_one.out
cp old/lmtexel.csv bad.csv; printf 'tesh_wind02,,,,230\ntebc_rust2,,,,240\ntess_pnl_32,x,,,214\ntebc_rust,1,2\nnosuchtex,,,,5\n' >> bad.csv
echo "rows to be refused:"; export UNPASM_LMTEXEL='D:\unpasm-source\Output\meshwork\w7\mat\bad.csv'; rm -rf t_bad; mkdir t_bad; ./new/lmtools.exe textures "$R" t_bad > t_bad.out 2>&1; grep lmtexel t_bad.out; echo "files unlike the empty column's: $(diff -rq t_new t_bad | wc -l)"
unset UNPASM_LMTEXEL
echo "unpasm.exe (textures step): eaba50f against new with the column empty, then new with the one row"
for z in "base ue_base old/lmtexel.csv" "new ue_new old/lmtexel.csv" "new ue_one one.csv"; do set -- $z; D=ud_$2; rm -rf $D $2; mkdir -p $D/Worlds; cp -r "base/Recovered Data/." $D/; cp -r /d/unpasm-source/GitHub/Metal-Arms-Light-Map-Recovery-Data-Files/Tables $D/; cp $3 $D/Tables/lmtexel.csv; E=$1; ./$E/unpasm.exe "$R" "$(cygpath -w $PWD/$2)" --steps textures --data "$(cygpath -w $PWD/$D)" --yes --offline > $2.out 2>&1; echo "$2: $(find $2 -name '*.tga' | wc -l) TGAs"; done
echo "base / new: $(diff -rq ue_base ue_new | grep -v '\.log\|report' | wc -l) differences"; diff -rq ue_base ue_new | head -5; echo "one row:"; diff -rq ue_new ue_one | head
echo "unpasm.exe's tesh_wind02 = lmtools': $(cmp "$(find ue_one -name tesh_wind02.tga)" "$(find t_one -name tesh_wind02.tga)" && echo same)"
A=../../LC/bake/h1a/tex/Levels/Space\ Dock/tesh_wind02.tga; echo "= the TGA LC baked in h1a: $(cmp "$A" "$(find t_one -name tesh_wind02.tga)" && echo same)"
py -I - <<'P'
import glob
a=open(glob.glob('t_new/**/tesh_wind02.tga',recursive=True)[0],'rb').read(); b=open(glob.glob('t_one/**/tesh_wind02.tga',recursive=True)[0],'rb').read(); d=[i for i in range(len(a)) if a[i]!=b[i]]; W,H=a[12]|a[13]<<8,a[14]|a[15]<<8; o=18+a[0]+(0 if a[17]&0x20 else (H-1)*W*4)
print('sizes',len(a),len(b),'bytes that differ',[(i,a[i],b[i]) for i in d],'top-left alpha is byte',o+3)
P
echo MA1DONE
