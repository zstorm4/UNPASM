# round.sh <tag> <APE folder> : that folder compiled twice (normal, debugged), one after the other, compared with retail; prints the masked table
cd /d/unpasm-source/Output/meshwork; T=$1
bash setlocal.sh "$2" > /dev/null && bash mbuild.sh $T > mbuild_$T.out 2>&1; tail -1 mbuild_$T.out; grep -ci "error" pasm_$T.txt
bash setlocal.sh "$2" > /dev/null && bash mbuild_dbg.sh ${T}d > mbuild_${T}d.out 2>&1; tail -1 mbuild_${T}d.out
for t in $T ${T}d; do bash rawcmp.sh $t | tr '\n' ' '; ./b0/lmtools.exe secdump raw_$t sec_$t.tsv; done; echo
py -I masked.py ${T}d $T > masked_$T.txt; head -4 masked_$T.txt; py -I fine.py ${T}d $T > fine_$T.txt; head -22 fine_$T.txt
