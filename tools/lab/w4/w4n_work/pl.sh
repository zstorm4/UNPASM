cd /d/unpasm-source/Output/meshwork/w4n; w=we15multi15; R=../../../Original_Sources/retailxbox.mst
for b in 0 1 2 3 5; do timeout 600 s7/w4sev.exe walksums $R g15_$b x/k15_$b $w 0 -each 12 -seed 9 -undrawn 2>&1 | grep "volume 7: \(right\|not\)\|each:" | sed "s/^/before $b: /" | cut -c1-200; done; echo PLEND
