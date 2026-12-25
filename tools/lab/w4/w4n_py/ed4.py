p='D:/unpasm-source/Output/meshwork/w4n/py/sibput.py'; s=open(p).read()
s=s.replace("	for mi,t,tex,T in Kinds:\n","	for mi,t,tex,T in Kinds:\n		if ONLY is not None and mi not in ONLY: continue\n",1)
s=s.replace("FAR=float","import os; ONLY=None if 'KINDS' not in os.environ else {int(k) for k in os.environ['KINDS'].split(',') if k}\nFAR=float",1)
open(p,'w').write(s)
