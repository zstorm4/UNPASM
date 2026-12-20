# mkvar.py <dir> <order replacements json> <backs lines...>
import sys,json,os
d=sys.argv[1]; reps=json.loads(sys.argv[2]); backs=sys.argv[3:]
L=open('/home/user/src/data/Worlds/we06multi06.txt').read().split('\n')
for i,l in enumerate(L):
    for old,new in reps:
        if l.startswith('#! order') and old in l: assert l.count(old)==1; L[i]=l.replace(old,new)
    if l=='#! turnfold': j=i
for b in reversed(backs): L.insert(j+1,b)
os.makedirs(d+'/store',exist_ok=True); open(d+'/store/we06multi06.txt','w').write('\n'.join(L))
