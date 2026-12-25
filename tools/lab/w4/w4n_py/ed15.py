p='D:/unpasm-source/Output/meshwork/w4n/py/sibput3.py'; s=open(p).read()
s=s.replace("		H=[]\n","		# (what the sibling lacks at the kind's end stays there)\n		if pl_(CH.get(mi,'g'))=='a' and last is not None and len(tail.get(last,()))>5: tail['end']=tail.pop(last)\n		H=[]\n",1)
s=s.replace("def okey(r):","pl_=lambda o:o[-1] if o[-1] in 'aes' and len(o)>1 else 'a'\ndef okey(r):",1)
open(p,'w').write(s)
