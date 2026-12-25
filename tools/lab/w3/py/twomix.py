# twomix.py <folder a> <lists from a> <folder b> <out>: rows for walkjoin -chain in b's numbers: the named lists in a's order, every other list in b's; and whether they can all be
import sys,collections; sys.argv0=sys.argv; import importlib.util
a,ls,b,out=sys.argv[1:5]; sys.argv=['x',a,b]; exec(open('D:/unpasm-source/Output/meshwork/w3m/py/ldiff.py').read().split("for l in sys.argv[3:]")[0])
rows={}; ls=ls.split(',')
for l in Lb: rows[l]=[n[Ka[z]] for z in La[l]] if l in ls else Lb[l]
G=collections.defaultdict(set); ind=collections.Counter(); N=len(Kb)
for r in rows.values():
	for x,y in zip(r,r[1:]):
		if y not in G[x]: G[x].add(y); ind[y]+=1
q=[z for z in range(N) if not ind[z]]; k=0
while q:
	x=q.pop(); k+=1
	for y in G[x]:
		ind[y]-=1
		if not ind[y]: q.append(y)
print('laid',k,'of',N,'left in circles',[z for z in range(N) if ind[z]][:40]); open(out,'w').write('\n'.join(' '.join(map(str,r)) for r in rows.values()))
