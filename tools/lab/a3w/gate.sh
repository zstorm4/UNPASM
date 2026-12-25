cd /d/unpasm-source/Output/meshwork/a3w/rec; R=/d/unpasm-source/Original_Sources/retailxbox.mst; export UNPASM_STORE='D:\unpasm-source\Code\unpasm\Recovered'
same() { n=0; for f in $1/*.wld $1/*.aid; do cmp -s $f $2/$(basename $f) && n=$((n+1)) || echo "  DIFF $(basename $f)"; done; echo "$1 / $2: $n of $(ls $1/*.wld $1/*.aid | wc -l) identical"; }
mkdir -p gm gb gk gu; ../bmain/lmtools.exe worlds $R gm --recover 2>&1 | grep ^unpasm; ../b42/lmtools.exe worlds $R gb --recover 2>&1 | grep ^unpasm; same gm gb
UNPASM_STORE='D:\unpasm-source\Output\meshwork\a3w\st_k' ../b42/lmtools.exe worlds $R gk --recover 2>&1 | grep ^unpasm; same gb gk
../b42/unpasm.exe $R gu --steps worlds --offline --yes --data 'D:\unpasm-source\Output\meshwork\a3w\dk' > gu.out 2>&1; tail -2 gu.out; same gk gu; echo GATE_DONE
