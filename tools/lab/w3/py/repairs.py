import sys
q=[int(l.split()[0]) for l in open(sys.argv[1])]; m=dict(zip(q,sorted(q))); open(sys.argv[3],'w').write('\n'.join('%d %d %s'%(m.get(int(a),int(a)),m.get(int(b),int(b)),k) for a,b,k in (l.split() for l in open(sys.argv[2]))))
