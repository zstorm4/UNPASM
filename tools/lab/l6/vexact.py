# vexact.py <vd.csv>... : placed objects' vertex colours not exactly retail's: vertices off, by one step, by more; by object
import sys,csv,collections
for f in sys.argv[1:]:
    n=o=one=0; M=collections.Counter(); T=collections.Counter()
    for r in csv.DictReader(open(f)):
        d=max(abs(float(r['a'+c])-float(r['b'+c])) for c in 'RGB'); k=r['mesh']+' '+r['px']+','+r['pz']; n+=1; T[k]+=1
        if d>0: o+=1; one+=d<=1; M[k]+=1
    print(f,'vertices',n,'off',o,'(by one step %d, by more %d), objects all exact %d of %d'%(one,o-one,sum(M[k]==0 for k in T),len(T)))
    if '-v' in sys.argv: pass
