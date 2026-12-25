# packs.py <csv> <vol> <from> <to>: charts as laid: ours and retail's places (whole texels), triangles
import sys,collections
C=collections.OrderedDict()
for l in open(sys.argv[1]).read().splitlines()[1:]:
	q=l.split(',')
	if int(q[0])==int(sys.argv[2]): C.setdefault(int(q[5]),[]).append(q)
for c in sorted(C)[int(sys.argv[3]):int(sys.argv[4])]:
	T=C[c]; f=lambda o:(min(float(q[o+i]) for q in T for i in(0,2,4)),min(float(q[o+i]) for q in T for i in(1,3,5)),max(float(q[o+i]) for q in T for i in(0,2,4)),max(float(q[o+i]) for q in T for i in(1,3,5)))
	print(c,'ours %.0f,%.0f-%.0f,%.0f'%f(6),'retail %.0f,%.0f-%.0f,%.0f'%f(12),' '.join(sorted({q[2]+':'+q[3] for q in T},key=lambda z:int(z.split(':')[1]))[:14]))
