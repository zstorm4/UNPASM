#!/bin/bash
# scan.sh <lamp> <tag> <field index (3=x,4=y,5=z,10=strength-mult,9=radius)> <value>: one variant of a lamp line, forecast with own
cd /home/user/work/we02/swarm/map1P
n=$1; tag=$2; f=$3; v=$4
grep "^$n " s/cur.lights | awk -v f=$f -v v=$v '{ if(f==10){$13=$13*v} else if(f==9){$9=$9*v} else {$f=v}; print }' > s/l/$tag.txt
s/one.sh s/l/$tag.txt s/l/$tag.ld
python3 s/lampfc.py $tag $n=s/l/$tag.ld own 2>/dev/null | head -3 | tr '\n' ' '; echo " | $(cat s/l/$tag.txt)"
rm -f s/l/$tag.ld s/l/$tag.ld.npz s/l/$tag.ld.lights
