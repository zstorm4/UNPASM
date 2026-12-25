#!/bin/bash
# mk.sh <data file> <name> : recovers we01 from a data file with worker 3's tool -> src/<name>.wld/.aid; says whether the .wld without lights equals live's walk (geometry unchanged)
export N=3; . /d/unpasm-source/Code/tools/inst/wenv.sh; cd /d/unpasm-source/Output/meshwork/L1; W=we01multi01; mkdir -p src; T=tmp_$2; rm -rf $T; mkdir -p $T/st; cp $1 $T/st/$W.txt
UNPASM_STORE="$(cygpath -w $PWD/$T/st)" $U worlds $R "$(cygpath -w $PWD/$T/rt)" $W --recover > $T/rec.log 2>&1; for e in wld aid; do cp $(find $T/rt -name $W.$e | head -1) src/$2.$e || { echo "$2: no source"; exit 1; }; done; grep "recovered:" $T/rec.log | cut -c1-200; rm -rf $T
