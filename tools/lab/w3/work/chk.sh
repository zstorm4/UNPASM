# chk.sh <folder of whole worlds> <world>...: the lists that are not retail's, and the keys (no pasm)
cd /d/unpasm-source/Output/meshwork/w3m; D=$1; shift; X=${X:-../w1/i11}/lmtools.exe; R=/d/unpasm-source/Original_Sources/retailxbox.mst
$X walklists $R $D wl/$D "$@" -v > wl/$D.out 2>&1; grep "lists:" wl/$D.out | cut -c1-200; grep "sided\|strip\|undrawn" wl/$D.out | grep -v "lists:\|, right$\|undrawn materials" | cut -c1-${W:-110} | head -${N:-30}
$X wldkeys $R $D "$@" | tail -1 | cut -c1-300
