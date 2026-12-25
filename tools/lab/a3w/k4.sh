cd /d/unpasm-source/Output/meshwork/a3w; R=/d/unpasm-source/Original_Sources/retailxbox.mst
./b4/lmtools.exe wldkinds $R /d/unpasm-source/Output/lmplace/src -out k4 -v > work/k4.out 2>&1
./b4/lmtools.exe wldkinds $R /d/unpasm-source/Output/lmplace/src -forecast > work/fc_before.txt 2>&1
./b4/lmtools.exe wldkinds $R k4 -forecast -v > work/fc_k4.txt 2>&1
echo done
