p='D:/unpasm-source/Output/meshwork/w4n/py/sibput.py'; s=open(p).read()
s=s.replace("new+=tail.get(h[3],[])\n","new+=tail.get(h[3],[])\n		tot['tris']+=len(T); tot['found']+=sum(r is not None for r in rank); tot['half']+=nh; tot['moved']+=sum(x!=y for x,y in zip(new,range(len(T))))\n",1); open(p,'w').write(s)
