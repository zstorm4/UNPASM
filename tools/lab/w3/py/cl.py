import pickle,sys,math,collections
CL,CLS=pickle.load(open(sys.argv[1],'rb')); CL={(k,i):v for k,g in CL.items() for i,v in enumerate(g)}
print(len(CL)); c=collections.Counter(v[0] for v in CL.values())
for k,x in enumerate(CLS):
	M,mv=x[2],x[3]; print(k,'obj',x[0],'n',x[1],'kept',c[k],[[round(z,2) for z in r] for r in M],[round(z,1) for z in mv])
