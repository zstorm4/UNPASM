import csv
def rd(p):
	r=[]
	for x in csv.DictReader(open(p)): r.append(x)
	return r
c0,c1=rd('work/c0.csv'),rd('work/c1.csv')
def lst(c):
	d=[x for x in c if x['vol']=='2']
	k=lambda x:(x['material'],int(x['back']),int(x['triangle']))
	uv=lambda x:tuple(round(float(x[q]),1) if x[q] else None for q in('mu0','mv0','mu1','mv1','mu2','mv2'))
	return {k(x):uv(x) for x in d}
a,b=lst(c0),lst(c1)
for m,n in (('4',44),('9',248),('15',10)):
	bad=[]
	for i in range(n):
		if a[(m,0,i)]!=b.get((m,0,i)): bad.append(('F',i,a[(m,0,i)],b.get((m,0,i))))
		if a[(m,0,n+i)]!=b.get((m,1,i)): bad.append(('B',i,a[(m,0,n+i)],b.get((m,1,i))))
	print(m,len(bad),bad[:4])
