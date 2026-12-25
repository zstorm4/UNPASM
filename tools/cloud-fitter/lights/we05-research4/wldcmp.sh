#!/bin/bash
# wldcmp.sh <control.wld> <cand.wld>: sizes, differing bytes, and apeinfo -verts with light lines removed
L=/home/user/build/lmtools-mesh/bin/Release/net8.0/lmtools
a=$1; b=$2
echo "sizes: $(stat -c %s $a) $(stat -c %s $b); differing bytes: $(cmp -l $a $b 2>/dev/null | wc -l)"
cmp -l $a $b 2>/dev/null | awk 'NR==1{f=$1} {l=$1} END{print "first diff at byte",f,"last at",l}'
$L apeinfo $a -verts | grep -v "light '" | md5sum
$L apeinfo $b -verts | grep -v "light '" | md5sum
diff <($L apeinfo $a | grep "light '") <($L apeinfo $b | grep "light '") | grep -c '^[<>]'
