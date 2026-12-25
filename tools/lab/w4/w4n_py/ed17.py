p='D:/unpasm-source/Output/meshwork/w4n/py/sibput3.py'; s=open(p).read()
s=s.replace("free={i for i,x in enumerate(SB) if x[1] in mine and i not in used} if mine else set()","free={i for i,x in enumerate(SB) if x[0]==tex and i not in used and i not in inpl}",1); open(p,'w').write(s)
