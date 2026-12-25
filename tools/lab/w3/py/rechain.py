# rechain.py <order file> <chain in> <chain out>: a chain's items by their numbers after the order was put into the world
import sys
rows=list(open(sys.argv[2]))
q=[int(l.split()[0]) for l in open(sys.argv[1])]; sl=sorted(q); m=dict(zip(q,sl)); open(sys.argv[3],'w').write('\n'.join(' '.join(str(m.get(int(z),int(z))) for z in l.split()) for l in rows))
