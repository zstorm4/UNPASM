# alcor.py <data file>: corners told outright ("#! walk corners") take the art's alpha as the others do ("#! walk alpha")
import re,sys
L=open(sys.argv[1]).read().split('\n'); M={}
for l in L:
	if l.startswith('#! walk alpha '): M.update({int(a):b for a,b in (q.split('=') for q in l.split()[3:] if ':' not in q)})
import os
if os.environ.get('ALL'):		# (values found from the cut vertices' bytes: for all vertices, and for corners told outright only)
	a=[i for i,l in enumerate(L) if l.startswith('#! walk alpha ')]; add=os.environ['ALL'].split(','); L[a[0]]+=' '+' '.join(add); M.update({int(q.split('=')[0]):q.split('=')[1] for q in add})
for q in filter(None,os.environ.get('CORN','').split(',')): M[int(q.split('=')[0])]=q.split('=')[1]
n=0
for i,l in enumerate(L):
	if not l.startswith('#! walk corners '): continue
	def f(m):
		global n
		b=float(m[2])*255
		if abs(b-round(b))<.002 and round(b) in M and round(b)!=255: n+=1; return m[1]+M[round(b)]
		return m[0]
	L[i]=re.sub(r'(#[^/ ]*/[^/ ]*/[^/ ]*/)([0-9.E+-]+)',f,l)
open(sys.argv[1],'w',newline='\n').write('\n'.join(L)); print(sys.argv[1],n,'corners')
