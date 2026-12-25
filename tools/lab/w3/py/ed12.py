p='D:/unpasm-source/Output/meshwork/w3m/py/sibput2.py'; s=open(p).read()
s=s.replace("SB.append((x[0],x[2]+1000*no,x[3],T,x[5]))","SB.append((x[0],x[1]+1000*no,i,T,x[5]))")	# (a chain is an object of the sibling's: its segment)
s=s.replace("opt=CH.get(mi,'m')","opt=CH.get(mi,'g')").replace("		if opt!='i':\n","		if opt=='g': H=[(rank[h[3]][0],0,0,h[3]) for h in H]\n		elif opt!='i':\n")
open(p,'w').write(s)
