# join.py base out file:prefix[,prefix] ... : take the named lamps' positions from other lists
import sys
from link import *
L=load(sys.argv[1])
for a in sys.argv[3:]:
    f,p=a.split(':'); m={l['name']:l for l in load(f)}
    for l in L:
        if any(l['name'].startswith(q) for q in p.split(',')): l['pos']=m[l['name']]['pos']
save(sys.argv[2],L)
