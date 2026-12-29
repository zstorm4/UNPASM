#!/bin/bash
# ords-setup.sh: run in your sim/ folder; builds ./ords beside a copy of your bake.h that takes another neighbour table
T=$(cd "$(dirname "$0")" && pwd); mkdir -p ordx; cp *.h dxt32 ordx/; cp $T/ords.cpp ordx/; python3 - <<'P'
s=open('ordx/bake.h').read(); a="if( t.e[0] == nOrig || t.e[1] == nOrig || t.e[2] == nOrig )"; assert a in s
s=s.replace(a,"const int *te = tlE ? tlE + 3 * i : t.e; if( te[0] == nOrig || te[1] == nOrig || te[2] == nOrig )").replace("struct Tri {","static thread_local const int *tlE = nullptr;\nstruct Tri {",1); open('ordx/bake.h','w').write(s)
P
cd ordx && g++ -O2 -ffp-contract=off -pthread -o ../ords ords.cpp && echo built
