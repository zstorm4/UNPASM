# avgs.sh: we09's averages one after the other: 1.0, volume 5, volume 1 (few kinds each), then what they moved
cd /d/unpasm-source/Output/meshwork/w3m; R=D:/unpasm-source/Original_Sources/retailxbox.mst; W=we09multi09
g() { grep -a "near states\|right (\|not found\|each:" | cut -c1-420; }
./s5/lmtools.exe walksums $R K3 A1 $W 0 -each 200 -safe -seed 3 -vol 99 2>&1 | g; bash work/offs.sh A1
./s5/lmtools.exe walksums $R A1 A2 $W 0 -each 150 -safe -seed 4 -vol 5 2>&1 | g; bash work/offs.sh A2
echo AVGS_DONE
