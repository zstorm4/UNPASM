# try.sh <tag> <lamps w/x> : data, recover, bake alone, score
cd /d/unpasm-source/Output/meshwork/L6; py mkdata.py w/$2.txt cand/$2.txt; bash rec.sh cand/$2.txt src/$2 | cut -c1-140; bash bake.sh $1 we6cang=src/$2 > w/bake_$1.out 2>&1; grep "worlds baked: we\|after no\|clean\|NOT" w/bake_$1.out | cut -c1-110; bash sc.sh $1 we6cang | grep -v "^ 5 mesh\|vrcolors\|^all:"
