# und.sh <data file> <world>: the undrawn materials' orders by retail's collision data (quick)
cd /d/unpasm-source/Output/meshwork/w4n; mkdir -p x/ud x/ur; cp $1 x/ud/$2.txt; X=bw1/lmtools.exe; R=../../../Original_Sources/retailxbox.mst
UNPASM_STORE='D:\unpasm-source\Output\meshwork\w4n\x\ud' $X worlds $R x/ur $2 --recover >/dev/null 2>&1; $X walklists $R x/ur x/ur $2 -v | grep -i "undrawn \|lists:" | grep -v " should be " | cut -c1-600
