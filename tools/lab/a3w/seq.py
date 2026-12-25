import csv
def rd(p):
	d={}
	for x in csv.DictReader(open(p)):
		if x['vol']=='2' and x['material']=='9': d.setdefault((int(x['back']),int(x['triangle'])),x)
	return d
a,b=rd('work/c0.csv'),rd('work/c1.csv')
k=lambda x:tuple(round(float(x[c]),1) for c in('mu0','mv0','mu1','mv1','mu2','mv2'))
ia={}
for t,x in a.items(): ia.setdefault(tuple(sorted(zip(k(x)[::2],k(x)[1::2]))),[]).append(t[1])
o=[ia.get(tuple(sorted(zip(k(b[(0,i)])[::2],k(b[(0,i)])[1::2]))),['?'])[0] for i in range(248)];print(o)
