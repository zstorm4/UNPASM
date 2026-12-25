p='D:/unpasm-source/Output/meshwork/w4n/py/undsolve.py'; s=open(p).read()
s=s.replace("	for n in C[:3]:","	if SEED and len(C)>1 and random.random()<PR: random.shuffle(C)\n	for n in C[:3]:",1)
s=s.replace("sys.setrecursionlimit(9999);","import os; SEED=int(os.environ.get('SEED','0')); PR=float(os.environ.get('PR','.1')); random.seed(SEED)\nsys.setrecursionlimit(9999);",1); open(p,'w').write(s)
