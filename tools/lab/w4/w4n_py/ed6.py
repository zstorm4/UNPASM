p='D:/unpasm-source/Output/meshwork/w4n/py/sibput.py'; s=open(p).read()
s=s.replace("		H.sort(); new=","		if mi in CH: H=[(CH[mi].index(h[1]) if h[1] in CH[mi] else 99,h[2],h[2],h[3]) for h in H]\n		if mi in CH or VERB: print('  kind',mi,tex,'chains',{SB[rank[v[0]][0]][1]:(len(v),[SB[rank[v[0]][0]][2],SB[rank[v[-1]][0]][2]]) for v in ch.values()},file=sys.stderr)\n		H.sort(); new=",1)
s=s.replace("FAR=float","VERB='VERB' in os.environ; CH={int(q.split(':')[0]):[int(z) for z in q.split(':')[1].split(',')] for q in os.environ.get('CHAINS','').split(';') if q}\nFAR=float",1)
open(p,'w').write(s)
