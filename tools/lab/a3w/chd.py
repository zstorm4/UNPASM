import csv
r=lambda p:[x for x in csv.DictReader(open(p)) if x['vol']=='2']
a,b=r('work/c0.csv'),r('work/c1.csv')
def heads(x):
	o=[];c=None
	for t in x:
		if t['chart']!=c: c=t['chart'];o.append((t['material'],t['triangle'],t['back'],t['mu0'],t['mv0']))
	return o
A,B=heads(a),heads(b);print(len(A),len(B))
for i in range(min(len(A),len(B))):
	if A[i][3:]!=B[i][3:]: print(i,A[i:i+6],'\n',B[i:i+6]);break
