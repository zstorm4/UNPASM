# my/perm.py out.pkl M a,b,c,.. anchor state..: try every order of the labels as a block placed right before anchor (same material)
import sys,pickle,itertools;sys.path.insert(0,'my')
exec(open('my/linkfix.py').read().split("W,H=fsim.PAGE")[0].replace("out=sys.argv[1]; rounds=int(sys.argv[2])","out=sys.argv[1]; M=sys.argv[2]; labs=[int(x) for x in sys.argv[3].split(',')]; anc=int(sys.argv[4])").replace("load(*sys.argv[3:])","load(*sys.argv[5:])"))
cur,d,T=sc(st); print('start',cur,flush=True); best=(cur,None)
F0=[x for x in st[(V,M)]['F'] if x not in labs]
for p in itertools.permutations(labs):
    F=list(F0); q=F.index(anc) if anc not in labs else None; F[q:q]=list(p)
    s2=dict(st); n=dict(st[(V,M)],F=canon.canonF(b,V,M,F))
    if n['B'] and not n.get('exp'): n['B']=[(t,0) for t in n['F']]
    s2[(V,M)]=n; v,dd,TT=sc(s2)
    if v>best[0]: best=(v,s2); print(v,p,flush=True)
if best[1]: pickle.dump({k:x for k,x in best[1].items() if x is not b.state[k]},open(out,'wb'))
print('END',best[0])
