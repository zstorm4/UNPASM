# truth.sh <in> <kind> <out>: a kind of we09 with the sibling's rows and its quads together, as far as the lists let it
cd /d/unpasm-source/Output/meshwork/w3m; R=D:/unpasm-source/Original_Sources/retailxbox.mst; I=$1; k=$2; O=$3
py -I py/chains.py $I $k x/tr.ch 14 c9.14 c18.14 c0.60 c15.84 c10.80 c11.80 | awk '$2!=""' | tr '\n' ';'; py -I py/glue.py $I we09multi09 $k x/tr.gl | head -1 | cut -c1-120
{ cat x/tr.ch; echo; cat x/tr.gl; echo; } > x/tr.both
./y33/lmtools.exe walkjoin $R $I data x/wj we09multi09 $k -all -links -charts -chain x/tr.both -glue x/tr.gl.pairs -take -runs 6000 -heat 1 -exact 5 -order x/tr.o | grep "ask for\|laid out in full\|^  cost" | cut -c1-200
py -I py/putord.py $I we09multi09 $k x/tr.o $O; awk -v k=$k '$1!=NR-1{n++} END{print "kind",k,"moved",n+0}' x/tr.o
