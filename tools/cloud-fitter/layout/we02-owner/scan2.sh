#!/bin/bash
# scan2.sh <tag> <lamp line file>: forecast of cand2's order changes plus one lamp line replaced
cd /home/user/work/we02/swarm/map1P; tag=$1; f=$2; n=$(awk '{print $1}' $f)
s/one.sh $f s/l/$tag.ld
python3 s/lampfc.py $tag $n=s/l/$tag.ld grp=1769,1768\>1768,1769 grp=2287,2286,2285\>2285,2287,2286 grp=2298,2299,2300\>2300,2298,2299 grp=2530,2529,2528\>2529,2530,2528 2>/dev/null | tr '\n' ' ' | sed 's/np.float64//g; s/np.int64//g'; echo " | $(cat $f)"
rm -f s/l/$tag.ld s/l/$tag.ld.npz s/l/$tag.ld.lights
