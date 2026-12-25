# firstbad.py <csv of lmpack -check -out> <vol>: the first charts, as they are laid, that are not where retail has them
import sys,collections
C=collections.OrderedDict()
for l in open(sys.argv[1]).read().splitlines()[1:]:
	q=l.split(',')
	if int(q[0])!=int(sys.argv[2]): continue
	d=max(abs(float(q[6+i])-float(q[12+i])) if q[12+i] else 999 for i in range(6)); C.setdefault(int(q[5]),[]).append((q[1],q[2],int(q[3]),q[4],d,q[6:12],q[12:18]))
n=0
for c in sorted(C):
	b=[t for t in C[c] if t[4]>.6]
	if b:
		n+=1
		if n<=int(sys.argv[3] if len(sys.argv)>3 else 4): print('chart',c,'of',len(C),'tris',len(C[c]),'bad',len(b),[(t[0]+'.'+t[1],t[2],'B' if t[3]!='0' else '') for t in C[c]][:12],b[0][5],b[0][6])
print(n,'bad charts')
