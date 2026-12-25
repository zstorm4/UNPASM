p='D:/unpasm-source/Output/meshwork/w4n/py/twos.py'; s=open(p).read()
s=s.replace("E.sort(); I=[]","E.sort(); I=[]; us=set()",1).replace("I.append(c[0] if len(c)>0 else None)","ex=[x for x in c if sorted(T[x[0]])==sorted(q) and x not in us]; c=ex or [x for x in c if x not in us] or c; I.append(c[0] if c else None); us.update(ex[:1])",1); open(p,'w').write(s)
