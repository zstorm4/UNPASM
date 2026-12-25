# sh.sh <out files>: the chains' lines, short
grep "chain round\|undrawn mat\|put right by\|right by pos\|another sum\|ALLDONE\|nearest:\|segments off" "$@" | sed 's/stretches. orders.*: \([0-9]\)/.. \1/' | cut -c1-190
