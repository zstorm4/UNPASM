#!/bin/bash
# big2.sh <build> <tag> [VAR=value...]: the lists of over 600 faces (not the twins' second, not gowr_holog), each alone, 1 job, profile and invert line
cd /d/unpasm-source/Output/meshwork/a8 || exit 1
b=$1; t=$2; shift 2
while read m c; do
	[ -f stopbig ] && break
	./pq.sh $b ${t}_$m $m $c "$@" >> p/$t.log 2>&1
done <<'L'
grdrratad01 0
grmppreda00 0
grmmmortrd0 0
gocf_glegs 1226
godt_statue 6296
gowrwirerat 0
grmrratad00 0
L
echo done >> p/$t.log
